# Boss mmfly（飞行 Boss）

> 依据代码：`Logic/Actor/Mmfly/MmflyLogic.cs`（目标 / 极性 / 技能池 / 冷却）、`MmflyMoveGroup`（七态切换）、
> `State/MmflyIdleState`、`MmflyDecideState`、`MmflyObserveState`、`MmflyApproachState`、`MmflyDiveState`、`MmflyBarrageState`、`MmflySummonState`。
> 表现层：`Presentation/Actor/Mmfly/MmflyController.cs`（装配、喂玩家位置、转 View、召唤预警、弹反转发）、
> `MmflyMinionField.cs`（小怪生成与计数）、`MmflyRebound.cs`（弹反触发器转发）。
> 执行器复用 `Presentation/Move/SpliterMotor.cs`（无重力、只探墙）。
> 数值全在 `MmflyConfig` 资产里（`Assets/Resources/Data/Enemy/MmflyConfig.asset`，需自己新建）。

与小怪零共用：只复用 `EnemyLogicBase`、`EnemyTargetInfo`、`StateGroup`、`MoveMotor`、`BulletLogic`、`EnemyTint` / `EnemySight` / `ReboundFlash` 这些框架件。

## 一、开战与结束

| 机制 | 条件 |
| --- | --- |
| 出场 | 玩家踏进 Boss 房触发器 → 战斗根 `boss.Active(true)` → 这一帧才 `Start` 装配 |
| 开战 | 玩家进入 `DetectCollider` 触发器（第一次 `Visible`）→ `Engaged` 置真，**之后不再清除** |
| 结束 | 没有脱战出口；血量归零后控制器自己收场（死亡音 + 隐藏），战斗根看到 `IsDead` 去开门 |

- **不进 `EnemyMgr`**：控制器只实现 `IManagedBoss`（`Type` / `IsDead` / `Active` / `ManagedTick`），
  由 `CombatRoot` 直接驱动（Boss 是房间拖进去的那只，战斗根不另存一份列表）。所以它不在全体刷新与调试面板的敌人列表里，
  重打靠 `Active(false)` → `Active(true)` 走 `ResetBody` 复位，别另外找刷新入口。
- **一种只打一次**：种类是 `BossType`（`Logic/Actor`，只许末尾追加），已击败的记在 `SceneContext.Bosses`（`BossBook`）里，
  跨关保留、退出播放才清。战斗根开战前查 `IsDefeated`（已打过就直接不开战），打死后 `MarkDefeated`；
  所以重进同一个场景、或第二间房拖了同一种 Boss，都不会再打。
- 没有巡逻范围、没有返回态：战斗区域就是视线触发器，触发器画多大就是能发现玩家的范围。
- 出视线之后 `EnemySight` 仍保留玩家引用，`TargetPos` 继续更新，所以 Boss 不会因为玩家绕后而呆住。
- Boss 的 `Alert` 直接等于 `Engaged`，丢目标计时对它没有意义。

## 二、每物理帧顺序

1. `SpliterMotor.SampleWorld`：探墙（身体周围圆环），地面恒为 false。
2. `BeginStep` → 条件组 → `MmflyLogic.FixedTick(ctx, target)` 写入本帧视线并锁存开战。
3. `MmflyMoveGroup.Tick`：先抢占（只有 Idle → 决策），再判 `IsDone`，最后 Tick 当前状态。
4. `ApplyGravity`（配置关重力，空转）→ `Commit`。
5. 渲染帧：`RenderTick` 按技能相位转 View、做召唤抖动与颜色闪烁。

## 三、决策循环

| 状态 | 做什么 | 结束 / 去哪 |
| --- | --- | --- |
| Idle | 原地悬浮 | 开战当帧被抢占 → 决策 |
| Decide | 悬浮面向玩家，等 `decideInterval` | 结束时按下方优先级选一个 |
| Observe | 缓慢漂移（方向随机且不朝玩家），面向玩家 | 时长到：距离 > 理想距离 → 逼近，否则回决策 |
| Approach | 朝玩家直线飞 + 轻微横向摆动 | 进到理想距离 → 决策；途中技能就绪 → 直接起手 |
| Dive / Barrage / Summon | 技能三段 | 后摇结束 → 决策 |

