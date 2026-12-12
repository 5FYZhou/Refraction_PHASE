using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Combat;
using Refraction.Logic.Events;
using Refraction.Logic.Input;
using Refraction.Logic.Level;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    public sealed class PlayerLogic : ActorLogic, IHitLanded
    {
        private const int FallDamage = 1;

        private MoveGroup _moveGroup;
        private PostureGroup _postureGroup;
        private AttackGroup _attackGroup;
        private ReboundGroup _rebound;
        private TransitMotor _transit;
        private IMoveMotor _motor;
        private InputBuffer _buffer;
        private PlayerConfig _config;
        private readonly PolarityGauge _polarity;

        private readonly PlayerDeps _deps;
        private readonly Cooldown _chargeCooldown = new();
        private ChargePhase _chargePhase;
        private float _chargeEnterTime;
        private float _chargeNow;
        private float _restoreElapsed = -1f;
        private bool _armPending;
        private bool _black;

        private Vector2 _lastGroundedPos;
        private bool _hasGroundedPos;
        private float _moveX;

        private float _lookY;
        private int _lookDir;
        private float _lookHold;
        private float _lookRamp;

        private DoorEntry _pendingEntry;
        private MovementStateTag _pendingEntryTag;
        private int _pendingEntryFace;
        private bool _hasPendingEntry;
        private bool _meetBossReset;

        public PlayerLogic(IMoveMotor motor, PlayerConfig config, InputBuffer buffer, 
            PlayerDeps deps, IHurtView hurtView, IBlackAttackView blackAttack = null) : base(motor, config, hurtView)
        {
            _deps = deps ?? new PlayerDeps();
            _postureGroup = new(config, motor);
            _moveGroup = new(motor, config, buffer, _postureGroup);
            _attackGroup = new(config, motor, _deps, _postureGroup, blackAttack, Conditions, () => _black);
            _rebound = new(config, blackAttack as IReboundView);
            _transit = new(motor, config, _moveGroup);
            _motor = motor;
            _buffer = buffer;
            _config = config;
            _polarity = new(config.maxPolarity);
            EventBus<AfterimageLinkHit>.Subscribe(OnAfterimageLinkHit);
            EventBus<WorldPolarityChanged>.Subscribe(OnWorldPolarityChanged);
        }

        /// <summary>出生就在空中时为 false</summary>
        public bool HasGroundedPos => _hasGroundedPos;

        public Vector2 LastGroundedPos => _lastGroundedPos;

        /// 广播血量：装配与掉血后发
        public void Announce()
        {
            EventBus<PlayerHealthChanged>.Publish(new(CurHealth, MaxHealth));
        }

        public MovementStateTag CurrentTag => _moveGroup.CurrentTag;

        /// <summary>地图态中：地面按住地图键</summary>
        public bool MapOpen { get; private set; }

        public bool Invincible { get; private set; }

        public void ToggleInvincible() => Invincible = !Invincible;

        public float MoveX => _moveX;

        public float LookY => _lookY * _config.lookDistance;

        public PostureStateTag PostureTag => _postureGroup.Current;

        public float CrouchProgress => _postureGroup.CrouchProgress;

        public AttackStateTag AttackTag => _attackGroup.Current;

        public int Polarity => _polarity.Value;

        public int MaxPolarity => _polarity.Max;

        public void SetPolarity(int value) => _polarity.Set(value);

        public void OnHitLanded() => AddPolarity(_config.polarityPerHit);

        public void OnMeleeHitLanded()
        {
            OnHitLanded();
            EventBus<RequestHitStop>.Publish(new(_config.meleeHitStopTime));
        }

        public void OnReboundReflected(Vector2 reflectDir)
        {
            _attackGroup.RefundAirDash(_config.blackDashReboundRefund);

            EventBus<RequestHitStop>.Publish(new(_config.reboundHitStopTime));

            if (_config.reboundShakeIntensity <= 0f) return;

            EventBus<RequestCameraShake>.Publish(new(
                reflectDir * _config.reboundShakeIntensity,
                _config.reboundShakeDuration));
        }

        private void OnAfterimageLinkHit(AfterimageLinkHit evt) => AddPolarity(_config.afterimageLinkPolarity);

        private void OnWorldPolarityChanged(WorldPolarityChanged evt)
        {
            SetWorld(evt.World);

            if (!_black) return;

            CancelCharge();
            _deps.Afterimages?.Clear();
        }

        public bool IsBlack => _black;

        public void SetWorld(WorldPolarity world) => _black = world == WorldPolarity.Black;

        private void AddPolarity(int amount)
        {
            int before = _polarity.Value;
            _polarity.Add(amount);

            if (_polarity.Value != before) AnnouncePolarity();
        }

        public void AnnouncePolarity()
        {
            EventBus<PlayerPolarityChanged>.Publish(new(_polarity.Value, _polarity.Max));
        }

        public ChargePhase ChargeStage => _chargePhase;

        /// <summary>0 未充能，1 前摇走满</summary>
        public float ChargeProgress
        {
            get
            {
                if (_chargePhase == ChargePhase.Charged) return 1f;
                if (_chargePhase != ChargePhase.Charging || _config.chargePrepareTime <= 0f) return 0f;

                return Mathf.Clamp01((_chargeNow - _chargeEnterTime) / _config.chargePrepareTime);
            }
        }

        public bool IsCharged => _chargePhase == ChargePhase.Charged;

        public float ChargeElapsed => _chargePhase == ChargePhase.Charging
            ? Mathf.Max(0f, _chargeNow - _chargeEnterTime)
            : 0f;

        public void RestoreCharge(ChargePhase phase, float elapsed)
        {
            if (_black) return;

            if (phase == ChargePhase.Charged)
            {
                GoCharged();
                return;
            }

            if (phase != ChargePhase.Charging) return;

            _chargePhase = ChargePhase.Charging;
            _restoreElapsed = Mathf.Max(0f, elapsed);
        }

        public ConditionStateTag ConditionTag => Conditions.Current;

        public bool IsInvulnerable => Conditions.IsInvulnerable;

        public bool IsDashInvulnerable => Conditions.IsDashInvulnerable;

        public bool IsPhasing => Conditions.IsPhasing;

        public Vector2 HurtVelocity => Conditions.HurtVelocity;

        public Vector2 Position => Vector2.zero;

        public bool MeetBoss { get; private set; }

        public void SetMeetBoss(bool on)
        {
            if (MeetBoss == on) return;

            MeetBoss = on;
            _meetBossReset = on;
        }

        protected override void OnFixedTick(in LogicContext ctx)
        {
            if (MeetBoss)
            {
                if (_meetBossReset)
                {
                    _meetBossReset = false;
                    ResetGroupsForMeetBoss(in ctx);
                }

                LogicContext quiet = new(default, ctx.WorldInfo, ctx.GameTime);

                TickPlayer(in quiet);
                return;
            }

            TickPlayer(in ctx);
        }

        private void ResetGroupsForMeetBoss(in LogicContext ctx)
        {
            CancelCharge();
            Conditions.ClearHurt();
            _attackGroup.ChangeState(AttackStateTag.None, in ctx);
            _postureGroup.InterruptToStand(in ctx);
            _moveGroup.ChangeState(MovementStateTag.Idle, in ctx);
        }

        private void TickPlayer(in LogicContext ctx)
        {
            // 记在移动之前：帧末位置可能已在平台外
            if (ctx.WorldInfo.Grounded) RememberGround(ctx.WorldInfo.Pos);

            // 过门要在帧首之后才能动速度
            if (_hasPendingEntry)
            {
                _hasPendingEntry = false;
                _transit.Begin(in _pendingEntry, _pendingEntryTag, _pendingEntryFace, in ctx);
            }

            LogicContext tick = _transit.Apply(in ctx);
            _moveX = tick.InputSnapshot.Move.x;

            // 入缓冲的必须是最终生效的输入
            _buffer.Push(in tick.InputSnapshot, tick.GameTime.now);

            // 姿态先于移动：否则按下蹲那帧还能跳
            _postureGroup.Tick(in tick);

            MovementStateTag beforeMove = _moveGroup.CurrentTag;
            _moveGroup.Blocked = _attackGroup.BlocksMovement;
            _moveGroup.ActionsBlocked = _attackGroup.BlocksActions;
            _moveGroup.Tick(in tick);

            MapOpen = _moveGroup.CurrentTag == MovementStateTag.Map;
            _attackGroup.Locked = MapOpen;

            bool dashStarted = beforeMove != MovementStateTag.Dash && _moveGroup.CurrentTag == MovementStateTag.Dash;

            _attackGroup.Tick(in tick);

            if (_attackGroup.HoldsMoveFall) _moveGroup.ChangeState(MovementStateTag.Fall, in tick);

            _rebound.Tick(in tick, _black, _postureGroup.IsCrouching);

            TickCharge(in tick, dashStarted);

            TryReverseWorld(in tick);

            TickLook(in tick);

            _transit.AfterTick(in tick);
        }

        // 开局/传送/复活都要从 0 起算，否则残留的 LookY 会跟着新落点推镜头
        private void ResetLook()
        {
            _lookY = 0f;
            _lookDir = 0;
            _lookHold = 0f;
            _lookRamp = 0f;
        }

        private void TickLook(in LogicContext ctx)
        {
            float dt = ctx.GameTime.deltaTime;
            float vertical = ctx.InputSnapshot.Move.y;

            bool wants = Mathf.Abs(vertical) >= 0.5f
                         && Mathf.Abs(ctx.InputSnapshot.Move.x) < 0.2f
                         && ctx.WorldInfo.Grounded
                         && !MapOpen
                         && !_transit.IsActive;

            int dir = wants ? (vertical > 0f ? 1 : -1) : 0;

            if (dir != _lookDir)
            {
                _lookDir = dir;
                _lookHold = 0f;
                _lookRamp = 0f;
            }

            if (_lookDir == 0 || _lookHold < _config.lookHoldTime)
            {
                if (_lookDir != 0) _lookHold += dt;

                _lookY = Mathf.MoveTowards(_lookY, 0f, dt / Mathf.Max(0.01f, _config.lookReturnTime));
                return;
            }

            _lookRamp = Mathf.Min(1f, _lookRamp + dt / Mathf.Max(0.01f, _config.lookRampTime));

            float t = _config.lookCurve != null && _config.lookCurve.length > 0
                ? _config.lookCurve.Evaluate(_lookRamp)
                : _lookRamp;

            _lookY = _lookDir * Mathf.Clamp01(t);
        }

        private void TickCharge(in LogicContext ctx, bool dashStarted)
        {
            float now = ctx.GameTime.now;
            _chargeNow = now;

            // 黑形态起不了充能
            if (_black)
            {
                CancelCharge();
                return;
            }

            if (_armPending && _deps.Afterimages != null)
            {
                _armPending = false;
                _deps.Afterimages.Arm();
            }

            if (dashStarted && _deps.Afterimages != null && _deps.Afterimages.TrySpawn(ctx.WorldInfo.Pos, now, ctx.WorldInfo.Face))
            {
                _chargeCooldown.MarkUsed(now, _config.chargeCooldown);
                _chargePhase = ChargePhase.None;
                Conditions.BeginDashInvulnerable(_config.dashInvulnerableTime);
                Conditions.BeginPhase(_config.dashInvulnerableTime);
                return;
            }

            if (_chargePhase == ChargePhase.Charged) return;

            if (_chargePhase == ChargePhase.Charging)
            {
                if (_restoreElapsed >= 0f)
                {
                    _chargeEnterTime = now - _restoreElapsed;
                    _restoreElapsed = -1f;
                }

                if (now - _chargeEnterTime >= _config.chargePrepareTime) GoCharged();
                return;
            }

            if (!ctx.InputSnapshot.ChargePressed) return;
            if (!_chargeCooldown.CanUse(now)) return;

            if (_config.chargePrepareTime <= 0f)
            {
                GoCharged();
                return;
            }

            _chargeEnterTime = now;
            _chargePhase = ChargePhase.Charging;
        }

        private void GoCharged()
        {
            _chargePhase = ChargePhase.Charged;

            if (_deps.Afterimages == null)
            {
                _armPending = true;
                return;
            }

            _deps.Afterimages.Arm();
        }

        public void CancelCharge()
        {
            _chargePhase = ChargePhase.None;
            _chargeEnterTime = 0f;
            _restoreElapsed = -1f;
            _armPending = false;
        }

        private void TryReverseWorld(in LogicContext ctx)
        {
            if (!ctx.InputSnapshot.ReversePressed) return;
            if (_polarity.Value < _polarity.Max) return;

            _polarity.Clear();
            ResetHealth();
            Conditions.BeginInvulnerable(_config.worldReverseInvulnerableTime);
            Announce();
            AnnouncePolarity();
            EventBus<RequestWorldReverse>.Publish(default);

            if (_config.worldShakeIntensity <= 0f) return;

            EventBus<RequestCameraShake>.Publish(new(
                Vector2.up * _config.worldShakeIntensity,
                _config.worldShakeDuration,
                CameraShakeMode.Omni));
        }

        protected override void OnTick(in LogicContext ctx) { }

        // 已排队未起步也算过门：相机要在落位当帧钉住
        public bool IsTransiting => _transit.IsActive || _hasPendingEntry;

        public void SpawnTo(Vector2 pos, bool invulnerable = true)
        {
            _deps.Afterimages?.Clear();
            ForgetGround();
            Place(pos, invulnerable);
        }

        // 换区域：旧落脚点不再有效
        private void ForgetGround() => _hasGroundedPos = false;

        // 掉虚空不算重生：人回来，残影留在原地
        public void FallBackTo(Vector2 pos, bool invulnerable = false) => Place(pos, invulnerable);

        private void Place(Vector2 pos, bool invulnerable)
        {
            _motor.SpawnAt(pos, Vector2.zero);

            if (invulnerable) Conditions.BeginInvulnerable(_config.invulnerableTime);

            CancelCharge();
            ResetLook();
        }

        public void Dispose()
        {
            EventBus<AfterimageLinkHit>.Unsubscribe(OnAfterimageLinkHit);
            EventBus<WorldPolarityChanged>.Unsubscribe(OnWorldPolarityChanged);
        }

        public void BeginTransit(in DoorEntry entry, MovementStateTag enterTag, int enterFace)
        {
            _pendingEntry = entry;
            _pendingEntryTag = enterTag;
            _pendingEntryFace = enterFace;
            _hasPendingEntry = true;
        }

        /// <summary>打断下蹲前摇：立刻回站立并恢复移速乘数与缩放；不在前摇里调用无副作用</summary>
        public bool InterruptCrouch(in LogicContext ctx) => _postureGroup.InterruptToStand(ctx);

        public void TakeFallDamage() => TakeDamage(new Damage(FallDamage, DamageSource.Fall));

        private void RememberGround(Vector2 pos)
        {
            _lastGroundedPos = pos;
            _hasGroundedPos = true;
        }

        public void Revive()
        {
            ResetHealth();
            Conditions.ClearHurt();
            Conditions.BeginInvulnerable(_config.invulnerableTime);
            _polarity.Clear();
            Announce();
            AnnouncePolarity();
        }

        public override bool TakeDamage(in Damage d)
        {
            if (d.Source == DamageSource.PlayerBullet) return false;

            Damage hit = d.Source == DamageSource.EnemyBullet
                ? new Damage(_config.destruction, d.Source, d.Direction, d.KnockbackSpeed)
                : d;

            // 无敌整下吞掉：不扣血也不播表现，返 true 让间隔门禁记账
            if (Invincible && IsAlive
                && !Conditions.IsInvulnerable && !Conditions.IsDashInvulnerable)
                return true;

            if (!base.TakeDamage(in hit)) return false;

            Announce();

            if (hit.Source == DamageSource.Contact || hit.Source == DamageSource.EnemyBullet) 
                EventBus<RequestHitStop>.Publish(new(_config.contactHitStopTime));

            Vector2 shakeDir = hit.Direction.sqrMagnitude > 1e-6f ? hit.Direction.normalized : Vector2.up;

            if(hit.Source != DamageSource.Fall)
                EventBus<RequestCameraShake>.Publish(new(shakeDir * _config.cameraShakeIntensity, _config.cameraShakeDuration));

            return true;
        }
    }
}
