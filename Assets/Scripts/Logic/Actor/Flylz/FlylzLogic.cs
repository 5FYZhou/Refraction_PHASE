using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Combat;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>Boss flylz：黑白两套技能池 + 决策 / 观察 / 逼近循环，状态推进交给 FlylzMoveGroup</summary>
    /// <remarks>飞行怪没有巡逻也没有脱战：进战斗靠视线触发器，进入后不再退出；技能锁定一律 360 度</remarks>
    public sealed class FlylzLogic : EnemyLogicBase
    {
        private const float FaceDeadZone = 0.05f;
        private const float DirEps = 1e-6f;

        private readonly FlylzConfig _config;
        private readonly FlylzRange _range;
        private readonly FlylzMoveGroup _moveGroup;
        private readonly Cooldown _dashCooldown = new();
        private readonly Cooldown _slashCooldown = new();
        private readonly Cooldown _fanCooldown = new();
        private readonly Cooldown _blinkCooldown = new();
        private readonly Cooldown _summonCooldown = new();
        private readonly Cooldown _reboundCooldown = new();
        private readonly System.Random _rng = new();
        private readonly Vector2 _muzzle;
        private readonly IBlinkArea _blinkArea;

        private EnemyTargetInfo _target;
        private IMinionHost _minions;
        private IBulletLauncher _fanBullets;
        private IBulletLauncher _blinkBullets;
        private IBulletLauncher _reboundBullets;
        private bool _engaged;
        private FlylzStateTag _pending;

        public FlylzLogic(
            IMoveMotor motor,
            FlylzConfig config,
            IHurtView hurtView,
            bool black = false,
            bool aiEnabled = true,
            in FlylzRange range = default,
            Vector2 muzzle = default,
            IBlinkArea blinkArea = null)
            : base(motor, config, hurtView, aiEnabled, black)
        {
            _config = config;
            _range = range;
            _muzzle = muzzle;
            _blinkArea = blinkArea;
            _moveGroup = new FlylzMoveGroup(this, motor, config);
        }

        public FlylzStateTag CurrentTag => _moveGroup.Current;

        /// <summary>当前技能走到哪一段：非技能态为 None，表现层只读它转视角</summary>
        public FlylzSkillPhase Phase => _moveGroup.Phase;

        /// <summary>进过战斗区就再也不退出去</summary>
        public bool Engaged => _engaged;

        public override bool Alert => _engaged;

        /// <summary>二阶段：血量掉到阈值比例以下，决策更快、逼近更凶</summary>
        public bool Phase2 => CurHealth <= MaxHealth * _config.phase2HealthRatio;

        public float DecideInterval => _config.decideInterval * (Phase2 ? _config.phase2DecideScale : 1f);

        public float ApproachSpeed => _config.approachSpeed * (Phase2 ? _config.phase2ApproachScale : 1f);

        public float IdealDistance => _range.Ideal;

        public float ObserveDriftSpeed => _config.observeDriftSpeed;

        public float ApproachSway => _config.approachSway;

        public float DashAttackRadius => _config.dashAttackRadius;

        /// <summary>位移范围攻击的攻击段：表现层按它开关那个按 dashAttackRadius 撑开的攻击盒</summary>
        public bool AttackWindow => CurrentTag == FlylzStateTag.DashSweep && Phase == FlylzSkillPhase.Strike;

        /// <summary>下一个要切的状态：状态自己写完，状态组取走后清零</summary>
        public void SetPending(FlylzStateTag tag) => _pending = tag;

        public FlylzStateTag TakePending()
        {
            FlylzStateTag tag = _pending;
            _pending = FlylzStateTag.None;

            return tag;
        }

        /// <summary>前摇转身体跟人：位移范围攻击 / 连续切割 / 扇形弹幕 / 闪现射击四种前摇</summary>
        public bool AimAtTarget =>
            Phase == FlylzSkillPhase.Windup &&
            (CurrentTag == FlylzStateTag.DashSweep || CurrentTag == FlylzStateTag.SlashChain ||
             CurrentTag == FlylzStateTag.FanBarrage || CurrentTag == FlylzStateTag.BlinkShot);

        /// <summary>攻击段：方向已在前摇结束那一帧锁死，表现层停止跟人</summary>
        public bool AimLocked =>
            Phase == FlylzSkillPhase.Strike &&
            (CurrentTag == FlylzStateTag.DashSweep || CurrentTag == FlylzStateTag.SlashChain);

        /// <summary>召唤前摇：表现层据它抖动 + 颜色闪烁</summary>
        public bool SummonWarning => CurrentTag == FlylzStateTag.Summon && Phase == FlylzSkillPhase.Windup;

        /// <summary>转向要看的点：优先受击盒中心，缺了退回玩家枢轴</summary>
        public Vector2 AimPoint => _target.HalfSize.sqrMagnitude > 0f ? _target.BodyCenter : TargetPos;

        protected override float ContactDamage => _config.contactDamage;

        protected override float ContactInterval => _config.contactInterval;

        protected override float ContactKnockback => _config.contactKnockback;

        /// <summary>表现层唯一入口：写入本帧玩家信息，再走基类帧序</summary>
        public void FixedTick(in LogicContext ctx, in EnemyTargetInfo target)
        {
            _target = target;
            SetSight(target.Known, target.Visible, target.Pos);

            if (target.Visible) _engaged = true;

            FixedTick(ctx);
        }

        /// <summary>水平朝向对准玩家；玩家正上 / 正下方时保持原朝向</summary>
        public void FaceTarget(Vector2 delta)
        {
            if (Mathf.Abs(delta.x) <= FaceDeadZone) return;

            Motor.FaceTowards(new Vector2(Mathf.Sign(delta.x), 0f));
        }

        /// <summary>技能池里随机一个；一个都不满足就 None。多个同时可用时等概率</summary>
        public FlylzStateTag PickSkill(Vector2 pos, float now)
        {
            int seen = 0;
            FlylzStateTag picked = FlylzStateTag.None;

            if (DashReady(pos, now) && Take(ref seen)) picked = FlylzStateTag.DashSweep;
            if (SlashReady(pos, now) && Take(ref seen)) picked = FlylzStateTag.SlashChain;
            if (FanReady(pos, now) && Take(ref seen)) picked = FlylzStateTag.FanBarrage;
            if (BlinkReady(pos, now) && Take(ref seen)) picked = FlylzStateTag.BlinkShot;
            if (SummonReady(pos, now) && Take(ref seen)) picked = FlylzStateTag.Summon;

            return picked;
        }

        /// <summary>决策结果：技能优先，其次距离超上限就逼近，否则观察</summary>
        public FlylzStateTag DecideNext(Vector2 pos, float now)
        {
            FlylzStateTag skill = PickSkill(pos, now);

            if (skill != FlylzStateTag.None) return skill;

            return InRange(pos, _range.Ideal) ? FlylzStateTag.Observe : FlylzStateTag.Approach;
        }

        public void BeginDash(float now) => _dashCooldown.MarkUsed(now, _config.dashCooldown);

        public void BeginSlash(float now) => _slashCooldown.MarkUsed(now, _config.slashCooldown);

        public void BeginFan(float now) => _fanCooldown.MarkUsed(now, _config.fanCooldown);

        public void BeginBlink(float now) => _blinkCooldown.MarkUsed(now, _config.blinkCooldown);

        public void BeginSummon(float now) => _summonCooldown.MarkUsed(now, _config.summonCooldown);

        /// <summary>弹反：只有黑形态能弹，冷却之内只能弹一轮</summary>
        public bool CanRebound(float now) => Black && _reboundCooldown.CanUse(now);

        public void MarkRebounded(float now) => _reboundCooldown.MarkUsed(now, _config.reboundCooldown);

        public void BindMinions(IMinionHost host) => _minions = host;

        /// <summary>三个开火技能各吃一份发射器：扇形弹幕 / 闪现射击 / 弹反补射，留空的那个就不开火</summary>
        public void BindBullets(IBulletLauncher fan, IBulletLauncher blink, IBulletLauncher rebound)
        {
            _fanBullets = fan;
            _blinkBullets = blink;
            _reboundBullets = rebound;
        }

        public int MinionRoomCount =>
            _minions == null ? 0 : Mathf.Max(0, _config.summonLimit - _minions.AliveCount);

        /// <summary>召唤攻击段：名额不够就少召，一个名额都没有就空走</summary>
        public void SummonOnce()
        {
            if (_minions == null) return;

            int count = Mathf.Min(_config.summonCount, MinionRoomCount);

            if (count > 0) _minions.Summon(count);
        }

        /// <summary>观察时长：在区间里随机</summary>
        public float RollObserveTime()
        {
            float min = Mathf.Min(_config.observeTimeMin, _config.observeTimeMax);
            float max = Mathf.Max(_config.observeTimeMin, _config.observeTimeMax);

            return Mathf.Lerp(min, max, (float)_rng.NextDouble());
        }

        /// <summary>观察漂移方向：随机，但去掉朝玩家靠近的那一半，免得观察变成慢慢贴脸</summary>
        public Vector2 RollDriftDir(Vector2 pos)
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));

            return Vector2.Dot(dir, TargetPos - pos) > 0f ? -dir : dir;
        }

        /// <summary>闪现落点：以自身为圆心的圆面内均匀取点（半径开根号才不往圆心堆），最后夹进战斗区域</summary>
        public Vector2 RollBlinkPoint(Vector2 pos)
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float radius = _config.blinkRadius * Mathf.Sqrt((float)_rng.NextDouble());

            Vector2 point = pos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            return _blinkArea != null ? _blinkArea.Clamp(point) : point;
        }

        /// <summary>扇形里的随机方向：中线左右各半个张角内均匀取</summary>
        public Vector2 RollFanDir(Vector2 center)
        {
            float half = _config.fanAngle * 0.5f;
            float offset = Mathf.Lerp(-half, half, (float)_rng.NextDouble());

            return Rotate(center, offset);
        }

        /// <summary>弹反补射：弹反点周围随机落点各发一颗，方向锁玩家当前位置</summary>
        public void ReboundBurst(Vector2 origin)
        {
            if (_reboundBullets == null || _config.reboundBulletCount <= 0) return;

            for (int i = 0; i < _config.reboundBulletCount; i++)
            {
                Vector2 point = origin + RandomInRadius(_config.reboundSpawnRadius);

                Fire(_reboundBullets, point, TargetPos - point, _config.reboundBullet);
            }
        }

        /// <summary>锁定方向：两点重合就退回朝向，别让零向量把速度清零</summary>
        public Vector2 LockedDirTo(Vector2 from, int face)
        {
            Vector2 delta = TargetPos - from;
            float distance = delta.magnitude;

            return distance > DirEps ? delta / distance : new Vector2(face, 0f);
        }

        public Vector2 Muzzle(Vector2 pos, Vector2 dir)
        {
            float length = _muzzle.magnitude;

            return length > DirEps ? pos + dir * length : pos;
        }

        /// <summary>扇形弹幕开火：走扇形那一套子弹与参数</summary>
        public void FireFan(Vector2 pos, Vector2 dir) =>
            Fire(_fanBullets, Muzzle(pos, dir), dir, _config.fanBullet);

        /// <summary>闪现射击开火：走闪现那一套子弹与参数</summary>
        public void FireBlink(Vector2 pos, Vector2 dir) =>
            Fire(_blinkBullets, Muzzle(pos, dir), dir, _config.blinkBullet);

        protected override void StopOnSpot(in LogicContext ctx) => Motor.SnapVelocity(Vector2.zero);

        protected override void OnAiTick(in LogicContext ctx) => _moveGroup.Tick(in ctx);

        private bool DashReady(Vector2 pos, float now) =>
            Black && _dashCooldown.CanUse(now) && InRange(pos, _range.Dash);

        private bool SlashReady(Vector2 pos, float now) =>
            Black && _slashCooldown.CanUse(now) && InRange(pos, _range.Slash);

        private bool FanReady(Vector2 pos, float now) =>
            !Black && _fanCooldown.CanUse(now) && InRange(pos, _range.Fan);

        private bool BlinkReady(Vector2 pos, float now) =>
            !Black && _blinkCooldown.CanUse(now) && InRange(pos, _range.Blink);

        private bool SummonReady(Vector2 pos, float now) =>
            !Black && _summonCooldown.CanUse(now) && _minions != null && _minions.Available &&
            MinionRoomCount > 0 && InRange(pos, _range.Summon);

        private bool InRange(Vector2 pos, float range) =>
            (TargetPos - pos).sqrMagnitude <= range * range;

        /// <summary>蓄水池抽样：第 seen 个候选以 1/(seen+1) 顶替，让可用技能等概率被选中</summary>
        private bool Take(ref int seen)
        {
            bool picked = _rng.Next(seen + 1) == seen;

            seen++;

            return picked;
        }

        private Vector2 RandomInRadius(float radius)
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float r = radius * Mathf.Sqrt((float)_rng.NextDouble());

            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        }

        private void Fire(IBulletLauncher launcher, Vector2 origin, Vector2 dir, in FlylzConfig.Bullet bullet)
        {
            if (launcher == null || bullet.speed <= 0f) return;
            if (dir.sqrMagnitude <= DirEps) return;

            launcher.Launch(new BulletSpawn(
                origin,
                dir.normalized,
                bullet.speed,
                bullet.damage,
                bullet.knockback));
        }

        private static Vector2 Rotate(Vector2 dir, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            return new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
        }
    }
}
