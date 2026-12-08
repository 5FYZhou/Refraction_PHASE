<div align="center">

# 折光 · PHASE

**命中积攒极性，满槽翻转世界——白昼用子弹与折跃连线，黑夜用突进与弹反。**

![团结引擎 2022.3.62t17](https://img.shields.io/badge/Engine-2022.3.62t17-2f6feb.svg?style=flat-square)

![URP 2D](https://img.shields.io/badge/Render-URP%202D-2ea043.svg?style=flat-square)

![四层架构](https://img.shields.io/badge/Architecture-Presentation%20%E2%86%92%20Logic%20%E2%86%92%20Data%20%E2%86%92%20Foundation-d97706.svg?style=flat-square)

![7 个 asmdef](https://img.shields.io/badge/Assemblies-7%20asmdef-7c3aed.svg?style=flat-square)

![12 关 · 2 Boss](https://img.shields.io/badge/Content-Level%201--12%20%C2%B7%202%20Bosses-1f6feb.svg?style=flat-square)

![折光 PHASE 主视觉](<Assets/Resources/Art/UI/UI_title screen.jpg>)

</div>

---

## 游戏介绍

**《折光 · PHASE》** 是一款 2D 横版动作平台游戏。玩家在一座会随「世界极性」反色的遗迹中前进：白世界用远程子弹作战，并把冲刺留下的残影连成折跃网络；黑世界改用近战平劈、三向突进和子弹弹反。攻击命中会积攒极性，满槽后按 `Q` 翻转整个世界——同时回满生命，敌人也换一套行为。

```mermaid
flowchart LR
    A["⚔️ 命中敌人 / 弹反"] --> B["🔋 极性槽积攒"]
    B -->|"满槽"| C["🌗 Q 翻转世界 · 回满血"]
    C --> D["🤍 白：射击 / 充能 / 残影折跃"]
    C --> E["🖤 黑：平劈 / 突进 / 弹反"]
    D --> A
    E --> A
```

### 核心机制

- **双形态战斗**：白形态可平射与斜向射击，开火带后坐力；黑形态按竖直输入分平劈 / 斜上突进 / 斜下突进，下蹲时改为水平突进。突进本体无敌，命中或弹反可返还空中突进次数。
- **充能与折跃**（仅白形态）：蓄满后冲刺落下残影，相邻残影之间连线；玩家子弹进入连线后沿链传输，穿线时结算一次伤害。残影有寿命与数量上限，最早的一枚会被顶替。
- **弹反**（仅黑形态）：按住攻击键在朝向 / 上下方向展开弹反范围，把敌弹就地改写阵营与伤害弹回去；弹回的子弹可穿墙、只打敌人。蹲姿仍可开上下弹反，但与近战的分流规则不同。
- **世界反转**：极性跨关保留，地面颜色按设计色反相（RGB 取反、alpha 不动）；玻璃地面还会镜像子弹。黑世界里的敌人不再追击，但开火照常——「变黑」不是无敌，而是换一套解题方式。
- **关卡推进**：存档点回血并触发火花演出；门连接关卡，落点与复活状态跨场景保存。现已实装 `Level_1` ~ `Level_12`，含 **Mmfly** 与 **Flylz** 两场 Boss 战；击败 Flylz 后接制作人员字幕。设计案中的 13~16 关仍在规划中。

### 操作键位

| 键位           | 动作        | 说明               |
| ------------ | --------- | ---------------- |
| `WASD` / 方向键 | 移动        | 手柄左摇杆 / 十字键同样可用  |
| `K`          | 跳跃        | 含土狼时间与输入缓冲，长按跳更高 |
| `L`          | 冲刺        | 空中有次数限制，落地补满     |
| `J`          | 攻击        | 黑形态按住开弹反，松开即收    |
| `Shift`      | 下蹲        | 蹲姿可走、可开火、可开水平突进  |
| `O`          | 充能        | 仅白形态；蓄满后冲刺落残影    |
| `Q`          | 世界反转      | 极性满槽才生效，同时回满生命   |
| `W`          | 交互        | 靠近可交互对象时触发       |
| `Esc` / `F`  | 暂停 / 切换面板 | —                |

> 编辑器调试：Y 键切换玩家无敌（仅编辑器构建），面板会显示当前状态。

---

## 项目框架

### 运行环境与入口

- **引擎**：团结引擎 `2022.3.62t17`，2D + URP，Input System；代码按四层拆成 7 个 asmdef（含编辑器与测试：`Refraction.Foundation / Data / Generated / Logic / Presentation / Editor / Tests.Editor`），引用只朝下，规则见 `AGENTS.md` §2。
- **入口场景**：`Assets/Scenes/Begin.scene` → `Assets/Scenes/Levels/Level_1.scene` … `Level_12.scene`；另有 `Assets/Scenes/TestScene.scene` 供调试。
- **只读生成物**：`Assets/Scripts/Generated/InputSys.cs` 由 `InputSys.inputactions` 生成，改键位请改输入资产；所有 `.meta` 由 Unity 生成，手工修改无效。

### 四层架构

```mermaid
graph TD
    P["Presentation<br/>GameRoot 组合根 · MonoBehaviour · 物理探针 · UI · 特效 · 相机"]
    L["Logic<br/>纯 C# 状态机 · 输入快照 · 事件 · 关卡推进（禁 MonoBehaviour / 场景引用）"]
    D["Data<br/>ScriptableObject 调参 · 纯数值定义"]
    F["Foundation<br/>Singleton · StateMachine · Cooldown · Require"]
    P --> L --> D --> F
    L --> F
```

依赖**严格单向**：`Presentation → Logic → Data → Foundation`。目录与命名空间一一对应（`Assets/Scripts/{Foundation,Data,Logic,Presentation}/**` ↔ `Refraction.{Foundation,Data,Logic,Presentation}.**`）。四层边界由 `.asmdef` 兜底：引用只许朝下，往上写一条就是 `CS0246`，编译器直接拦住。

| 程序集                       | 目录                                            | references                                                                    |
| ------------------------- | --------------------------------------------- | ----------------------------------------------------------------------------- |
| `Refraction.Foundation`   | `Assets/Scripts/Foundation/`                  | —                                                                             |
| `Refraction.Data`         | `Assets/Scripts/Data/`                        | Foundation                                                                    |
| `Refraction.Generated`    | `Assets/Scripts/Generated/`                   | Unity.InputSystem                                                             |
| `Refraction.Logic`        | `Assets/Scripts/Logic/`                       | Foundation、Data、Generated、Unity.InputSystem                                   |
| `Refraction.Presentation` | `Assets/Scripts/Presentation/`                | Foundation、Data、Logic、InputSystem、TextMeshPro、Cinemachine、URP、VisualScripting |
| `Refraction.Editor`       | `Assets/Editor/`（Editor only）                 | 全部 runtime                                                                    |
| `Refraction.Tests.Editor` | `Assets/Tests/`（Editor only + TestAssemblies） | 全部 runtime + TestRunner                                                       |

### 关键子系统

| 系统          | 落点                                                    | 设计要点                                                                                                                                                                      |
| ----------- | ----------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **驱动入口**    | `Presentation/Root/GameRoot.cs`                       | 全工程唯一真单例与唯一的 `Update` / `FixedUpdate`；按 `ISceneRoot.Order` 拓扑推进场景根，`Attach` 幂等、注册后下一帧才装配                                                                                  |
| **时间 / 事件** | `Logic/Context.cs`、`Logic/Event/Events.cs`            | 逻辑层不读 `Time.*`，只消费注入的 `LogicContext.GameTime`；事件只有 `Request*` 请求与过去式事实两类，订阅 / 退订必须成对                                                                                      |
| **玩家**      | `Logic/Actor/Player/`、`Presentation/Actor/Player/`    | 移动 / 姿态 / 攻击 / 受击四组状态机正交，充能与残影是独立计时器；对外依赖统一走 `PlayerDeps`，`GameRoot` 只认 `IPlayerAnchor`                                                                                   |
| **敌人**      | `Logic/Actor/Enemy/`、`Presentation/Actor/Enemy/`      | `EnemyLogicBase` 管黑白 / 站桩 / 视线 / 接触伤害；普通敌人由 `EnemyMgr` 统一登记与回收，Boss（Mmfly / Flylz）走各自的战斗房间；颜色反色唯一入口是 `ColorInvert.Of(...)`                                                |
| **战斗**      | `Logic/Combat/`、`Presentation/Combat/`                | 全局单 `BulletField` 与池化子弹，`AttackBox` 结算伤害，近战命中才顿帧；`IBulletMirror` 让玻璃地面按真实穿入面反射子弹                                                                                          |
| **相机**      | `Presentation/CameraRig/`                             | 每台 vcam 的 FramingTransposer 跟随玩家，限位交给 Cinemachine Confiner2D；`CameraBound` 用 Polygon / Composite Collider2D 描述房间（凹形也可），`CameraBoundSelector` 按优先级、深度与滞回选块，切换走 Brain blend |
| **物理采样**    | `Presentation/Move/BodyProbe.cs`                      | 无状态静态探针，玩家与地面敌人共用；motor 只给参数与命中缓冲，gizmo 走 `ProbeGizmos` 保证与采样同源                                                                                                           |
| **表现 / 音频** | `Presentation/Effects/`、`Presentation/Audio/`         | 火花、残影、Boss 演出等走 `EffectModule` 的独立池；`AudioManager` 是 `GameRoot` 上的服务，入队后在 `Tick` 消费                                                                                       |
| **调参数据**    | `Assets/Scripts/Data/*.cs`、`Assets/Resources/Data/**` | `PlayerConfig`、各敌人 Config、`CameraConfig`、`AudioConfig` 等 SO 存放全部手感数值；逻辑层只读不写，字段带中文 Tooltip 与量纲                                                                            |

### 编辑器工具与工程门禁

|   |   |
| - | - |

- **地图编辑器**：`Tools ▸ Refraction ▸ Map Editor`，四角点定义几何真值，地面 / 手绘分层编辑与脏区纹理复用；数据落在 `Assets/MapEditorData/Levels|Textures/`。
- **世界地图编辑器**：`Tools ▸ Refraction ▸ World Map Editor`，只按 `sceneGuid` 引用关卡，保存摆放与连接，详见 [`Docs/说明/世界地图编辑器.md`](Docs/说明/世界地图编辑器.md)。
- **编译门**：`pwsh Tools/compile-gate.ps1` —— 按 asmdef 逐个程序集建临时工程编译，要求 0 error / 0 warning；少写引用就是 `CS0246`，另外保留越层 `using` 与「只有 GameRoot 有 Update / FixedUpdate」两条文本守卫。裸 `dotnet build` 不再是等价判据（Unity 不再生成 `Assembly-CSharp.csproj`）。
- **注释门**：`pwsh Tools/comment-lint.ps1` —— 注释预算与 XML 标签白名单；基线只许由 `-Mode seal` 改写。
- **测试**：EditMode 测试写在 `Assets/Tests/Runtime/Editor/`，归属 `Refraction.Tests.Editor` 程序集，文件名 / 类名用中文 + `Test`；由人在编辑器 `Window ▸ General ▸ Test Runner ▸ EditMode` 里运行，不用自带 runner。
- **变更交接**：涉及策划可调项，按 [`Docs/README.md`](Docs/README.md) 的规则在 `Docs/程策交接/YYYY-MM-DD.md` 记增量。

### 文档地图

| 分类           | 入口                                                                                  |
| ------------ | ----------------------------------------------------------------------------------- |
| 工程宪章         | [`AGENTS.md`](AGENTS.md)                                                            |
| 文档总索引        | [`Docs/README.md`](Docs/README.md)                                                  |
| 玩家 / 敌人状态机   | [`Docs/说明/玩家状态机.md`](Docs/说明/玩家状态机.md) · [`Docs/说明/敌人状态机.md`](Docs/说明/敌人状态机.md)     |
| 世界反转 / 跨场景数据 | [`Docs/说明/世界反转.md`](Docs/说明/世界反转.md) · [`Docs/说明/跨场景数据.md`](Docs/说明/跨场景数据.md)       |
| 战斗 / 相机      | [`Docs/说明/战斗流程.md`](Docs/说明/战斗流程.md) · [`Docs/说明/相机控制.md`](Docs/说明/相机控制.md)         |
| 地图编辑器        | [`Docs/说明/地图编辑器.md`](Docs/说明/地图编辑器.md) · [`Docs/说明/世界地图编辑器.md`](Docs/说明/世界地图编辑器.md) |
| 门禁工具         | [`Tools/README.md`](Tools/README.md)                                                |

> 文档是快照，不是契约：与代码冲突时以源码与门禁输出为准。

---

## 开发团队

分工按仓库提交记录整理：

| 成员                                                | 分工      | 主要工作                                                                |
| ------------------------------------------------- | ------- | ------------------------------------------------------------------- |
| [FYZhou](https://github.com/5FYZhou)              | 程序 / 架构 | 四层架构与 `GameRoot` 驱动模型、玩家与敌人状态机、战斗 / 子弹 / 弹反、相机与光照特效、编译门与注释门工具链      |
| [Onecat1437](https://github.com/Onecat123456)     | 策划 / 关卡 | `Level_1` ~ `Level_12` 关卡搭建、两场 Boss 的配置与战斗房间、音频配置与引导提示、UI 面板与镜头边界调试 |
| [miaomiao99520](https://github.com/miaomiao99520) | 美术      | 主角待机 / 奔跑 / 跳跃 / 下蹲 / 攻击帧动画、怪物形象、极性条与存档点等 UI 图案、主界面与场景背景素材          |

<div align="center">

*白与黑之间，只有一次翻转的距离。*

</div>
