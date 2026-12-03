# 敌人 Flylz（Boss）

> 依据代码：`Logic/Actor/Flylz/`、`Presentation/Actor/Flylz/`、`Data/FlylzConfig`。
> 与 Boss mmfly 共用同一套 Boss 房流程（`BossRoom` / `CombatRoot` / `IManagedBoss`），差别在技能与移动是 360° 的。

## 一、定位

- 飞行 Boss：`SpliterMotor`，无重力、只探墙，技能锁定方向不限 x 轴。
- 不设巡逻范围：玩家进入战斗区（视线触发器第一次 `Visible`）后 `Engaged` 置真，之后**不再退出**。
- 黑白两套形态：`blackForm` 定初始形态，世界每换一次极性翻一次（`EnemyLogicBase` 订阅 `WorldPolarityChanged`）。

## 二、决策循环

```text
Idle（未开战，原地悬浮）
  → 开战：Idle 切 Decide
Decide：等 decideInterval → 技能 > 逼近 > 观察 三选一
Observe：1～1.5 秒，极缓慢漂移（不朝玩家靠近）
  → 距离 > 理想距离：Approach
  → 否则回 Decide
Approach：朝玩家缓慢靠（带轻微横向摆动），到理想距离 → Decide
  → 途中技能冷却好了且进距离：直接起手（视为提前决策）
技能：前摇 → 攻击 → 后摇，后摇结束回 Decide
```

- 技能之间不会被抢占；同时满足多个技能时等概率随机一个（蓄水池抽样）。
- 所有技能冷却从**起手那一帧**算（`MarkUsed` 在 `Enter` 里），不是从结束算。
- 二阶段：`CurHealth ≤ maxHealth × phase2HealthRatio` 时决策间隔 ×`phase2DecideScale`、逼近速度 ×`phase2ApproachScale`。

## 三、技能

| 形态 | 技能 | 结构 | 说明 |
| --- | --- | --- | --- |
| 黑 | 弹反 | 被动，不入池 | 玩家子弹进 `ReboundCollider` 触发，原路弹回；不打断当前行为，有冷却 |
| 黑 | 位移范围攻击 | 前摇 → 位移 → 后摇 | 前摇末按玩家位置 360° 锁定，位移 `dashTime` 秒；攻击盒只在攻击段打开 |
| 黑 | 连续切割 | `slashCount` ×（前摇 → 冲 → 后摇） | 每次前摇末重锁方向并记连线距离，冲 2 倍距离或撞墙即结束；次数之间不留空档 |
| 白 | 扇形持续弹幕 | 前摇 → 持续开火 → 后摇 | 攻击段原地不动；每 `fanLockInterval` 把中线对回玩家 |
| 白 | 闪现射击 | `blinkRepeats` ×（闪现 → 前摇 → 射击 → 后摇） | 闪现是 `SpawnAt` 直接改位置，落点夹进控制器画的矩形，不做墙体校验 |
| 白 | 召唤 | 前摇（抖 + 闪） → 召唤 → 后摇 | 小怪种类在螳螂 / 战士里随机，规则与上限复用 `MmflyMinionField` |

- 弹反补射：在**弹反触发点**周围 `reboundSpawnRadius` 内随机落点各发一颗，方向锁玩家当前位置。
- 三处开火各用各的子弹预制体（`fanBulletPrefab` / `blinkBulletPrefab` / `reboundBulletPrefab`）：
  控制器给每个技能各建一个发射器，所以外观与池互不影响；某个留空就只有那个技能不开火，其余照常。
  速度 / 伤害 / 击退也各有一份（`FlylzConfig` 的 `fanBullet` / `blinkBullet` / `reboundBullet`），某项 `speed` 填 0 等于那个技能不开火。
- 召唤出的小怪永久存在直到死亡；场上数量到 `summonLimit` 时该技能不进池。
- 召唤落点除了在 `summonRadius` 圆面内，还必须落在**世界召唤区间**里（`summonAreaOffset` / `summonAreaSize`，Scene 里蓝框）：
  区间在装配那一刻按出生点折算成世界矩形，之后不跟 Boss 漂移；某一轴尺寸填 0 表示那一轴不限制。
- 闪现落点夹进控制器画的长方形（`blinkAreaOffset` / `blinkAreaSize`，Scene 里绿框）：**装配那一刻**折算成世界矩形，
  之后不跟 Boss 漂移，所以 `blinkRepeats` 连闪几次也出不去；尺寸填 0 表示不限制。落在墙里不管。
