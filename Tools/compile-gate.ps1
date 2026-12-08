<#
编译门（不依赖 Unity，只依赖本机 dotnet + 团结引擎安装目录里的 DLL）。

为什么需要它：
  *.csproj 只由 Unity 在编辑器里重新生成。改代码时一旦新增 / 删除 / 改名文件，
  仓库里那份 Assembly-CSharp.csproj 的 <Compile Include> 清单就是过期的 ——
  直接 build 它会漏编译新文件（于是"门是绿的，编辑器里却一片红"），
  或因为清单里的旧文件不存在而报错。
  本脚本因此**现场 glob** 出临时工程（落在 Temp/compile-gate/，不进 Unity、不进构建产物）。

它验三件事：
  ① 编译：0 error；警告按 Tools/compile-gate.json 的基线判定，**新增任何警告都算不合规**。
  ② 边界：asmdef 已按四层拆开（见 AGENTS.md §2），引用漏写会直接编译失败；
     这里仍用文本判据再兜一层：Foundation / Data / Logic 里不许出现指向上层的 using。
  ③ 驱动入口：全工程只许 GameRoot 有 Update / FixedUpdate（AGENTS.md §5）。
  ①②③ 的存量偏差登记在 compile-gate.json 的 guardAllow 里，只减不增：
  修好一处就跑一次 -Seal，让表跟着变干净。

为什么要现场重算工程而不是直接 build 仓库里的 csproj：
  仓库的 csproj 是 Unity 的产物（改了也是白改，切分支会被整份重写）。
  本脚本读它只当**模板**：保留全部 <Reference>/<HintPath>/<DefineConstants>，
  把 <Compile> 清单换成现场扫出来的文件表，输出到 Temp/compile-gate/Gate.csproj。
  模板里的相对 HintPath（Library\ScriptAssemblies\…）会一并改成绝对路径，
  否则工程搬到 Temp/ 下就解析不到 DLL。

诊断计数口径：**去重后的逐条诊断**（路径(行,列) + 级别 + 编号）。
  坑：一个工程被别的工程 ProjectReference 时会重复编译，同一条诊断打印多遍；
  "匹配到几行" ≠ "有几条警告"。另外中文诊断在本机控制台会按 GBK 解成乱码，
  所以脚本对子进程设 DOTNET_CLI_UI_LANGUAGE=en —— 解析不依赖措辞，输出也不会花。

用法：
  pwsh Tools/compile-gate.ps1              # 守卫 + 生成 + 编译
  pwsh Tools/compile-gate.ps1 -NoBuild     # 只跑守卫 + 生成工程
  pwsh Tools/compile-gate.ps1 -Seal        # 把当前警告口径与守卫放行项封印进 json（只在"确实修好了"后跑）

退出码：0 = 0 error 且没有新增警告 / 新增守卫违规；1 = 否则。
#>
[CmdletBinding()]
param(
    [switch]$NoBuild,
    [switch]$Seal
)

$ErrorActionPreference = 'Stop'

# 子进程输出固定英文：既避开控制台 GBK 乱码，也让诊断正则不依赖中文措辞
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$env:DOTNET_NOLOGO = '1'

$root      = Split-Path -Parent $PSScriptRoot
$outDir    = Join-Path $root 'Temp/compile-gate'
$gateProj  = Join-Path $outDir 'Gate.csproj'
$gateEditorProj = Join-Path $outDir 'GateEditor.csproj'
$cfgPath   = Join-Path $PSScriptRoot 'compile-gate.json'
$utf8      = [System.Text.UTF8Encoding]::new($false)

