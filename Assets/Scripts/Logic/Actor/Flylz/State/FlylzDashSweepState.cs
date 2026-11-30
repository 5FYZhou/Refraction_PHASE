using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>黑 · 位移范围攻击：原地前摇 → 全向锁定后向前位移 → 原地后摇</summary>
    /// <remarks>方向与位移都是全向的（飞行怪），攻击段的伤害由表现层按 dashAttackRadius 撑开的攻击盒结算</remarks>
    public sealed class FlylzDashSweepState : BaseState<FlylzStateTag, LogicContext>
    {
        private readonly FlylzLogic _owner;
        private readonly IMoveMotor _motor;
        private readonly FlylzConfig _config;

        private FlylzSkillPhase _phase;
        private float _phaseStart;
        private Vector2 _lockedDir = Vector2.right;
        private bool _done;

        public FlylzDashSweepState(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;
            _motor = motor;
            _config = config;
        }

        public override FlylzStateTag Tag => FlylzStateTag.DashSweep;

        public FlylzSkillPhase Phase => _phase;

        public override void Enter(in LogicContext ctx)
        {
            _phase = FlylzSkillPhase.Windup;
            _phaseStart = ctx.GameTime.now;
            _done = false;

            _motor.SnapVelocity(Vector2.zero);

            _owner.BeginDash(ctx.GameTime.now);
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

            if (elapsed < _config.dashWindupTime) return;

            _lockedDir = _owner.LockedDirTo(ctx.WorldInfo.Pos, ctx.WorldInfo.Face);

            _phase = FlylzSkillPhase.Strike;
            _phaseStart = ctx.GameTime.now;

            _motor.SnapVelocity(_lockedDir * _config.dashSpeed);
        }

        private void TickStrike(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(_lockedDir * _config.dashSpeed);

            if (elapsed < _config.dashTime) return;

            _phase = FlylzSkillPhase.Recover;
            _phaseStart = ctx.GameTime.now;

            _motor.SnapVelocity(Vector2.zero);
        }

        private void TickRecover(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            if (elapsed < _config.dashRecoverTime) return;

            _owner.SetPending(FlylzStateTag.Decide);
            _done = true;
        }
    }
}
