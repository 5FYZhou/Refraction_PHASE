using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>白 · 闪现射击：每次「随机闪现 → 原地前摇 → 锁定玩家打一发 → 原地后摇」，次数之间不留空档</summary>
    /// <remarks>闪现用 SpawnAt 直接改位置：落点只夹进开战时的探测盒，不做墙体校验，半径按场地留小一点更稳</remarks>
    public sealed class FlylzBlinkShotState : BaseState<FlylzStateTag, LogicContext>
    {
        private readonly FlylzLogic _owner;
        private readonly IMoveMotor _motor;
        private readonly FlylzConfig _config;

        private FlylzSkillPhase _phase;
        private float _phaseStart;
        private int _index;
        private bool _done;

        public FlylzBlinkShotState(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;
            _motor = motor;
            _config = config;
        }

        public override FlylzStateTag Tag => FlylzStateTag.BlinkShot;

        public FlylzSkillPhase Phase => _phase;

        public override void Enter(in LogicContext ctx)
        {
            _index = 0;
            _done = false;

            _owner.BeginBlink(ctx.GameTime.now);

            Blink(in ctx);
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

        /// <summary>闪现落地：位置当场换掉，落点速度清零再进前摇</summary>
        private void Blink(in LogicContext ctx)
        {
            _motor.SpawnAt(_owner.RollBlinkPoint(ctx.WorldInfo.Pos), Vector2.zero);

            _phase = FlylzSkillPhase.Windup;
            _phaseStart = ctx.GameTime.now;
        }

        private void TickWindup(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            _owner.FaceTarget(_owner.TargetPos - ctx.WorldInfo.Pos);

            if (elapsed < _config.blinkWindupTime) return;

            _owner.FireFromMuzzle(ctx.WorldInfo.Pos, _owner.LockedDirTo(ctx.WorldInfo.Pos, ctx.WorldInfo.Face));

            _phase = FlylzSkillPhase.Recover;
            _phaseStart = ctx.GameTime.now;
        }

        private void TickRecover(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            if (elapsed < _config.blinkRecoverTime) return;

            _index++;

            if (_index < _config.blinkRepeats)
            {
                Blink(in ctx);
                return;
            }

            _owner.SetPending(FlylzStateTag.Decide);
            _done = true;
        }
    }
}
