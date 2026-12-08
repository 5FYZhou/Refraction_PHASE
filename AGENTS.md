# AGENTS.md

> 本文件是所有参与「折光·PHASE」工程的 AI Agent 的**最高行为宪章**。
> 任何代码生成、修改、重构必须严格无条件遵守以下纪律。

工程底盘：Unity（团结引擎 2022.3.62t17）、2D + URP、Input System、**七个 asmdef**（见 §2）。

---

## 1. 唯一机器判据：编译门 (Compile Gate)

你在本工程的任何代码改动，最终的唯一验收标准是执行并全绿通过：

```bash
pwsh Tools/compile-gate.ps1
```

- **通过判据**：**0 error**，且输出 `GATE OK`。
- 它按 asmdef 逐个程序集建临时工程再编译：**引用没写在 asmdef 里就是 `CS0246`**，
  边界因此由编译器兜底；脚本另外保留越层 `using` 与「只有 `GameRoot` 有 Update / FixedUpdate」两条文本守卫。
- **警告基线**：记在 `Tools/compile-gate.json`（2026-12-08 封印：0 条）。**新增任何 warning 视为不合规**，
  不许用 `#pragma warning disable` 掩盖。`MSB3277`（`System.Net.Http` 版本冲突）来自引擎 netstandard shim，不计。
- **裸 build 不再是等价判据**：全仓代码进 asmdef 后 Unity 不再生成 `Assembly-CSharp.csproj`（会消失）。
  要手工编一次，就编 Unity 生成的 `Refraction.Presentation.csproj` 这类工程——它的 `<ProjectReference>` 会带上下游程序集。
- 编辑器内编译（团结引擎）同样必须 0 error；两者不一致时以编辑器为准并回头查出原因。

---

## 2. 四层分层与边界铁律

层次依赖具有严格单向性：`Presentation ➔ Logic ➔ Data ➔ Foundation`。

```text
  [Refraction.Presentation]  ← 表现层/组合根/MonoBehaviour/物理探针/UI/驱动
              │
              ▼
    [Refraction.Logic]       ← 纯业务逻辑/状态机/输入缓冲/关卡推进（严禁碰场景）
              │
              ▼
    [Refraction.Data]        ← 调参 SO（PlayerConfig）与纯数值定义
              │
              ▼
  [Refraction.Foundation]    ← 纯地基：Singleton/Require/Cooldown/StateMachine，谁都能引它
```

物理目录与命名空间严格对齐：`Assets/Scripts/{Foundation,Data,Logic,Presentation}/**` ↔ `Refraction.{Foundation,Data,Logic,Presentation}.**`。

### 🔴 程序集划分：引用写在 `.asmdef` 里，就是硬边界

| 程序集 | 目录 | references |
|---|---|---|
| `Refraction.Foundation` | `Assets/Scripts/Foundation/` | — |
| `Refraction.Data` | `Assets/Scripts/Data/` | Foundation |
| `Refraction.Generated` | `Assets/Scripts/Generated/` | Unity.InputSystem |
| `Refraction.Logic` | `Assets/Scripts/Logic/` | Foundation、Data、Generated、Unity.InputSystem |
| `Refraction.Presentation` | `Assets/Scripts/Presentation/` | Foundation、Data、Logic、InputSystem、TextMeshPro、Cinemachine、Universal RP、VisualScripting |
| `Refraction.Editor` | `Assets/Editor/`（Editor only） | 全部 runtime |
| `Refraction.Tests.Editor` | `Assets/Tests/`（Editor only + TestAssemblies） | 全部 runtime + TestRunner |

- **引用只能朝下**：往上多写一条 = 边界破了。破坏方式只有两种——改 `.asmdef`，或把文件挪进上层目录，两者都要在交付说明里点名。
- **新增第三方包**：先把包名写进对应层的 `.asmdef` references，再用 `using`。asmdef 之间**不自动传递**，别指望 `Assembly-CSharp` 的隐式引用。
- `Assets/Scripts/` **根目录不许放 `.cs`**：没有 asmdef 归属会落进 `Assembly-CSharp`，那边引用不到分层类型。
- 编辑器代码只能放 `Assets/Editor/`、测试只能放 `Assets/Tests/`：放进 runtime 目录会跟着打进包，且 runtime asmdef 用不了 `UnityEditor`。
- 改 `.asmdef` 必须同批更新本表格与 `Tools/compile-gate.ps1` 的判定（它按 asmdef 分组建工程，名字对不上会漏编）。