决策优先级（`MmflyLogic.DecideNext`）：

1. 技能池里挑一个；多个同时满足就**等概率随机**（蓄水池抽样）。
2. 玩家距离 > `idealDistance` → 逼近。
3. 否则 → 观察。

- **技能不进池的条件**：极性不符、冷却没好、玩家超出该技能的触发距离；召唤还要场上小怪没到上限。
- **逼近中断**：逼近态每帧查一次技能池，就绪就停住并直接进该技能前摇——不再等决策间隔，视为"提前进入决策"。
- Boss 在非技能时间从不锁玩家直线追击：观察态漂移、逼近态限速，两者都不改朝向以外的战斗参数。
- **二阶段**：`CurHealth ≤ maxHealth × phase2HealthRatio` 时决策间隔 × `phase2DecideScale`、逼近速度 × `phase2ApproachScale`，随血量实时生效，没有单独的二阶段状态。

## 四、黑 · 俯冲

| 阶段 | 行为 | 时长 |
| --- | --- | --- |
| 前摇 | 悬停蓄力，水平朝向跟玩家；**结束那一帧锁落点与俯冲距离** | `diveWindupTime` |
| 攻击 | 沿锁定方向匀速飞，飞满锁定距离或撞墙即结束 | 距离 / `diveSpeed` |
| 后摇 | 不移动、不转向、不索敌，可被攻击 | `diveRecoverTime` |

- 锁定距离 = 前摇结束那一刻两者连线的长度（下限 0.5 单位），所以玩家贴脸时也能冲出一小段。
- 冷却 `diveCooldown` 从**前摇起手那一帧**算，前摇 / 俯冲 / 后摇都在间隔内。
- 触发距离 `diveRange` 与 `idealDistance` 独立：前者决定能不能进技能池，后者决定要不要逼近。两者都在控制器上，Scene 里画圈。

## 五、黑 · 弹反（被动，不在技能池）

- 玩家阵营子弹进入 `ReboundCollider` 触发器 → 弹反：`Bullet.TryReflect` 改写阵营与伤害，沿原路径飞回。
- 只有黑形态能弹，冷却 `reboundCooldown` 从触发那一刻算。
- **不打断当前行为**：不进决策、不占前摇后摇，弹完继续原来那一段。
- 弹反成功才亮 `ReboundFlash`（半透明红），冷却挡掉的那次没有反馈。

## 六、白 · 弹幕

| 阶段 | 行为 | 时长 |
| --- | --- | --- |
| 前摇 | 原地不动，只把身体转向玩家；结束那一帧锁方向 | `barrageWindupTime` |
| 攻击 | 第一波当帧打出，之后每 `waveInterval` 一波，共 `waveCount` 波 | 波次间隔 |
| 后摇 | 朝随机方向匀速浮动，浮动期间不追不打 | 随机浮动距离 / `floatSpeed` |

- 每波 `bulletsPerWave` 颗，以锁定方向为中心左右对称散开，相邻两颗夹角 `spreadAngle`。
- 冷却 `barrageCooldown` 从起手那一帧算。

## 七、白 · 召唤

| 阶段 | 行为 | 时长 |
| --- | --- | --- |
| 前摇 | 身体抖动 + 颜色在黑白之间闪烁预警 | `summonWindupTime` |
| 攻击 | 当帧召出 `summonCount` 只小怪（名额不足就少召） | 瞬时 |
| 后摇 | 随机方向匀速浮动 | 随机浮动距离 / `floatSpeed` |

- 小怪从 `minionFlyPrefab`（飞行）与 `minionCrawlerPrefab`（爬行）里随机取一种，形态（黑 / 白）也随机，在 `summonRadius` 圆面内随机落点。
- 落点还要落在**世界召唤区间**里（`summonAreaOffset` / `summonAreaSize`，Scene 里蓝框）：区间在装配那一刻按出生点折算成世界矩形，
  之后不跟 Boss 漂移，所以 Boss 逼近到远处也不会把小怪撒出房间；某一轴尺寸填 0 表示那一轴不限制。
