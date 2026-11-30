using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>白 · 扇形持续弹幕：原地前摇 → 按间隔在扇形里随机方向持续开火 → 原地后摇</summary>
    /// <remarks>中线每隔锁定间隔重新对准玩家，已发出的弹幕不改方向；攻击段 Boss 不移动</remarks>
    public sealed class FlylzFanBarrageState : BaseState<FlylzStateTag, LogicContext>
    {
        private readonly FlylzLogic _owner;
        private readonly IMoveMotor _motor;
        private readonly FlylzConfig _config;

        private FlylzSkillPhase _phase;
        private float _phaseStart;
        private Vector2 _center = Vector2.right;
        private float _fireAcc;
        private float _lockAcc;
        private bool _done;

        public FlylzFanBarrageState(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;
            _motor = motor;
            _config = config;
        }

        public override FlylzStateTag Tag => FlylzStateTag.FanBarrage;

        public FlylzSkillPhase Phase => _phase;

        public override void Enter(in LogicContext ctx)
        {
            _phase = FlylzSkillPhase.Windup;
            _phaseStart = ctx.GameTime.now;
            _done = false;

            _motor.SnapVelocity(Vector2.zero);

            _owner.BeginFan(ctx.GameTime.now);
        }

        public override void Tick(in LogicContext ctx)
        {
            float elapsed = ctx.GameTime.now - _phaseStart;

            switch (_phase)
            {
                case FlylzSkillPhase.Windup:
                    TickWindup(in ctx, elapsed);
                    break;

                case FlylzSkillPhase.Strike:
                    TickStrike(in ctx, elapsed);
                    break;

                case FlylzSkillPhase.Recover:
                    TickRecover(in ctx, elapsed);
                    break;
            }
        }

        public override bool IsDone(in LogicContext ctx) => _done;

        public override void Exit() { }

        private void TickWindup(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            _owner.FaceTarget(_owner.TargetPos - ctx.WorldInfo.Pos);

            if (elapsed < _config.fanWindupTime) return;

            _center = _owner.LockedDirTo(ctx.WorldInfo.Pos, ctx.WorldInfo.Face);
            _fireAcc = 0f;
            _lockAcc = 0f;

            _phase = FlylzSkillPhase.Strike;
            _phaseStart = ctx.GameTime.now;
        }

        private void TickStrike(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            _lockAcc += ctx.GameTime.deltaTime;

            if (_lockAcc >= _config.fanLockInterval)
            {
                _lockAcc = 0f;
                _center = _owner.LockedDirTo(ctx.WorldInfo.Pos, ctx.WorldInfo.Face);
            }

            TickFire(in ctx);

            if (elapsed < _config.fanDuration) return;

            _phase = FlylzSkillPhase.Recover;
            _phaseStart = ctx.GameTime.now;
        }

        private void TickRecover(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            if (elapsed < _config.fanRecoverTime) return;

            _owner.SetPending(FlylzStateTag.Decide);
            _done = true;
        }

        /// <summary>间隔为 0 时每物理帧一发；有间隔就按累计时间补齐，掉帧也不会少打</summary>
        private void TickFire(in LogicContext ctx)
        {
            if (_config.fanInterval <= 0f)
            {
                FireOnce(in ctx);
                return;
            }

            _fireAcc += ctx.GameTime.deltaTime;

            while (_fireAcc >= _config.fanInterval)
            {
                _fireAcc -= _config.fanInterval;

                FireOnce(in ctx);
            }
        }

        private void FireOnce(in LogicContext ctx)
        {
            Vector2 dir = _owner.RollFanDir(_center);

            _owner.FireFromMuzzle(ctx.WorldInfo.Pos, dir);
        }
    }
}