### 🔴 目录与 `.meta` 归 Unity 管，AI 只碰 `.cs` 与文本资源

- 目录已统一为正确拼写：`Assets/Scripts/Presentation/`、`Assets/Scripts/Generated/`。**不许再出现** `Presentaion` / `Genereted` 这类历史拼写。
- **严禁 AI 手写、编辑、删除任何 `.meta`**：`.meta` 一律由 Unity 导入时自动生成（新 `.cs` 只要落到磁盘，编辑器刷新就会补上）。
  guid 是 56 字符 base64，手写错一位会被 `AssetDatabase` **静默忽略**，表现为引用丢失、预制体字段变 `None`，编译门完全查不出来。
- 重命名 / 移动 / 删除资源请在 Unity 的 Project 窗口里做（或用 Unity 的 API），不要用文件管理器或脚本批量搬目录——`.meta` 不跟着走，等于把引用全掐断。

### 🔴 逻辑层纯净度纪律 (`Logic/`)
- **严禁**继承 `MonoBehaviour`。
- **严禁**触碰场景对象（`GameObject`、`Transform`、`Component`、`Rigidbody2D`、`Tilemap`）。
- **严禁**直接读 `Time.time` / `Time.deltaTime`：时间与 Δt 必须走 `LogicContext.GameTime`（`now` / `deltaTime`）注入。
- 只允许 `Vector2`、`Vector3Int`、`Mathf` 等纯值类型，以及 `PlayerConfig` 这类纯数据 SO；表现层能力一律通过接口（`IMoveMotor`、`IDoorReader`、`IStateMove`）消费。

---

## 3. 生成物与修改禁区 (Forbidden Zones)

以下内容由工具生成，**严禁手动修改**（改了必丢）：

- `Assets/Scripts/Generated/InputSys.cs` —— InputActions 生成物。
  改键位请改 `Assets/Scripts/Presentation/Input/InputSys.inputactions`，让生成器重写。
- **所有 `*.meta`** —— 一律由 Unity 自动生成，**AI 不许创建、编辑、删除**（连"顺手补一个新文件的 .meta"都不行）。
- `Docs/**/*.txt` —— 用户手写的需求文档（`场景块需求.txt`、`玩家相关需求.txt`、`怪物通用属性接口需求.txt` 等）。
  **只读**：不许改内容、不许改文件名、不许删、不许替换成 `.md`。要记录实现取舍就另写 `.md`，别去动 `.txt`。
- `Library/`、`Temp/`、`obj/`、`Logs/` —— 编辑器缓存与构建产物。
- `*.csproj`、`*.sln`（`Assembly-CSharp.csproj`、`Refraction.*.csproj` 等）—— 编辑器生成，切分支/换版本会被整份重写；
  改程序集引用只改 `.asmdef`，别改 csproj。
- **`.asmdef` 本身是可改的文本资源**（§2），但它是编译拓扑的唯一真源：动它就必须同批跑 `compile-gate.ps1`，
  并确认 `Temp/compile-gate/` 下每个程序集都还能建出来。

---

## 4. 数据、调参与表现权责边界 (Data vs SO vs Art)

1. **调参 SO（`Assets/Scripts/Data/*.cs` + `Assets/Resources/Data/PlayerConfig.asset`）**：
   - 归程序管辖：移动/跳跃/冲刺/重力的运动学参数、输入缓冲窗口、姿态倍率与时长都在 `PlayerConfig`。
   - 编辑器内实时生效，无需重编译；**所有手感数值只许落在这里，不许散成代码里的魔法常量**。
   - 新增参数：先加字段 + 中文 `Tooltip` + `[Min]`/`[Range]` 约束，再在 asset 上调；`Tooltip` 里写清**单位与量纲**（速度 / 加速度 / 秒 / 倍率），这是逻辑层唯一能读到的契约。
2. **逻辑层只读不写 SO**：`Logic` 消费 `PlayerConfig` 的字段，**严禁**在运行时改它（会污染编辑器里的资产）。
3. **资源按需懒加载**：
   - 预制体在 `Assets/Resources/Prefabs/`（`Player`、`Door`），由表现层按需取用并经局部字典缓存。
   - **严禁**在启动时全量预加载所有 Prefab / Sprite / Tile。