- 落点用 `minionBlockMask` 做净空检测，撞墙就重摇（最多 12 次，摇不到就少召一只）。
- **上限**：场上这只 Boss 召出且还活着的小怪数 ≥ `summonLimit` 时，召唤不进技能池。
- 小怪是独立注册进 `EnemyMgr` 的普通敌人；Boss 回收 / 全体刷新时连同它们一起清掉。

## 八、表现层

- View 旋转：俯冲与弹幕的前摇实时转向玩家（±90° 钳制），锁定后停在该角，出技能转回初始角。
- 召唤预警：View 局部位置做正弦抖动，同时按 `0.09s` 间隔在黑白之间翻色，子物体一律由 `EnemyTint` 上色。
- 蓄力粒子只给白形态弹幕前摇（`ChargingShot`）。
- 受击闪白、接触伤害、攻击盒都走 `EnemyLogicBase` + `HitBoxBinder`，与其它敌人一致。

## 九、预制体要求

| 子物体 / 组件 | 用途 |
| --- | --- |
| `View` | 所有 `SpriteRenderer` 的容器，换色与旋转都以它为根 |
| `BodyCollider` | 身体碰撞体，`EnemyColliderSetup` 会重写层与触发器 |
| `AttackCollider` | 攻击盒，受击方按 `contactDamage` 结算 |
| `DetectCollider` | 视线触发器，**同时就是战斗区域** |
| `ReboundCollider` | 弹反范围触发器（黑形态），缺了只警告、不弹反 |
| `SpliterMotor` | 执行器，挂在根节点上并拖进 `moveMotor` |

控制器可调项：`config`、`moveMotor`、`blackForm`、`bulletPrefab`、`bulletMuzzle`、`chargeInColor`、`viewRoot`、`viewTurnSpeed`、
`reboundFlashTime`、`minionFlyPrefab`、`minionCrawlerPrefab`、`minionBlockMask`、`minionClearance`。

**所有要画出来的半径都在控制器上**（不进 `MmflyConfig`）：`idealDistance`、`diveRange`、`barrageRange`、`summonRange`、`summonRadius`。
选中 Boss 时 Scene 里逐个画圈，逻辑判定与召唤落点读的是同一份值（装配时打包成 `MmflyRange` 传进 `MmflyLogic`）。

## 十、尚未实现

- 眩晕：需求里提到"眩晕结束进决策"，当前没有眩晕来源，状态组里也没有对应出口。
- 二阶段只多一次出场演出，没有额外技能，其余仍是决策间隔与逼近速度两个倍率。
- 召唤不区分小怪归属：上限只算这只 Boss 自己召出来的，场上其它小怪不算。
- 演出是粒子 + 关碰撞 + 震屏 + 锁玩家：镜头对焦还没接；BGM 见下面十二节的一阶段 / 二阶段两条。

## 十一、Boss 房（出场与收场）

- `Presentation/Combat/BossRoom` 挂在房根上：`DoorLeft` / `DoorRight` 在场景里按**关死**的长方形摆（这道矩形就是关门后的样子），
  `Trigger` 子是进门触发器，碰撞体的 `IncludeLayers` 只勾 Player，所以进来的一定是玩家。
- 房间在 `Start` 里向 `CombatRoot.RegisterBossRoom` 登记，**领回一个进门回调**；触发器上的 `BossRoomTrigger` 只负责转发消息。
  触发器在子物体上，消息只送到碰撞体所在的 GameObject，别把 `OnTriggerEnter2D` 写在房根上等。
- **门的伸缩**：上边钉死（门顶就是门楣），关门 = 从顶边往下长回场景里的高度，开门 = 缩回顶边。
  实现是改 `localScale.y` 并同时上移半个高度把顶边按住，`BoxCollider2D` 跟着缩，所以**不开关碰撞体**，
  也就不存在"门看着关了却不挡人"的中间态。高度取 `sprite.bounds.size.y × |localScale.y|`，门图请用 1 单位高的矩形、pivot 居中。
- `doorSpeed` 是落 / 升速度（单位/秒），进度按整扇门高折算；**没有** `doorDrop` 了。`Awake` 里先把门收成「开着」，
  所以检查点复活、重打都不会看到门卡在半路。
