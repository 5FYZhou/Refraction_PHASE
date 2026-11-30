using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>白 · 召唤：抖动闪烁预警 → 当帧召出小怪 → 原地后摇</summary>
    /// <remarks>召唤是瞬发的，没有独立的攻击段时长；名额由 IMinionHost 的存活数决定</remarks>
    public sealed class FlylzSummonState : BaseState<FlylzStateTag, LogicContext>
    {
        private readonly FlylzLogic _owner;
        private readonly IMoveMotor _motor;
        private readonly FlylzConfig _config;

        private FlylzSkillPhase _phase;
        private float _phaseStart;
        private bool _done;

        public FlylzSummonState(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;
            _motor = motor;
            _config = config;
        }

        public override FlylzStateTag Tag => FlylzStateTag.Summon;

        public FlylzSkillPhase Phase => _phase;

        public override void Enter(in LogicContext ctx)
        {
            _phase = FlylzSkillPhase.Windup;
            _phaseStart = ctx.GameTime.now;
            _done = false;

            _motor.SnapVelocity(Vector2.zero);

            _owner.BeginSummon(ctx.GameTime.now);
        }

        public override void Tick(in LogicContext ctx)
        {
            float elapsed = ctx.GameTime.now - _phaseStart;

            switch (_phase)
            {
                case FlylzSkillPhase.Windup:
                    TickWindup(in ctx, elapsed);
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

            if (elapsed < _config.summonWindupTime) return;

            _owner.SummonOnce();

            _phase = FlylzSkillPhase.Recover;
            _phaseStart = ctx.GameTime.now;
        }

        private void TickRecover(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            if (elapsed < _config.summonRecoverTime) return;

            _owner.SetPending(FlylzStateTag.Decide);
            _done = true;
        }
    }
}