4. **接口防腐**：上层只依赖 `IMoveMotor` / `IDoorReader` / `IStateMove` 等接口，底层实现换签名时**由实现侧吸收**，不许把改动推到调用方。
5. **需求文档（`Docs/*.txt`）只读**：那是用户手写的设计意图，**严禁修改**（见 §3）。
   与代码冲突时**以代码为准**；实现差异、取舍、待办一律写进 `.md`（`Docs/说明/`），不要回写 `.txt`。

---

## 5. 运行时驱动模型与生命周期 (Runtime Model)

- **唯一真单例**：全工程仅 `GameRoot` 为真单例（`Singleton<T>` + `DontDestroyOnLoad`）。任何需要全局访问的服务挂在 `GameRoot` 上，不许再开第二个单例。
- **驱动入口唯二**：
  - **严禁**在业务组件中私自编写 `Update()` / `FixedUpdate()`（当前全工程只有 `GameRoot` 有这两个方法，保持这个状态）。
  - 所有驱动收敛在 `GameRoot.Update`（渲染帧，`Tick`）与 `GameRoot.FixedUpdate`（物理帧，`FixedTick`）。
  - 场景系统实现 `ISceneRoot` 并声明 `Order`（`SceneOrder.Entry` / `Player` / `World`），由 `GameRoot` 按 Order 统一拓扑推进；`Attach` **必须幂等**，注册后**下一帧**才 Attach（别在注册当场就跑装配）。
  - `Attach` 里再注册的根，下一帧继续；单个根抛异常不许拖垮其余根。
- **UI 与服务**：
  - 场景内**严禁**放置 `Canvas`、`EventSystem`、第二个 `AudioListener`、额外 UI 摄像机。由 `UIMgr` 统一持有常驻四层（`Bottom` / `Middle` / `Top` / `System`）。
  - UI 开关只走 `UIMgr.ShowPanel<T>()` / `HidePanel<T>()`；**面板预制体名必须与面板类名一致**（`UIMgr` 用 `typeof(T).Name` 找资源）。

---

## 6. 高性能与 2D 避坑铁律 (0 GC & Guardrails)

1. **热路径 0 GC (Hot-Path 0 GC)**：
   在 `Tick`、`FixedTick`、`State.Tick`、`BeginStep` / `Commit`、`OnTriggerEnter2D`、`TakeDamage` 等每帧或高频调用链中：
   - **严禁** LINQ。
   - **严禁**闭包分配与匿名 lambda（改用静态委托或成员方法）。
   - **严禁**每帧 `new List` / `new T[]` / `ToArray()`（用类字段复用或 Scratch 缓冲；仅在"确实有新增项"这种一次性分支里允许）。
   - **严禁**在热路径 `GetComponent`（在 `Awake`/`Attach` 里缓存引用）。
2. **2D 渲染与物理**：
   - 刚体必须：`freezeRotation = true`、`interpolation = Interpolate`。
   - **重力只有一套**：`PlayerConfig.enableGravity = true` 时刚体 `gravityScale` 必须为 `0`，否则逻辑重力与物理重力叠加，跳跃高度直接失控。
   - 物理检测优先复用 `Physics2D.CircleCast` / `CapsuleCast`（自带结果结构体，无分配），避免 `OverlapCircle` 之类的数组版本。
   - 排序强制用 `Sorting Layer` + 渲染顺序，**严禁**靠 Z 轴粗暴排序（2D URP 下 Z 只影响裁剪，不影响先后）。

---

## 7. 注释纪律 (Comment Discipline)

> 完整规范：`Docs/工程/注释规范.md`（唯一权威）。
> 机器判据已落地：`pwsh Tools/comment-lint.ps1`（退出码 0 = 通过；`-Mode report / tags / verify / seal`）。
> 基线在 `Tools/comment-budget.json`，**只许由 `-Mode seal` 改写**，不许手调数字。

注释是本工程唯一**没有编译期兜底**的产物——写多了不会编译失败、不会测试变红。
因此**注释量受预算约束**，不是"随手补点说明"的自由区。

1. **唯一判据**（每次想写注释先问这一句）：
   这条注释是不是在防止某个人做出一个「**编译器不会拦、测试不会红、只表现为手感 / 观感 / 性能错**」的改动？
   是 → 写，且压成**一行**；否 → **不写**。
