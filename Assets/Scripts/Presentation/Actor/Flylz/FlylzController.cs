using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic;
using Refraction.Logic.Actor;
using Refraction.Logic.Combat;
using Refraction.Logic.Events;
using Refraction.Presentation.Combat;
using Refraction.Presentation.Effects;
using Refraction.Presentation.UI;
using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>Boss flylz 的组合根：装配、喂玩家位置、按技能阶段转 View、弹反转发、召唤小怪</summary>
    /// <remarks>飞行怪无重力；不进 EnemyMgr，开关、复位与死亡回收都归战斗根经 IManagedBoss 直接管</remarks>
    public sealed class FlylzController : MonoBehaviour, IManagedBoss, IRenderTicked
    {
        [Tooltip("Boss 参数资产，运行时只读不改。")]
        [SerializeField]
        private FlylzConfig config;

        [Tooltip("这只 Boss 的种类：Boss 战按它记账，一种只打一次。两只不同 Boss 填成同一类就会共用一张门票。")]
        [SerializeField]
        private BossType bossType = BossType.Flylz;

        [Tooltip("驱动刚体的执行器：飞行怪那套，无重力、只探墙。")]
        [SerializeField]
        private SpliterMotor moveMotor;

        [Tooltip("这只 Boss 的固有形态：勾上 = 黑形态，位移范围攻击 / 连续切割 / 弹反都跟它走，与当前世界极性无关。")]
        [SerializeField]
        private bool blackForm;

        [Tooltip("扇形持续弹幕用的子弹预制体：留空则该技能只演不开火。")]
        [SerializeField]
        private GameObject fanBulletPrefab;

        [Tooltip("闪现射击用的子弹预制体：留空则该技能只闪现不开枪。")]
        [SerializeField]
        private GameObject blinkBulletPrefab;

        [Tooltip("弹反补射用的子弹预制体：留空则只把玩家子弹弹回去、不补射。")]
        [SerializeField]
        private GameObject reboundBulletPrefab;

        [Tooltip("出膛点相对身体的偏移（单位）：按开火方向取模长，方向由子弹自己决定。")]
        [SerializeField]
        private Vector2 bulletMuzzle = Vector2.zero;

        [Header("位移范围攻击")]
        [Tooltip("攻击范围的闪色（半透明网格）：只在攻击段亮，随黑白形态不变。")]
        [SerializeField]
        private Color rangeFlashColor = new(1f, 0.15f, 0.15f, 0.45f);

        [Tooltip("闪一下的淡出时长（秒）：0 = 攻击段内一直亮着。")]
        [Min(0f)]
        [SerializeField]
        private float rangeFlashTime = 0.25f;

        [Tooltip("死亡演出粒子（BossDie）的颜色：直接覆盖粒子自带颜色，随黑白形态取反。")]
        [SerializeField]
        private Color bossDieColor = Color.white;

        [Header("范围")]
        [Tooltip("理想距离上限（单位，两个中心之间）：超过就逼近，进到以内就停；观察结束也用它判要不要逼近。")]
        [Min(0f)]
        [SerializeField]
        private float idealDistance = 6f;

        [Tooltip("位移范围攻击的触发距离（单位）：玩家进这个圈且冷却好了才进技能池。")]
        [Min(0f)]
        [SerializeField]
        private float dashRange = 5f;

        [Tooltip("连续切割的触发距离（单位）。")]
        [Min(0f)]
        [SerializeField]
        private float slashRange = 6f;

        [Tooltip("扇形持续弹幕的触发距离（单位）。")]
        [Min(0f)]
        [SerializeField]
        private float fanRange = 8f;

        [Tooltip("闪现射击的触发距离（单位）。")]
        [Min(0f)]
        [SerializeField]
        private float blinkRange = 9f;

        [Tooltip("召唤的触发距离（单位）。")]
        [Min(0f)]
        [SerializeField]
        private float summonRange = 8f;

        [Tooltip("召唤半径（单位）：小怪在以自身为圆心的这个圈里随机落点，落点撞墙就重摇。")]
        [Min(0f)]
        [SerializeField]
        private float summonRadius = 4f;

        [Tooltip("转 z 轴的视觉根：留空按名字找 View。\n技能前摇实时转向玩家，锁定后停在该角，出技能转回初始角。")]
        [SerializeField]
        private Transform viewRoot;

        [Tooltip("转 z 轴的角速度（度/秒）：0 表示瞬间对齐。")]
        [Min(0f)]
        [SerializeField]
        private float viewTurnSpeed = 540f;

        [Tooltip("弹反成功时 ReboundCollider 红光亮起的时长（秒）：0 表示不闪。")]
        [Min(0f)]
        [SerializeField]
        private float reboundFlashTime = 0.18f;

        [Header("召唤")]
        [Tooltip("召唤用的螳螂小怪预制体。与战士都留空 = 召唤技能永远不进技能池。")]
        [SerializeField]
        private GameObject minionMantisPrefab;

        [Tooltip("召唤用的战士小怪预制体。")]
        [SerializeField]
        private GameObject minionWarriorPrefab;

        [Tooltip("小怪落点要避开的层：召唤半径内被这些层占住的位置会重摇。")]
        [SerializeField]
        private LayerMask minionBlockMask;

        [Tooltip("小怪落点的净空半径（单位）：按小怪身体半径留，太小会卡进墙里。")]
        [Min(0f)]
        [SerializeField]
        private float minionClearance = 0.5f;

        [Header("召唤范围")]
        [Tooltip("召唤落点的世界区间中心相对出生位置的偏移（单位）：装配时折算成世界坐标，之后不跟 Boss 走。")]
        [SerializeField]
        private Vector2 summonAreaOffset = Vector2.zero;

        [Tooltip("召唤落点的世界区间尺寸（单位，宽×高）：0 或负数表示那一轴不限制。")]
        [SerializeField]
        private Vector2 summonAreaSize = new(14f, 9f);

        [Header("闪现范围")]
        [Tooltip("闪现可用区间的中心相对出生位置的偏移（单位）：装配时折算成世界坐标，之后不跟 Boss 走。")]
        [SerializeField]
        private Vector2 blinkAreaOffset = Vector2.zero;

        [Tooltip("闪现可用区间的尺寸（单位，宽×高）：0 或负数表示不限制；落点仍会按身体半径内缩。")]
        [SerializeField]
        private Vector2 blinkAreaSize = new(14f, 9f);

        private const string ReboundChildName = "ReboundCollider";
        private const string BlackAttackChildName = "BlackAttackCollider";
        private const string ViewChildName = "View";
        private const string TopChildName = "Top";
        private const string BottomChildName = "Bottom";
        private const float DirEps = 1e-6f;
        private const float SummonShakeAmp = 0.08f;
        private const float SummonShakeRate = 48f;
        private const float SummonFlashInterval = 0.09f;

        private readonly EnemySight _sight = new(false);

        private EnemySpawnState _spawn;
        private bool _built;
        private bool _dead;

        private Transform _top;
        private Transform _bottom;
        private Collider2D[] _colliders;
        private Collider2D _attackBox;
        private AttackRangeView _attackRange;
        private Quaternion _attackBoxHome = Quaternion.identity;
        private Vector3 _attackBoxHomePos;
        private bool _bodyOn;
        private float _performLeft;
        private bool _awaitingIntro;
        private bool _phase2Played;
        private float _explodeAt = -1f;
        private AudioId _bgmAfterPerform;

        private GameRoot Root { get; set; }

        private FlylzLogic _logic;
        private WorldArea _blinkArea;
        private Rect _blinkRect;
        private MmflyMinionField _minions;
        private WorldArea _summonArea;
        private Rect _summonRect;
        private BulletLauncher _fanBullets;
        private BulletLauncher _blinkBullets;
        private BulletLauncher _reboundBullets;
        private bool _bulletsBound;

        private EnemyTint _tint;
        private HurtFlash _hurtFlash;
        private ReboundFlash _reboundFlash;
        private bool _tintBlack;

        private Vector3 _viewBasePos;
        private float _viewAngle;
        private float _baseViewAngle;
        private float _lockedViewAngle;
        private bool _aimLocked;

        private bool _warning;
        private bool _flashOn;
        private float _flashTimer;

        private void Awake()
        {
            _tint = new EnemyTint(transform);
            EnemyColliderSetup.Apply(transform);
            DetectZoneBinder.Bind(transform, EnemyColliderSetup.DetectChildName, nameof(FlylzController), _sight);

            CacheReboundZone();
        }

        public BossType Type => bossType;

        public bool IsDead => _dead;

        public float IntroTime => config != null ? config.introTime : 0f;

        public float DeathTime => config != null ? config.deathTime : 0f;

        private void Start()
        {
            if (_built) return;

            Build();
        }

        private void Build()
        {
            Root = GameRoot.Instance;

            Assemble();
        }

        private void OnDestroy()
        {
            _logic?.Dispose();
            _minions?.Clear();
            _reboundFlash?.Dispose();
            _attackRange?.Dispose();
        }

        /// <summary>战斗根的唯一开关：开 = 复位到出生状态再显形，关 = 收起；重打也走这里</summary>
        public void Active(bool on)
        {
            if (!on)
            {
                Hide();
                return;
            }

            bool wasBuilt = _built;

            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!_built) Build();

            _dead = false;

            if (wasBuilt) ResetBody();

            _awaitingIntro = true;

            SetBodyEnabled(false);
        }

        /// <summary>玩家走进战斗区才算开演：这之前显形也只是一具关着碰撞与执行器的桩</summary>
        public void PlayIntro()
        {
            if (!_built || _dead || !_awaitingIntro) return;

            _awaitingIntro = false;

            BeginIntro();
        }

        private void PlayBgm(AudioId id)
        {
            if (id == AudioId.None) return;

            Root?.Audio?.EnqueueBgm(id, false);
        }

        /// <summary>演出全程静音，演完再播这首；None 表示不夺 BGM</summary>
        private void ScheduleBgmAfterPerform(AudioId id)
        {
            if (id == AudioId.None) return;

            Root?.Audio?.StopBgm();

            _bgmAfterPerform = id;
        }

        /// <summary>出场演出：震屏 + 粒子；0 时长直接放开</summary>
        private void BeginIntro()
        {
            Root?.Audio?.EnqueueSfx(AudioId.BossRoar);

            if (config.introTime <= 0f)
            {
                PlayBgm(config.phase1Bgm);

                SetBodyEnabled(true);
                return;
            }

            ShakeCamera(config.introShakeIntensity, config.introShakeTime);

            ScheduleBgmAfterPerform(config.phase1Bgm);

            BeginPerform(config.introTime);
        }

        /// <summary>二阶段演出：Boss 与小怪一起停、玩家锁输入；时长独立于出场，0 表示不演直接接着打</summary>
        private void BeginPhase2Intro()
        {
            Root?.Audio?.EnqueueSfx(AudioId.BossRoar);

            if (config.phase2IntroTime <= 0f)
            {
                PlayBgm(config.phase2Bgm);
                return;
            }

            ShakeCamera(config.phase2ShakeIntensity, config.phase2ShakeTime);
            Root?.Combat?.LockMeetBoss(config.phase2IntroTime);

            ScheduleBgmAfterPerform(config.phase2Bgm);

            BeginPerform(config.phase2IntroTime);
        }

        /// <summary>全向震屏：Omni 只吃 impulse 的模长，方向给谁都一样</summary>
        private void ShakeCamera(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;

            EventBus<RequestCameraShake>.Publish(new(
                Vector2.up * intensity,
                duration,
                CameraShakeMode.Omni));
        }

        /// <summary>物理帧推进：演出期间只走计时，死亡判定与回收也在这里</summary>
        public void ManagedTick(float deltaTime)
        {
            if (!_built || !gameObject.activeSelf) return;

            if (_explodeAt >= 0f && Time.unscaledTime >= _explodeAt)
            {
                _explodeAt = -1f;

                Root?.Audio?.EnqueueSfx(AudioId.BossExplode);
            }

            if (_performLeft > 0f)
            {
                TickPerform(deltaTime);
                return;
            }

            if (_dead || _awaitingIntro) return;

            TickBody(deltaTime);

            if (_logic != null && _logic.IsAlive) return;

            Die();
        }

        /// <summary>渲染帧转 z 轴并做召唤预警：放物理帧里会被 50Hz 卡成跳格</summary>
        public void RenderTick(float deltaTime)
        {
            if (!_built || _dead) return;

            TickSummonWarning(deltaTime);

            if (viewRoot == null) return;

            float target = ResolveViewAngle();

            if (viewTurnSpeed <= 0f) _viewAngle = target;
            else
            {
                float step = viewTurnSpeed * deltaTime;
                _viewAngle += Mathf.Clamp(Mathf.DeltaAngle(_viewAngle, target), -step, step);
            }

            viewRoot.localRotation = Quaternion.Euler(0f, 0f, _viewAngle);
        }

        /// <summary>弹反入口：只认玩家阵营的飞行子弹；触发后不打断当前行为</summary>
        public void OnReboundEnter(Collider2D other)
        {
            if (!_built || _dead || other == null) return;

            Bullet bullet = other.GetComponentInParent<Bullet>();
            if (bullet == null || bullet.Faction != BulletFaction.Player) return;

            float now = Time.fixedTime;
            if (!_logic.CanRebound(now)) return;

            Damage damage = bullet.ProduceDamage();
            BulletRebind rebind = new(BulletFaction.Enemy, damage.Amount, damage.KnockbackSpeed);

            if (!bullet.TryReflect(in rebind, transform, null)) return;

            _logic.MarkRebounded(now);
            _logic.ReboundBurst(other.transform.position);

            Root.Audio?.EnqueueSfx(AudioId.WeaponClashEnemy);

            _reboundFlash?.Play();
        }

        private void Assemble()
        {
            Require.Assigned(moveMotor, nameof(FlylzController), nameof(moveMotor));
            Require.Assigned(config, nameof(FlylzController), nameof(config));

            moveMotor.BindConfig(config);

            _hurtFlash = new(Root.Effects, transform, config.flashTime);

            _blinkArea = BuildBlinkArea();

            _logic = new FlylzLogic(
                moveMotor,
                config,
                _hurtFlash,
                blackForm,
                true,
                RangeOf(),
                bulletMuzzle,
                _blinkArea);

            _summonArea ??= BuildSummonArea();

            _minions = new MmflyMinionField(
                transform,
                minionMantisPrefab,
                minionWarriorPrefab,
                minionBlockMask,
                minionClearance,
                summonRadius,
                _summonArea);

            _logic.BindMinions(_minions);

            HitBoxBinder.Bind(transform, _logic, _logic);

            _tintBlack = _logic.Black;
            _tint.Apply(_tintBlack);

            CacheView();
            CacheAttackBox();

            _top = transform.Find(TopChildName);
            _bottom = transform.Find(BottomChildName);
            _colliders = BodyColliders();

            _spawn = new EnemySpawnState(
                EnemyKind.Flylz,
                transform.position,
                moveMotor.FaceSign,
                blackForm,
                config.maxHealth);

            SetBodyEnabled(false);

            _built = true;
        }

        private void TickBody(float deltaTime)
        {
            EnsureLauncher();

            WorldInfo worldInfo = moveMotor.SampleWorld();
            LogicContext context = new(default, worldInfo, new(Time.fixedTime, Time.fixedDeltaTime));

            _logic.FixedTick(context, _sight.Sense());

            if (_logic.IsAlive && _logic.Phase2 && !_phase2Played)
            {
                _phase2Played = true;

                BeginPhase2Intro();
            }

            TickAimLock();
            TickTint();
            SyncAttackBox();

            _reboundFlash?.Tick(deltaTime);
            _attackRange?.Tick(deltaTime);
        }

        /// <summary>死亡即回收：死亡音在自己这里放，EnemyMgr 已经收不到这只 Boss 了</summary>
        private void Die()
        {
            _dead = true;

            Root?.Audio?.EnqueueSfx(AudioId.EnemyDeath);

            PlayDeathFlash();
            ScheduleExplosion();

            Root?.Audio?.StopBgm();
            _minions?.Clear();

            if (config.deathTime > 0f)
            {
                ShakeCamera(config.deathShakeIntensity, config.deathShakeTime);
                Root?.Effects?.PlayBossDie(RoarCenter(), config.deathTime, ColorInvert.Of(bossDieColor, _tintBlack));

                BeginPerform(config.deathTime);
                return;
            }

            Hide();
        }

        /// <summary>死亡爆炸闪白：参数全在 FlylzConfig 里，延迟从演出起手那一帧算</summary>
        private void PlayDeathFlash()
        {
            Root?.UIMgr?.Flash?.Play(new ScreenFlashMask.FlashParams
            {
                delay = config.flashDelay,
                fadeIn = config.flashFadeIn,
                fadeInCurve = config.flashFadeInCurve,
                hold = config.flashHold,
                fadeOut = config.flashFadeOut,
                fadeOutCurve = config.flashFadeOutCurve,
                color = config.flashColor,
            });
        }

        private void ScheduleExplosion()
        {
            if (config.flashDelay <= 0f || config.deathTime <= 0f)
            {
                Root?.Audio?.EnqueueSfx(AudioId.BossExplode);

                return;
            }

            _explodeAt = Time.unscaledTime + config.flashDelay;
        }

        /// <summary>演出期间关碰撞与执行器：玩家打不到、Boss 也不动，计时走完再决定收场还是开打</summary>
        private void BeginPerform(float time)
        {
            _performLeft = time;

            SetBodyEnabled(false);
            _minions?.SetFrozen(true);
            Root?.Effects?.PlayBossRoar(RoarCenter(), time);
        }

        private void TickPerform(float deltaTime)
        {
            _performLeft -= deltaTime;

            if (_performLeft > 0f) return;

            _performLeft = 0f;

            if (_dead)
            {
                Hide();
                return;
            }

            _minions?.SetFrozen(false);
            SetBodyEnabled(true);

            if (_bgmAfterPerform == AudioId.None) return;

            AudioId id = _bgmAfterPerform;

            _bgmAfterPerform = AudioId.None;

            PlayBgm(id);
        }

        private void SetBodyEnabled(bool on)
        {
            _bodyOn = on;

            if (_colliders != null)
            {
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = on;
                }
            }

            moveMotor.SetMotorEnabled(on);

            SyncAttackBox();
        }

        /// <summary>攻击盒只在位移范围攻击的攻击段打开：默认朝右，按锁定角绕本体原点转（不是盒子自己的 pivot），平时关着免得白蹭伤害</summary>
        private void SyncAttackBox()
        {
            if (_attackBox == null) return;

            bool on = _bodyOn && _logic != null && _logic.AttackWindow;

            if (_attackBox.enabled == on) return;

            _attackBox.enabled = on;

            Transform box = _attackBox.transform;

            if (on)
            {
                Quaternion spin = Quaternion.Euler(0f, 0f, _lockedViewAngle);

                box.localRotation = _attackBoxHome * spin;
                box.localPosition = spin * _attackBoxHomePos;

                _attackRange?.Flash(rangeFlashTime);

                return;
            }

            box.localRotation = _attackBoxHome;
            box.localPosition = _attackBoxHomePos;

            _attackRange?.Hide();
        }

        /// <summary>演出粒子放在 Top 与 Bottom 的中点：吃特效模块的资源与实例，这里只给位置</summary>
        private Vector2 RoarCenter() =>
            _top == null || _bottom == null
                ? transform.position
                : ((Vector2)_top.position + (Vector2)_bottom.position) * 0.5f;

        /// <summary>收起并清场：小怪是独立登记进 EnemyMgr 的，不跟着清就会被全体刷新原地复活在房里</summary>
        private void Hide()
        {
            _performLeft = 0f;
            _awaitingIntro = false;
            _bgmAfterPerform = AudioId.None;
            _explodeAt = -1f;

            Root?.Effects?.StopBossRoar();
            Root?.Effects?.StopBossDie();
            SetBodyEnabled(true);

            _minions?.Clear();

            gameObject.SetActive(false);
        }

        private void ResetBody()
        {
            _performLeft = 0f;
            _awaitingIntro = false;
            _phase2Played = false;
            _bgmAfterPerform = AudioId.None;
            _explodeAt = -1f;

            Root?.Effects?.StopBossRoar();
            Root?.Effects?.StopBossDie();
            SetBodyEnabled(true);

            _logic?.Dispose();
            _minions?.Clear();

            _logic = new FlylzLogic(moveMotor, config, _hurtFlash, _spawn.InitialBlack, true, RangeOf(), bulletMuzzle, _blinkArea);
            _logic.SetHealth(_spawn.InitialHealth);

            _summonArea ??= BuildSummonArea();

            _minions = new MmflyMinionField(
                transform,
                minionMantisPrefab,
                minionWarriorPrefab,
                minionBlockMask,
                minionClearance,
                summonRadius,
                _summonArea);

            _logic.BindMinions(_minions);

            HitBoxBinder.Bind(transform, _logic, _logic);

            if (_bulletsBound)
            {
                ClearBullets();
                BindBullets();
            }

            _sight.Reset();

            moveMotor.FaceTowards(new Vector2(_spawn.FaceSign, 0f));
            moveMotor.SpawnAt(_spawn.Position, Vector2.zero);

            _tintBlack = _logic.Black;
            _tint.Apply(_tintBlack);

            ResetView();

            _warning = false;
            _flashOn = false;
            _flashTimer = 0f;
        }

        /// <summary>Scene 里画的那几个圈与逻辑判定共用同一份值，改一处两边一起变</summary>
        private FlylzRange RangeOf() => new(dashRange, slashRange, fanRange, blinkRange, summonRange, summonRadius, idealDistance);

        /// <summary>闪现区间：装配时把出生点 + 偏移 + 尺寸折算成世界矩形，之后不再跟 Boss 走</summary>
        private WorldArea BuildBlinkArea()
        {
            Vector2 center = (Vector2)transform.position + blinkAreaOffset;

            _blinkRect = new Rect(center - blinkAreaSize * 0.5f, blinkAreaSize);

            return new WorldArea(_blinkRect, moveMotor.BodyHeight * 0.5f);
        }

        /// <summary>召唤区间：装配时把出生点 + 偏移 + 尺寸折算成世界矩形，之后不再跟 Boss 走</summary>
        private WorldArea BuildSummonArea()
        {
            Vector2 center = (Vector2)transform.position + summonAreaOffset;

            _summonRect = new Rect(center - summonAreaSize * 0.5f, summonAreaSize);

            return new WorldArea(_summonRect, minionClearance);
        }

        private void ResetView()
        {
            _viewAngle = _baseViewAngle;
            _lockedViewAngle = _baseViewAngle;
            _aimLocked = false;

            if (viewRoot == null) return;

            viewRoot.localRotation = Quaternion.Euler(0f, 0f, _baseViewAngle);
            viewRoot.localPosition = _viewBasePos;
        }

        /// <summary>召唤预警：身体来回抖 + 颜色按固定频率在黑白之间闪，进了攻击段就停</summary>
        private void TickSummonWarning(float deltaTime)
        {
            bool warn = _logic.SummonWarning;

            if (!warn)
            {
                if (!_warning) return;

                _warning = false;

                if (viewRoot != null) viewRoot.localPosition = _viewBasePos;

                _tint.Apply(_tintBlack);

                return;
            }

            _warning = true;
            _flashTimer -= deltaTime;

            if (_flashTimer <= 0f)
            {
                _flashTimer = SummonFlashInterval;
                _flashOn = !_flashOn;

                _tint.Apply(_tintBlack ^ _flashOn);
            }

            if (viewRoot == null) return;

            float t = Time.time * SummonShakeRate;

            viewRoot.localPosition = _viewBasePos + new Vector3(
                Mathf.Sin(t) * SummonShakeAmp,
                Mathf.Cos(t * 0.83f) * SummonShakeAmp,
                0f);
        }

        private float ResolveViewAngle()
        {
            if (_logic.AimAtTarget) return AimAngle();
            if (_logic.AimLocked) return _lockedViewAngle;

            return _baseViewAngle;
        }

        /// <summary>锁定那一帧把角度定格：与逻辑层锁方向读的是同一份玩家位置，两边不会打架</summary>
        private void TickAimLock()
        {
            bool locked = _logic.AimLocked;

            if (locked && !_aimLocked) _lockedViewAngle = AimAngle();

            _aimLocked = locked;
        }

        /// <summary>飞行怪不限轴：锁定与朝向都按真实角度算，不做左右夹取</summary>
        private float AimAngle()
        {
            Vector2 dir = _logic.AimPoint - (Vector2)transform.position;

            if (dir.sqrMagnitude <= DirEps) return _baseViewAngle;

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            // View 被根节点的 scale.x 翻号镜像着：镜像时本地角要按 180−角 反算，否则朝左时会指着反侧
            return viewRoot != null && viewRoot.lossyScale.x < 0f ? 180f - angle : angle;
        }

        /// <summary>View 的初始角与初始位置当场记下：锁定与回位都以它为基准</summary>
        private void CacheView()
        {
            if (viewRoot == null) viewRoot = transform.Find(ViewChildName);
            if (viewRoot == null) return;

            _baseViewAngle = Mathf.DeltaAngle(0f, viewRoot.localEulerAngles.z);
            _viewBasePos = viewRoot.localPosition;
            _viewAngle = _baseViewAngle;
            _lockedViewAngle = _baseViewAngle;
        }

        /// <summary>位移范围攻击的判定盒：只认 BlackAttackCollider，平时关着，AttackWindow 为真时才开</summary>
        /// <remarks>接触伤害那根 AttackCollider 不归这里管，它跟着身体整体开关，技能段之外也一直有效</remarks>
        private void CacheAttackBox()
        {
            Transform black = transform.Find(BlackAttackChildName);

            _attackBox = black != null ? black.GetComponent<Collider2D>() : null;

            _attackRange = new AttackRangeView(_attackBox, rangeFlashColor);

            if (_attackBox == null)
            {
                Debug.LogWarning($"[FlylzController] 找不到 {BlackAttackChildName}：位移范围攻击不会造成伤害。");
                return;
            }

            // 预制体里没排层，不排就会把自己召的小怪一起打
            _attackBox.excludeLayers = EnemyColliderConfig.Default.EnemyMask;
            _attackBox.enabled = false;

            _attackBoxHome = _attackBox.transform.localRotation;
            _attackBoxHomePos = _attackBox.transform.localPosition;
        }

        /// <summary>身体整体开关带上接触伤害盒；技能盒由 AttackWindow 单独管，别混进来</summary>
        private Collider2D[] BodyColliders()
        {
            Collider2D[] all = GetComponentsInChildren<Collider2D>(true);
            int count = 0;

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == _attackBox) continue;

                all[count++] = all[i];
            }

            System.Array.Resize(ref all, count);

            return all;
        }

        /// <summary>三个开火技能各建一个发射器：预制体不同就是不同的池与外观，别共用一个</summary>
        private void EnsureLauncher()
        {
            if (_bulletsBound) return;

            _bulletsBound = true;

            _fanBullets = CombatRoot.Acquire(fanBulletPrefab, transform, BulletFaction.Enemy);
            _blinkBullets = CombatRoot.Acquire(blinkBulletPrefab, transform, BulletFaction.Enemy);
            _reboundBullets = CombatRoot.Acquire(reboundBulletPrefab, transform, BulletFaction.Enemy);

            BindBullets();
        }

        private void BindBullets() => _logic?.BindBullets(_fanBullets, _blinkBullets, _reboundBullets);

        /// <summary>只清自己这三个发射者的弹：重打时场上那批跟着一起收掉</summary>
        private void ClearBullets()
        {
            _fanBullets?.Clear();
            _blinkBullets?.Clear();
            _reboundBullets?.Clear();
        }

        private void TickTint()
        {
            bool black = _logic.Black;

            if (black == _tintBlack) return;

            _tintBlack = black;
            _tint.Apply(black);
        }

        private void CacheReboundZone()
        {
            Transform zone = transform.Find(ReboundChildName);
            if (zone == null)
            {
                Debug.LogWarning($"[FlylzController] 找不到 {ReboundChildName} 子物体：这个 Boss 不会弹反。");
                return;
            }

            Collider2D trigger = zone.GetComponent<Collider2D>();
            if (trigger == null || !trigger.isTrigger)
            {
                Debug.LogWarning($"[FlylzController] {ReboundChildName} 上没有触发器碰撞体（Is Trigger 未勾选）：弹反收不到子弹。");
                return;
            }

            FlylzRebound forwarder = zone.GetComponent<FlylzRebound>();
            if (forwarder == null) forwarder = zone.gameObject.AddComponent<FlylzRebound>();

            forwarder.Init(this);

            _reboundFlash = new ReboundFlash(trigger, reboundFlashTime);
        }