$template = Join-Path $root 'Assembly-CSharp.csproj'
if (-not (Test-Path -LiteralPath $template)) {
    # 全仓脚本都进了 asmdef 之后 Unity 不再生成 Assembly-CSharp.csproj，退而取引用最全的那份当模板
    # 引用最多的那份当模板：asmdef 拆开后每份 csproj 只带自己那层需要的包，
    # 挑错模板会让别的层凭空缺引用（CS0246 假红）
    $cand = @(Get-ChildItem $root -File -Filter '*.csproj' |
            Where-Object { $_.Name -notmatch '^CompileGate' } |
            Sort-Object { ([regex]::Matches((Get-Content -Raw -LiteralPath $_.FullName), '<Reference Include=')).Count } -Descending)
    if ($cand.Count -eq 0) {
        throw '找不到任何 .csproj —— 先让 Unity / 团结引擎在编辑器里重新生成工程文件'
    }
    $template = $cand[0].FullName
}
if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

# ======================================================================
# 1 · 守卫（文本判据：编译门兜不住的那几条）
# ======================================================================

# 层次只能单向：Presentation → Logic → Data → Foundation（AGENTS.md §2）
$layerOf = {
    param([string]$rel)
    if ($rel -match '^Assets/Scripts/Foundation/') { return 'Foundation' }
    if ($rel -match '^Assets/Scripts/Data/') { return 'Data' }
    if ($rel -match '^Assets/Scripts/Logic/') { return 'Logic' }
    if ($rel -match '^Assets/Scripts/Presentation/') { return 'Presentation' }
    if ($rel -match '^Assets/Scripts/(Generated|Genereted)/') { return 'Generated' }
    return $null
}

$forbiddenTargets = @{
    'Foundation' = @('Refraction.Data', 'Refraction.Logic', 'Refraction.Presentation')
    'Data'       = @('Refraction.Logic', 'Refraction.Presentation')
    'Logic'      = @('Refraction.Presentation')
    'Generated'  = @('Refraction.Logic', 'Refraction.Presentation', 'Refraction.Data', 'Refraction.Foundation')
}

$issues = New-Object System.Collections.ArrayList

$csFiles = @(Get-ChildItem (Join-Path $root 'Assets') -Recurse -File -Filter *.cs | Sort-Object FullName)

foreach ($f in $csFiles) {
    $rel = ([System.IO.Path]::GetRelativePath($root, $f.FullName) -replace '\\', '/')
    $layer = & $layerOf $rel
    if (-not $layer) { continue }

    $lines = [System.IO.File]::ReadAllLines($f.FullName)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $ln = $lines[$i]
        $trim = $ln.TrimStart()
        # 只看真正的 using 指令：注释里的 "using …" 是说明文字，不算引用
        if ($trim.StartsWith('//') -or $trim.StartsWith('*') -or $trim.StartsWith('/*')) { continue }
        if ($trim -notmatch '^using\s+(static\s+)?([A-Za-z_][\w.]*)') { continue }

        $target = $Matches[2]
        foreach ($bad in $forbiddenTargets[$layer]) {
            if ($target -eq $bad -or $target.StartsWith($bad + '.')) {
                [void]$issues.Add([pscustomobject]@{
                        Key = "layer:$rel"
                        Msg = "$rel`: 越层引用 $layer → $target（第 $($i + 1) 行）"
                    })
                break
            }
        }
    }

    # 驱动入口：只许 GameRoot（AGENTS.md §5）
    if ($rel -notmatch '/Root/GameRoot\.cs$') {
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match '^\s*(private|public|protected|internal)?\s*void\s+(Update|FixedUpdate)\s*\(\s*\)') {
                [void]$issues.Add([pscustomobject]@{
                        Key = "driver:$rel"
                        Msg = "$rel`: 私自声明 $($Matches[2])（第 $($i + 1) 行）—— 驱动只许走 GameRoot"
                    })
            }
        }
    }
}

# ======================================================================
# 2 · 生成临时工程（模板 = 仓库里的 Unity csproj，清单 = 现场扫描）
#     有 asmdef 时按 asmdef 逐程序集建工程，引用关系照抄 asmdef 的 references；
#     没有 asmdef 时退回 Runtime / Editor 两件套。
# ======================================================================