2. **只写这 9 类**：跨层时序约定 / 配表与 SO 字段映射 / 单位与量纲 / 魔法值来源 / 非直觉算法依据 /
   接口契约（null 与 false 的语义）/ 已知坑与硬约束 / 静默失败 / 性能约束。
3. **禁止这 4 类**：`重复复述`（命名已说清的事）、`背景论证`（变更史、"曾经…"、"实测…"、未采纳方案）、
   `排版标签`、`冗余修饰`。进度叙事（`TODO` / 待办）不许进代码。
4. **XML 标签白名单只有 `<summary>` 和 `<remarks>`**：`<c>` `<para>` `<b>` `<i>` `<em>` `<strong>`
   `<paramref>` `<param>` `<returns>` `<list>` `<item>` `<code>` `<br>` `<p>` `<inheritdoc>`
   一律物理删除、只留其中文字；`<see cref="X"/>` 降级为纯文本 `X`。**`<summary>` / `<remarks>`
   允许在同一连续注释块内跨行开闭**（块内必须配平），其余注释仍一律单行。
5. **预算只降不升**：动过的文件，注释字符数不得超过改动前（新增文件的额度 = `max(8.0 × 代码行, 250)`，
   约合 5 条文档注释，见规范 §5.2）。确需突破必须在交付说明里写明理由，不许"顺手把红线改成合法"。
6. **改注释 == 改代码**：同样要过编译门。清理注释时不许顺手改代码 token、缩进、
   字符串字面量（`[Tooltip("…")]` 里的中文**是代码**）、行尾风格或 BOM。

---

## 8. Agent 执行改动工作流 (DoD Checklist)

当你接受任务并准备交付代码时，必须按顺序自检：
- [ ] 1. 物理目录与命名空间严格对齐（`Assets/Scripts/**` ↔ `Refraction.**`）。
- [ ] 2. 没有越层引用：`Foundation` / `Data` / `Logic` 里搜不到 `Refraction.Presentation`，`.asmdef` 的 references 也只指向下层。
- [ ] 3. **没有手写 / 手改 / 删除任何 `.meta`**（新文件交给 Unity 生成）；没有改 `Docs/**/*.txt`。
- [ ] 4. 没有触碰任何生成物禁区（`Generated/InputSys.cs`、`Library/`、`Temp/`、`obj/`、`*.csproj`）。
- [ ] 5. 热路径无堆内存分配（0 GC），没有新增 `Update` / `FixedUpdate`。
- [ ] 6. `pwsh Tools/comment-lint.ps1` → `LINT OK`（预算不超、无新增白名单外标签）；改了注释再加
      `-Mode verify -Base <上一个已验收提交>` → `VERIFY PASS`。
- [ ] 7. `pwsh Tools/compile-gate.ps1` → `GATE OK`（0 error、警告不超基线、无新增越层 / 驱动违规）。
      它按 asmdef 逐程序集编译，所以「asmdef 少写引用」也会在这里红；裸 build 单份 csproj 已不是等价判据。
- [ ] 8. 测试按 §9 写在 `Assets/Tests/Runtime/Editor/`、**中文 + `Test`** 命名；写完后**没有自己跑测试、没有动编辑器进程**。
- [ ] 9. 新增或改名的事件符合 §10：请求以 `Request` 开头，事实是过去式；订阅点与 `Unsubscribe` 成对，无残留旧名。
- [ ] 10. 改动涉及策划可调项（SO 字段、预制体可调字段、资源路径）时，已在 §12 的当天交接文件里补条目；没有漏记、没有新建错日期、没有回写历史文件。

---

## 9. 测试规范 (Test Discipline)

- **只走 Unity 的测试模式**：用 Unity Test Framework（NUnit）写 EditMode 测试，由人在编辑器的 Test Runner
  （`Window ▸ General ▸ Test Runner ▸ EditMode`）里运行。
  **严禁**自带 runner：不许 `dotnet test`、不许写 `Main`、不许装 xUnit / MSTest，也不许把测试塞进
  `Assets/Scripts` 冒充运行时代码。
- **路径**：`Assets/Tests/Runtime/Editor/`（现有唯一测试 `外部速度Test.cs` 就在这），归 `Refraction.Tests.Editor`
  程序集（`Assets/Tests/Refraction.Tests.Editor.asmdef`，Editor only + TestAssemblies）。**新测试放进这个目录即自动归属**，
  不需要也不许自己再加 asmdef。