#if UNITY_EDITOR
        /// <summary>无障碍跳过战斗：无敌窗会把伤害整下吞掉，打不动就直接抹血</summary>
        public void DebugKill()
        {
            if (!_built || _dead || _awaitingIntro) return;

            if (_logic.TakeDamage(new Damage(_logic.CurHealth, DamageSource.Melee, Vector2.zero, 0f))) return;

            _logic.SetHealth(0);
        }

        private void Reset()
        {
            bulletMuzzle = Vector2.zero;
            minionClearance = 0.5f;
        }

        private void OnDrawGizmosSelected()
        {
            EnemyGizmos.DrawSight(transform, EnemyColliderSetup.DetectChildName);
            EnemyGizmos.DrawSight(transform, ReboundChildName);

            Gizmos.color = EnemyGizmos.Chase;
            Gizmos.DrawWireSphere(transform.position, idealDistance);

            Gizmos.color = EnemyGizmos.Patrol;
            Gizmos.DrawWireSphere(transform.position, dashRange);

            Gizmos.color = EnemyGizmos.Sight;
            Gizmos.DrawWireSphere(transform.position, slashRange);

            Gizmos.color = EnemyGizmos.Sight;
            Gizmos.DrawWireSphere(transform.position, fanRange);

            Gizmos.color = EnemyGizmos.Chase;
            Gizmos.DrawWireSphere(transform.position, blinkRange);

            Gizmos.color = EnemyGizmos.Chase;
            Gizmos.DrawWireSphere(transform.position, summonRange);

            Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, summonRadius);

            Rect area = _built
                ? _blinkRect
                : new Rect((Vector2)transform.position + blinkAreaOffset - blinkAreaSize * 0.5f, blinkAreaSize);

            Gizmos.color = new Color(0.35f, 1f, 0.65f, 0.85f);
            Gizmos.DrawWireCube(area.center, area.size);

            Rect summon = _built
                ? _summonRect
                : new Rect((Vector2)transform.position + summonAreaOffset - summonAreaSize * 0.5f, summonAreaSize);

            Gizmos.color = new Color(0.4f, 0.75f, 1f, 0.85f);
            Gizmos.DrawWireCube(summon.center, summon.size);
        }
#endif
    }
}