$templateText = Get-Content -Raw -LiteralPath $template

# 模板里的相对 HintPath 改成绝对：工程要落在 Temp/ 下，相对路径会指错地方
$templateText = [regex]::Replace($templateText, '<HintPath>([^<]+)</HintPath>', {
        param($m)
        $p = $m.Groups[1].Value
        if ([System.IO.Path]::IsPathRooted($p)) { return $m.Value }
        return '<HintPath>' + (Join-Path $root $p) + '</HintPath>'
    })

function New-GateProject {
    param(
        [string]$OutPath,
        [string]$AssemblyName,
        [System.IO.FileInfo[]]$Files,
        [string[]]$KeepReferences,
        [string[]]$ProjectRefs,
        [string]$ExtraReferences
    )

    if ($Files.Count -eq 0) { return $null }

    $text = $templateText
    $text = [regex]::Replace($text, '(?m)^\s*<Compile Include="[^"]+"\s*/>\r?\n', '')
    $text = [regex]::Replace($text, '(?s)<ProjectReference.*?</ProjectReference>\s*', '')
    $text = [regex]::Replace($text, '<ProjectReference Include="[^"]+"\s*/>\s*', '')
    $text = [regex]::Replace($text, '<AssemblyName>[^<]*</AssemblyName>', "<AssemblyName>$AssemblyName</AssemblyName>")
    $text = [regex]::Replace($text, '<OutputPath>[^<]*</OutputPath>', "<OutputPath>$outDir\bin\</OutputPath>")

    # 模板的引用是全工程超集：按 asmdef 的 references 裁掉没声明的包，
    # 这样「asmdef 少写一条引用」在门禁里就是 CS0246 / CS0012，而不是等编辑器红。
    if ($null -ne $KeepReferences) {
        $engineRefPattern = '^(UnityEngine|UnityEditor|System|mscorlib|netstandard|Microsoft|Mono|Unity\.InternalAPIEngineBridge)'
        foreach ($m in [regex]::Matches($text, '(?s)<Reference Include="([^"]+)">.*?</Reference>\s*')) {
            $name = $m.Groups[1].Value
            if ($name -match $engineRefPattern) { continue }
            if ($KeepReferences -contains $name) { continue }
            $text = $text.Replace($m.Value, '')
        }
    }

    $compileXml = ($Files | ForEach-Object { '    <Compile Include="' + $_.FullName + '" />' }) -join "`n"
    $block = "  <ItemGroup>`n$compileXml`n  </ItemGroup>`n"
    if ($ProjectRefs -and $ProjectRefs.Count -gt 0) {
        $refXml = ($ProjectRefs | ForEach-Object { '    <ProjectReference Include="' + $_ + '" />' }) -join "`n"
        $block += "  <ItemGroup>`n$refXml`n  </ItemGroup>`n"
    }
    if ($ExtraReferences) {
        $block += "  <ItemGroup>`n$ExtraReferences  </ItemGroup>`n"
    }

    $anchor = '<Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets" />'
    if ($text -notmatch [regex]::Escape($anchor)) { throw "工程模板结构变了（找不到 Microsoft.CSharp.targets 导入）：$template" }
    $text = $text.Replace($anchor, $block + $anchor)

    [System.IO.File]::WriteAllText($OutPath, $text, $utf8)
    return $OutPath
}

# 测试程序集要额外的 nunit / TestRunner 引用：模板 csproj 里没有，Unity 生成时才注入。
# 包缓存目录名带版本号，按前缀找；找不到就不加，交给编译直接报错（别静默跳过整块测试）
$testReferences = ''
$nunitPkg = Get-ChildItem (Join-Path $root 'Library/PackageCache') -Directory -Filter 'com.unity.ext.nunit*' -ErrorAction SilentlyContinue |
    Select-Object -First 1