- **命名**：文件名 = 类名 = **中文 + `Test`**，例如 `地块效果Test.cs`、`外部速度Test.cs`。
  不写英文前缀、不用英文 `*Tests` 复数形式。
  - 命名空间统一 `Refraction.Tests`，类用 `public sealed class`。
  - `[Test]` 方法名也用中文，`场景_期望` 用下划线断开（`后坐力_只进外部速度_不改常规速度`）。
  - 断言末尾带一句中文说明（`Assert.AreEqual(8f, _body.x, Eps, "刚体速度 = 常规 0 + 外部 8")`）——
    这是未来看红灯的人唯一的线索，省了它等于交一份看不懂的失败。
- **写完就停手，等用户跑**：
  - 交付时只说清「哪个文件、覆盖什么、期望什么」，然后**等用户在 Unity 里运行**并回报结果。
  - **严禁**结束 / 重启 / 关闭 Unity（团结引擎）进程：不许 `taskkill`、`Stop-Process`、`kill`、关窗口，
    也不许为了「让它刷新」去动 `Library/` 或人为触发 domain reload。
  - 测试文件落到磁盘后编辑器自己会导入编译；**不要**替它生成 `.meta`（§3）。
    若用例没出现在 Test Runner 里，先查文件是否落在 `Assets/Tests/` 下、是否真的带 `[Test]`；
    还不行就**报告现象**，不许改 asmdef 的 `includePlatforms` / `defineConstraints` 去"凑"。
- **红灯处置**：先判断是实现错了还是测试写错了。前者的修复只在 `Assets/Scripts`；
  **严禁**为了让灯变绿去放宽断言、改用 `[Ignore]`、跳过用例或改基线数字。
- **门禁覆盖面**：`Tools/compile-gate.ps1` 按 asmdef 编译，`Refraction.Tests.Editor` 也在内——测试写错会导致
  `GATE FAIL`，但"能编译"不等于"断言正确"，红灯语义仍以 Test Runner 为准。`comment-lint.ps1` 只扫 `Assets/Scripts/**`，
  测试里的注释靠自查。

---

## 10. 事件命名规范 (Event Naming)

`EventBus<T>` 的事件类型只有两种，别的一律不许造：

| 类别 | 语义 | 命名 | 实例 |
|---|---|---|---|
| **请求 Request** | 一方**要求**另一方干活，谁干、干不干由订阅者决定，发布者不等结果 | `Request` 开头 + **动词原形 + 对象** | `RequestNextDoor`、`RequestHitStop`、`RequestCameraShake` |
| **事实 Fact** | 某事**已经发生**，发布者只是陈述，订阅者自行反应 | **过去式**（`-ed` / 不规则过去式/过去分词） | `PlayerHealthChanged`、`WorldReversed`、`AfterimageLinkHit`、`PlayerDebugSnapshotTaken` |

1. **只有这两类**。`XxxEvent`、`XxxNotification`、`OnXxx`、`XxxMessage` 这类"中性名"一律不许：分不清是请求还是事实，订阅者就没法判断"我该不该改状态"。
2. **请求不许用 `-ed` 收尾**。`HitStopRequested` 在语法上已经是"已被请求过"（事实），却是要别人去执行——请求一律 `Request + 动词原形`。
3. **事实必须是过去式**。`PlayerHealthChanged` 对；`PlayerHealthChange`、`PlayerHealthChanging` 错。名词不能当事实名（`PlayerDebugSnapshot` → `PlayerDebugSnapshotTaken`）。
4. **同一件事的请求与事实分开命名，禁止合并**。`RequestHitStop`（请求顿帧）与 `HitStopStarted` / `HitStopEnded`（事实）是三个类型，不许塞一个 bool 凑成一个事件。
5. **落点**：跨层共享的事件结构体只放 `Assets/Scripts/Logic/Event/Events.cs`；表现层私有的调试事件可以就近定义（`PlayerDebugSnapshotTaken` 就在 `UI/Panel/`），但命名照旧受本节约束。
6. **处理器**：订阅端方法以 `On` 开头并写清事件语义（`OnRequestHitStop`、`OnWorldPolarityChanged`；`OnSnapshot` 这种同文件内不会误读的短名可留）。`Subscribe` 与 `Unsubscribe` 必须成对，静态总线不会自己忘掉旧实例。
7. **改名 = 改代码**：改事件名要同步 grep 全仓（订阅点、处理器、日志、`Docs/**/*.md` 的引用），过 `compile-gate.ps1`；`.txt` 需求文档即使写着旧名**也不许改**（§3）。