- 两扇门跟着世界黑白换色：`BossRoom` 实现 `IReverse`，在 `Start` 里 `LevelRoot.RegisterReverse(this)`（`OnDestroy` 注销），
  `Apply` 用 `ColorInvert.Of(原色, 是否黑世界)` 写两扇门 `SpriteRenderer.color`——底色在 `DoorSlot` 构造时记下来，
  所以门在场景里带什么颜色都能正确取反。

```text
玩家进 Trigger → 房间上报战斗根（同一间房只报一次，退出触发器时重新上膛）
  → 战斗根收下房间上报的 Boss，查 BossBook：已击败就 `boss.Active(false)` + 整间房 `Deactivate()`，不开战也不关门
  → 未击败 → 关门 + `boss.Active(true)`（显形但关着碰撞与执行器，桩一个）
  → 玩家走进 FightTrigger → `boss.PlayIntro()` + 按 `IntroTime` 锁玩家输入 → 演出粒子 + 计时（**一场战斗只报这一次**）
  → 演出结束 → Boss 恢复碰撞与执行器、AI 开跑
  → boss.IsDead → 等 `DeathTime` → 战斗根 `boss.Active(false)` + 房间 Clear()（开门并永久熄火）+ 记账
```

- **两个触发器分工**：`Trigger` 只负责"玩家进房 → 关门锁人 + Boss 显形"；`FightTrigger` 才是"走到战斗区 → 开演"。
  玩家没走到战斗区就死了 / 退出房间时，Boss 一直保持那具关了碰撞的桩，不会自己开打。
- **`FightTrigger` 一场只报一次**：`_fightSent` 这个闩只在开门时拆（`OpenDoors`，即玩家死在房里重打那条路），
  退出进门触发器**不拆**——否则打到一半走回门口再进来，会再报一次、把 `meetBoss` 又置真，玩家当场被重置状态组并锁输入。
  重打时门已经开了、闩已拆，走到战斗区照常报一次（演出与锁人都是新一场的事）；
  万一复活点就在战斗区里、等不到 `OnTriggerEnter2D`，`BossRoomTrigger.OnTriggerStay2D` 会补报。
- **受理才算数**：`BossRoomSignalHandler` 返回 `bool`，战斗根真正接了（关门 / 开演）房间才上闩。
  原地复活时玩家一直站在触发器里，`Stay` 会不停上报，但那时没有战斗在跑、战斗根回 `false`，闩不会被白白用掉；
  走出房间再进来，门照常关、`FightTrigger` 照常开演。没拖 Boss 的房间同理（只警告一次，不会每帧刷屏）。
- 门口到战斗区这一段的 boss 是**打不到也看不见玩家**的（碰撞与 `MoveMotor` 全关），所以不必担心玩家在门口就被咬。

- 玩家死在房里：存档点 / 复活触发的全体刷新同时 `AbortBossFight`——Boss 复位收起、门打开（闩一起拆）、**不清**「已打完」。
  玩家退到门外再进（触发器退出时重新上膛）就是满血重打。
- 已击败的 Boss：战斗根在绑定房间时（`AdoptRoom`）就把这只 Boss 收起来、整间房 `SetActive(false)`——
  门与触发器一起消失，重进这一关也看不到那扇永远打不开的门。
- 房间没拖 `boss`（或拖的那只不实现 `IManagedBoss`）只警告不开战：门不关，玩家不会被关进空房。
- 编辑器调试：按 `T` 把**正在打的那只** Boss 血量打空（`Presentation/Debugging/BossKillHotkey`，
  走 `CombatRoot.FightBoss` → `IManagedBoss.DebugKill`），用来直接验开门与收场；没开战或已收场时按键空转。

## 十二、出场 / 死亡演出