if ($nunitPkg) {
    $nunitDll = Get-ChildItem $nunitPkg.FullName -Recurse -File -Filter 'nunit.framework.dll' -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($nunitDll) {
        $testReferences += '    <Reference Include="nunit.framework"><HintPath>' + $nunitDll.FullName + '</HintPath></Reference>' + "`n"
    }
}
foreach ($asm in @('UnityEngine.TestRunner', 'UnityEditor.TestRunner')) {
    $dll = Join-Path $root "Library/ScriptAssemblies/$asm.dll"
    if (Test-Path -LiteralPath $dll) {
        $testReferences += '    <Reference Include="' + $asm + '"><HintPath>' + $dll + '</HintPath></Reference>' + "`n"
    }
}

$asmdefFiles = @(Get-ChildItem (Join-Path $root 'Assets') -Recurse -File -Filter *.asmdef | Sort-Object FullName)
$asmdefs = @()
foreach ($a in $asmdefFiles) {
    $json = Get-Content -Raw -LiteralPath $a.FullName | ConvertFrom-Json
    $asmdefs += [pscustomobject]@{
        Name = [string]$json.name
        Dir  = $a.Directory.FullName
        Refs = @($json.references)
    }
}

$projects = @()

if ($asmdefs.Count -gt 0) {
    # 文件归属离它最近的 asmdef 目录（子目录里的 asmdef 覆盖父目录），与 Unity 的划分一致
    $groups = @{}
    foreach ($ad in $asmdefs) { $groups[$ad.Name] = New-Object System.Collections.ArrayList }
    $looseFiles = New-Object System.Collections.ArrayList

    foreach ($f in $csFiles) {
        $best = $null
        foreach ($ad in $asmdefs) {
            $prefix = $ad.Dir.TrimEnd([char]'\') + '\'
            if ($f.FullName.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
                if ($null -eq $best -or $ad.Dir.Length -gt $best.Dir.Length) { $best = $ad }
            }
        }
        if ($best) { [void]$groups[$best.Name].Add($f) } else { [void]$looseFiles.Add($f) }
    }

    foreach ($ad in $asmdefs) {
        $files = @($groups[$ad.Name])
        if ($files.Count -eq 0) { continue }

        $projRefs = @()
        foreach ($r in $ad.Refs) {
            if ($groups.ContainsKey($r)) { $projRefs += (Join-Path $outDir ($r + '.csproj')) }
        }
        $extra = ''
        if (($ad.Refs -contains 'UnityEngine.TestRunner') -or ($ad.Refs -contains 'UnityEditor.TestRunner')) {
            $extra = $testReferences
        }

        $out = Join-Path $outDir ($ad.Name + '.csproj')
        $null = New-GateProject -OutPath $out -AssemblyName $ad.Name -Files $files `
            -KeepReferences @($ad.Refs) -ProjectRefs $projRefs -ExtraReferences $extra
        $projects += $out
        Write-Host ("  {0}：{1} 个 .cs" -f $ad.Name, $files.Count) -ForegroundColor DarkGray
    }

    # 不在任何 asmdef 目录下的脚本：Unity 里会落进 Assembly-CSharp，门禁给它们一个兜底工程
    if ($looseFiles.Count -gt 0) {
        $looseRefs = @($asmdefs | ForEach-Object { Join-Path $outDir ($_.Name + '.csproj') })
        $out = Join-Path $outDir 'CompileGateLoose.csproj'
        $null = New-GateProject -OutPath $out -AssemblyName 'CompileGateLoose' -Files @($looseFiles) `
            -KeepReferences $null -ProjectRefs $looseRefs -ExtraReferences ''
        $projects += $out
        Write-Host ("  （无 asmdef 归属）：{0} 个 .cs" -f $looseFiles.Count) -ForegroundColor DarkYellow
    }

    Write-Host ("asmdef 工程：{0} 个程序集 / {1} 个源文件；模板 {2}" -f `
            $projects.Count, $csFiles.Count, (Split-Path -Leaf $template)) -ForegroundColor DarkGray
} else {
    # 旧行为：没有 asmdef 时按 Editor 目录拆两件套
    $runtimeFiles = @($csFiles | Where-Object { $_.FullName -notmatch '[\\/]Editor[\\/]' })
    $editorFiles = @($csFiles | Where-Object { $_.FullName -match '[\\/]Editor[\\/]' })

    $null = New-GateProject -OutPath $gateProj -AssemblyName 'CompileGate' -Files $runtimeFiles `
        -KeepReferences $null -ProjectRefs @() -ExtraReferences ''
    $projects += $gateProj

    if ($editorFiles.Count -gt 0) {
        $null = New-GateProject -OutPath $gateEditorProj -AssemblyName 'CompileGateEditor' -Files $editorFiles `
            -KeepReferences $null -ProjectRefs @($gateProj) -ExtraReferences $testReferences
        $projects += $gateEditorProj
    }

    Write-Host ("工程：{0} 个 .cs 进 Gate，{1} 个进 GateEditor；模板 {2}" -f `
            $runtimeFiles.Count, $editorFiles.Count, (Split-Path -Leaf $template)) -ForegroundColor DarkGray
}

# ======================================================================
# 3 · 编译 + 诊断计数
# ======================================================================

$log = @()
if (-not $NoBuild) {
    Write-Host ''
    Write-Host '编译：' -ForegroundColor Cyan
    foreach ($p in $projects) {
        $log += & dotnet build $p -v minimal -nologo 2>&1
    }
    # 只打有信息量的行：MSB3277（引擎 shim 噪音）与 restore 寒暄一律不刷屏；
    # 同一条诊断 dotnet 会打印两遍（编译阶段 + 末尾汇总），这里去重。
    $printed = @{}
    foreach ($l in $log) {
        $s = [string]$l
        if ($s -match 'warning MSB3277') { continue }
        if ($s -match '^\s*(Determining projects to restore|Nothing to do\.|All projects are up-to-date|Restored )') { continue }
        if ($s -match '^\s*Time Elapsed') { continue }
        if ([string]::IsNullOrWhiteSpace($s)) { continue }
        if ($printed.ContainsKey($s)) { continue }
        $printed[$s] = $true
        Write-Host $s
    }
}

function Get-Diagnostics {
    param([object[]]$Log)

    $seen = @{}
    foreach ($line in $Log) {
        $m = [regex]::Match([string]$line, '^(.*?)\((\d+),(\d+)\):\s+(error|warning)\s+([A-Z]+\d+)\s*:')
        if (-not $m.Success) { continue }
        $key = $m.Groups[1].Value + '|' + $m.Groups[2].Value + '|' + $m.Groups[5].Value
        if (-not $seen.ContainsKey($key)) {
            $seen[$key] = [pscustomobject]@{
                File  = $m.Groups[1].Value
                Line  = [int]$m.Groups[2].Value
                Level = $m.Groups[4].Value
                Code  = $m.Groups[5].Value
            }
        }
    }
    return @($seen.Values)
}

$diags = Get-Diagnostics -Log $log
$errors = @($diags | Where-Object { $_.Level -eq 'error' })
$warns  = @($diags | Where-Object { $_.Level -eq 'warning' })

# ======================================================================
# 4 · 基线（Tools/compile-gate.json）
# ======================================================================

$cfg = $null
if (Test-Path -LiteralPath $cfgPath) { $cfg = Get-Content -Raw -LiteralPath $cfgPath | ConvertFrom-Json }

# 引擎自带的 netstandard shim 版本冲突：与代码无关（AGENTS.md §1）
$ignoredCodes = @('MSB3277')

$warnCount = @{}
foreach ($w in $warns) { if ($ignoredCodes -contains $w.Code) { continue }; $warnCount[$w.Code] = 1 + [int]$warnCount[$w.Code] }

$guardAllow = @()
$warnBaseline = @{}
if ($cfg) {
    if ($cfg.guardAllow) { $guardAllow = @($cfg.guardAllow) }
    if ($cfg.warningBaseline) { foreach ($p in $cfg.warningBaseline.PSObject.Properties) { $warnBaseline[$p.Name] = [int]$p.Value } }
    if ($cfg.ignoredCodes) { $ignoredCodes = @($cfg.ignoredCodes) }
}

$newGuard = @($issues | Where-Object { $guardAllow -notcontains $_.Key })

$warnFailures = @()
foreach ($code in $warnCount.Keys) {
    $allowed = 0
    if ($warnBaseline.ContainsKey($code)) { $allowed = $warnBaseline[$code] }
    if ($warnCount[$code] -gt $allowed) {
        $warnFailures += "$code：$($warnCount[$code]) 条 > 基线 $allowed 条"
    }
}

if ($Seal) {
    $head = & git -C $root rev-parse --short HEAD 2>$null
    if (-not $head) { $head = 'nogit' }
    $obj = [ordered]@{
        note         = '编译门基线：warningBaseline 是逐警告编号的存量条数（只降不升）；guardAllow 是边界/驱动守卫的存量放行项（Key 形如 layer:路径 或 driver:路径）；ignoredCodes 是与代码无关的构建噪音。修好一处就跑 -Seal 让它从表里消失。口径与用法见 Tools/compile-gate.ps1 文件头。'
        sealedAt     = [string]$head
        sealedOn     = (Get-Date -Format 'yyyy-MM-dd')
        warningBaseline = $warnCount
        ignoredCodes = $ignoredCodes
        guardAllow   = @($issues | ForEach-Object { $_.Key } | Sort-Object -Unique)
    }
    $obj | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $cfgPath -Encoding utf8
    Write-Host ''
    Write-Host ("封印完成：警告 {0} 类（{1} 条），守卫放行 {2} 项  (sealedAt={3})" -f `
            $warnCount.Count, (($warnCount.Values | Measure-Object -Sum).Sum), @($obj.guardAllow).Count, $head) -ForegroundColor Green
    exit 0
}

# ======================================================================
# 5 · 报告
# ======================================================================

Write-Host ''
Write-Host ("错误 {0} 条 / 警告 {1} 条（已按编号去重，忽略 {2}）" -f `
        $errors.Count, (($warnCount.Values | Measure-Object -Sum).Sum), ($ignoredCodes -join ',')) `
    -ForegroundColor $(if ($errors.Count -eq 0) { 'Green' } else { 'Red' })

if ($errors.Count -gt 0) {
    $errors | Select-Object -First 20 | ForEach-Object {
        Write-Host ("  {0}({1}): {2}" -f $_.File, $_.Line, $_.Code) -ForegroundColor Red
    }
}

if ($warnFailures.Count -gt 0) {
    Write-Host "`n新增警告（基线外的编号，或条数超基线）：" -ForegroundColor Red
    $warnFailures | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    Write-Host '  新警告不许用 #pragma warning disable 掩盖（AGENTS.md §1）。' -ForegroundColor Red
}

if ($newGuard.Count -gt 0) {
    Write-Host "`n新增守卫违规（编译门兜不住的那几条）：" -ForegroundColor Red
    $newGuard | ForEach-Object { Write-Host "  $($_.Msg)" -ForegroundColor Red }
}

if (-not $cfg) {
    Write-Host "`n没有基线文件（$cfgPath）：本次只做体检，不做拦截。确认无误后跑 pwsh Tools/compile-gate.ps1 -Seal。" -ForegroundColor Yellow
    exit 0
}

if ($errors.Count -gt 0 -or $warnFailures.Count -gt 0 -or $newGuard.Count -gt 0) {
    Write-Host "`nGATE FAIL" -ForegroundColor Red
    exit 1
}

Write-Host 'GATE OK：0 error，警告与基线一致，没有新增越层 / 驱动违规。' -ForegroundColor Green
exit 0