---

## 11. 工程速查

| 项 | 位置 |
|---|---|
| 单例 / 驱动入口 | `Assets/Scripts/Presentation/Root/GameRoot.cs` |
| 场景根契约与 Order | `Assets/Scripts/Presentation/ISceneRoot.cs` |
| 事件定义（请求 / 事实） | `Assets/Scripts/Logic/Event/Events.cs` |
| 逻辑入参快照（输入/世界/时间） | `Assets/Scripts/Logic/Context.cs` |
| 全部手感参数 | `Assets/Resources/Data/PlayerConfig.asset` |
| 敌人数值与共用碰撞体规则 | `Assets/Resources/Data/*.asset`、`Assets/Resources/Data/Enemy/EnemyColliderConfig.asset` |
| 程策交接（策划可调项变更记录） | `Docs/程策交接/YYYY-MM-DD.md`（规则见 `Docs/README.md`） |
| 输入绑定 | `Assets/Scripts/Presentation/Input/InputSys.inputactions` |
| 输入生成物（禁改） | `Assets/Scripts/Generated/InputSys.cs` |
| 程序集划分 | `Assets/Scripts/{Foundation,Data,Logic,Generated,Presentation}/*.asmdef`、`Assets/Editor/`、`Assets/Tests/` |
| 测试位置 | `Assets/Tests/Runtime/Editor/`（中文 + `Test.cs`） |
| 状态机说明 | `Docs/说明/玩家状态机.md` |
| 注释规范 | `Docs/工程/注释规范.md` |
| 门禁脚本（注释 / 编译） | `Tools/comment-lint.ps1`、`Tools/compile-gate.ps1`（说明见 `Tools/README.md`） |

---

## 12. 程策交接 (Designer Handover Log)

策划与美术不看代码。凡是他们**能在 Inspector 或资产里调**的东西发生增删改，都必须在
`Docs/程策交接/YYYY-MM-DD.md`（本地日期，一天一个文件）里留一条。**这份记录由 AI 维护，策划侧只读。**

**必须记的**

- 新增整份 `.asset`（SO）：**只写它叫什么、放在哪**，字段含义交给 Inspector 的 `Tooltip`，不复述。
- SO 字段新增 / 改名 / 删字段 / 改默认值——只写「哪个资产多了什么」，不列数值。
- 预制体上被策划调的可调字段：新增字段、挪节点、删字段。
- `Assets/Resources/` 下预制体与资产**改名、挪目录**（策划的旧路径会直接失效）。
- 新增的可视化开关 / 调试绘制项。

**不用记的**

- 纯内部实现：私有方法、状态机内部、性能优化、纯表现代码。
- 只在代码里生效、Inspector 上不可见的东西。
- **2026-11-24 之前就存在的可调项**：策划已经知道，不追述、不补登记。

**写法**（完整规则在 `Docs/README.md`，不要另立一套）

1. 大标题 = 对象：`## 玩家`、`## 敌人-Warrior`、`## 场景-存档点`、`## 场景-视差背景`；
   同一对象在一个文件里只出现一次。
2. 小标题**只写有内容的**，顺序固定 `### 新增` / `### 修改` / `### 删除`；某类今天没有就不写，**不写「无」占位**。
3. 每条一行：`- 名称（Inspector 显示名 / 代码字段名） — 完整路径 ▸ 节点 ▸ 组件`。名称在前、路径在后，
   中间用 `—`；路径**必须真实可点**，不许写「在 Player 上」。
4. **默认不写说明**，一项一句话 ≤ 30 字（路径、名称不计）。只有「不写就会理解错」时才补一句短括号：
   局部坐标要填正数、改了要重进、资产还没建。
5. **不写**：字段列表、单位量纲、默认值、调参建议、Tooltip 原文、变更史、TODO、调用链。

**时机**：和代码改动同一次交付完成，不许"下次补"。当天文件不存在就新建（标题 + 只含有内容的小标题，
一条也算）；**只追加当天文件**，历史日期只在写错时订正。
`Docs/**/*.txt` 需求文档仍然只读（§3），交接写的是"现在能调什么"，两者不混。