- 位移范围攻击的两次「范围伤害」共用同一个攻击盒（`BlackAttackCollider` 的形状），受 `contactInterval` 限制，
  所以贴身时间够长才会被判定两次，别把它当成精确的两段判定。

## 四、表现与演出

- 两根攻击盒分工：`AttackCollider` 是**接触伤害**，跟着身体整体开关（平时一直有效，演出时才一起关）；
  `BlackAttackCollider` 只给位移范围攻击（多边形 `PolygonCollider2D` + `AttackBox`，形状就是判定范围，不按半径撑开），
  平时关着，只在 `FlylzLogic.AttackWindow` 为真的攻击段打开。默认朝右摆，攻击段打开时按锁定角**绕本体原点**转
  （`localPosition` 一起被转，所以盒子挂在偏离原点的位置也不会转偏；根节点翻号时同样走 `180 − 角`）。
  **不要**在预制体里把 `BlackAttackCollider` 设成常开——常开等于常驻伤害。
- 攻击范围可视化：从判定盒的真实碰撞形状生成半透明网格（子物体 `RangeFlash`），攻击段亮起红色、按 `rangeFlashTime` 淡出；
  颜色与时长是控制器上的 `rangeFlashColor` / `rangeFlashTime`（0 = 攻击段内常亮）。
- View：`View` 子物体按锁定角转 z，不夹取（360°）；根节点 `scale.x` 翻号时本地角按 `180 − 角` 反算。
- 召唤前摇：View 抖动 + 颜色按固定频率闪，逻辑层只给 `SummonWarning`。
- 三段演出（出场 / 二阶段 / 死亡）与 Mmfly 同构：关碰撞 + 停 `MoveMotor` + BossRoar 粒子 + 各自一组震屏；
  出场与二阶段会锁玩家输入（`CombatRoot.LockMeetBoss`），演出期间小怪一起冻住。
- 死亡爆炸与 Mmfly 同一套：`Die()` 里起闪白（`UIMgr.Flash`，参数是 `FlylzConfig` 的「死亡爆炸」段），
  并按 `flashDelay` 延迟播 `AudioId.BossExplode`；延迟 ≤ 0 或 `deathTime = 0` 时爆炸音当场放。
- 装配结束就把碰撞与执行器关掉，所以场景里处于激活态也只是一具桩，等 `Active(true)` → `PlayIntro()`。
- BGM 跟 Mmfly 一样配在 SO 上：`FlylzConfig.phase1Bgm` 在 `PlayIntro()` 里切，`phase2Bgm` 在跌破阈值那一帧切；
  填 `None` 表示不动当前 BGM（二阶段也就不会先停掉再等演完）。

## 五、装配清单（编辑器）

1. `Assets/Resources/Data/Enemy/FlylzConfig.asset`：`Create ▸ Refraction/Settings/Flylz`。
2. 预制体：从 `Mmfly.prefab` 复制一份改名 `Flylz`，把 `MmflyController` 换成 `FlylzController`，再补：
   - `config` → 上面那份资产；`bossType` → `Flylz`
   - `moveMotor` → 飞行执行器（无重力）
   - `fanBulletPrefab` / `blinkBulletPrefab` / `reboundBulletPrefab`、`bulletMuzzle`、`minionMantisPrefab` / `minionWarriorPrefab`、`minionBlockMask`
   - 七个范围（idealDistance / dashRange / slashRange / fanRange / blinkRange / summonRange / summonRadius）
   - `viewRoot`（留空按名字找 `View`）、`Top` / `Bottom`（演出粒子中点）
3. 子物体：`AttackCollider`（接触伤害的攻击盒，`AttackBox` 组件 + 触发器，形状按身体定，平时一直有效）、
   `ReboundCollider`（`Is Trigger`，加 `FlylzRebound` 由代码自动挂）、
   `BlackAttackCollider`（多边形 `Collider2D` + `AttackBox` 组件，位移范围攻击的判定形状，平时关着）。
4. Boss 房：把这只 Boss 拖到 `BossRoom.boss`；一种 Boss 一轮只打一次，`bossType` 别和别的 Boss 填重。

## 六、尚未实现

- 连续切割与位移范围攻击的伤害都走攻击盒，命中时机由物理帧决定，没有逐帧扫掠检测（高速位移可能穿过玩家）。
- 闪现落点不做墙体 / 地面校验（只夹闪现矩形），`blinkRadius` 填太大会闪进墙里。
- 没有单独的技能音效与镜头语言（只有演出震屏）。