| 项 | 来源 | 说明 |
| --- | --- | --- |
| 出场时长 | `MmflyConfig.introTime`（`IManagedBoss.IntroTime`） | 这段时间 Boss 不推进 AI、不接伤害、不动 |
| 出场震屏 | `MmflyConfig.introShakeIntensity` / `introShakeTime` | 开演当帧发 `RequestCameraShake`（`CameraShakeMode.Omni`），时长与演出时长各自独立 |
| 死亡时长 | `MmflyConfig.deathTime`（`IManagedBoss.DeathTime`） | 演完才消失；战斗根也等这么久再开门 |
| 死亡震屏 | `MmflyConfig.deathShakeIntensity` / `deathShakeTime` | 与出场震屏同一套 `ShakeCamera`（Omni），在 `Die()` 起演时发；`deathTime = 0` 就没有死亡演出，也就不震 |
| 二阶段演出 | `MmflyConfig.phase2IntroTime` | 跌破血量阈值时再演一次：Boss 与小怪都停、玩家锁输入；0 = 不演 |
| 二阶段震屏 | `MmflyConfig.phase2ShakeIntensity` / `phase2ShakeTime` | 与出场 / 死亡各一组，互不影响；0 表示不震 |
| 演出粒子 | 控制器 `performanceEffectPrefab`，留空退回 `Resources/Effects/BossRoar` | 在 `Top` 与 `Bottom` 的中点播放，寿命 = 演出时长 |
| 一阶段 BGM | `MmflyConfig.phase1Bgm`（默认 `BgmBoss1`） | `PlayIntro()` 里切，`None` = 不动当前 BGM |
| 二阶段 BGM | `MmflyConfig.phase2Bgm`（默认 `BgmBoss1Phase2`） | 跌破阈值时切；二阶段有演出就先停 BGM、演完再切，`None` = 不切也不停 |

- **开关拆成两步**：`Active(bool on)` 只管显形 / 收起（显形时碰撞与执行器是关着的），`PlayIntro()` 才开始演出。
  装配（`Assemble` 末尾）就把碰撞与 `MoveMotor` 关掉，所以场景里处于激活态的 Boss 在开战前也是一具不会动、打不动的桩。
  一次战斗只开演一次：`_awaitingIntro` 放下后同场再调只会空转，重打的第二场由 `Active(true)` 重新立起。
  战斗根在玩家进房时 `Active(true)`、走进 `FightTrigger` 时才 `PlayIntro()`，所以"显形到开演"这段本来就打不动、也不追人。
- **二阶段再演一次**：`MmflyLogic.Phase2` 由血量比例算出来，控制器在 `TickBody` 里用 `_phase2Played` 闩住"刚跌破阈值那一帧"，
  调 `BeginPhase2Intro()`：震屏走 `phase2ShakeIntensity` / `phase2ShakeTime`、`BossRoar` 粒子、`phase2IntroTime` 计时，同时 `LockMeetBoss` 锁玩家。
  **演出期间小怪一起冻住**（`MmflyMinionField.SetFrozen` → 壳的 `ManagedEnemyController.SetFrozen`：整帧不驱动 + 抹掉速度），
  玩家那边只是不接输入、物理帧照常跑。`ResetBody` 会清掉这个闩。
  血量那一击如果直接打死（`IsAlive` 为假）不放这段，交给死亡演出。
- 演出期间 `SetBodyEnabled(false)`：Boss 身上所有 `Collider2D` 关掉 + `MoveMotor.SetMotorEnabled(false)`。
  碰撞关掉才是"打不到、也看不见玩家"的唯一实现点，别只停 AI。
- 演出计时在 `MmflyController.ManagedTick` 里走：`_performLeft > 0` 时**只**推进计时，`_logic` 整个不 tick；
  计时结束按 `_dead` 决定收场（死亡）还是恢复（出场）。
- 死亡演出期间 `IsDead` 已经是 true，但 Boss 还没消失——战斗根靠 `DeathTime` 等它演完再开门，
  所以**不要**在 `IsDead` 那一帧就 `Active(false)`，会当场把演出掐掉。
- 粒子不挂在 Boss 下面：根节点 `localScale.x` 翻号会把粒子镜像。`Hide()` / 重打复位时会主动销毁它。
- 玩家侧：出场由战斗根在 `BeginBossIntro`（玩家走进 `FightTrigger`）里 `LockMeetBoss(boss.IntroTime)`；二阶段由 Boss 自己在 `BeginPhase2Intro` 里按 `phase2IntroTime` 锁一次。都到点再关（`ReleaseMeetBoss`）。
  锁的只是输入：`PlayerLogic.MeetBoss` 为真时第一次进入会 `CancelCharge` + `Conditions.ClearHurt` + 攻击 / 姿态 / 移动三组各自回默认态，
  之后每帧喂一份空 `InputSnapshot` 继续跑状态机（重力、落地判定照常），所以表现是"站着不动、按什么都不理"。

