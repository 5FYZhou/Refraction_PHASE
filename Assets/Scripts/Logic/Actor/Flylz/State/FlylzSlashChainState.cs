using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>黑 · 连续切割：每次「前摇 → 沿锁定方向冲两倍连线距离 → 后摇」，次数之间不留空档</summary>
    /// <remarks>每次前摇结束重新锁方向并记下当时连线距离；撞墙也算这一刀走完</remarks>
    public sealed class FlylzSlashChainState : BaseState<FlylzStateTag, LogicContext>
    {
        private const float MinSlashDistance = 0.5f;

        private readonly FlylzLogic _owner;
        private readonly IMoveMotor _motor;
        private readonly FlylzConfig _config;

        private FlylzSkillPhase _phase;
        private float _phaseStart;
        private Vector2 _lockedDir = Vector2.right;
        private float _dashDistance;
        private float _travelled;
        private int _index;
        private bool _done;

        public FlylzSlashChainState(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;
            _motor = motor;
            _config = config;
        }

        public override FlylzStateTag Tag => FlylzStateTag.SlashChain;

        public FlylzSkillPhase Phase => _phase;

        public override void Enter(in LogicContext ctx)
        {
            _index = 0;
            _done = false;

            _motor.SnapVelocity(Vector2.zero);

            _owner.BeginSlash(ctx.GameTime.now);

            BeginWindup(in ctx);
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
                    TickStrike(in ctx);
                    break;

                case FlylzSkillPhase.Recover:
                    TickRecover(in ctx, elapsed);
                    break;
            }
        }

        public override bool IsDone(in LogicContext ctx) => _done;

        public override void Exit() { }

        private void BeginWindup(in LogicContext ctx)
        {
            _phase = FlylzSkillPhase.Windup;
            _phaseStart = ctx.GameTime.now;

            _motor.SnapVelocity(Vector2.zero);
        }

        private void TickWindup(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            _owner.FaceTarget(_owner.TargetPos - ctx.WorldInfo.Pos);

            if (elapsed < _config.slashWindupTime) return;

            Vector2 from = ctx.WorldInfo.Pos;

            _lockedDir = _owner.LockedDirTo(from, ctx.WorldInfo.Face);
            _dashDistance = Mathf.Max((_owner.TargetPos - from).magnitude * 2f, MinSlashDistance);
            _travelled = 0f;

            _phase = FlylzSkillPhase.Strike;
            _phaseStart = ctx.GameTime.now;

            _motor.SnapVelocity(_lockedDir * _config.slashSpeed);
        }

        private void TickStrike(in LogicContext ctx)
        {
            _motor.SnapVelocity(_lockedDir * _config.slashSpeed);

            _travelled += _config.slashSpeed * ctx.GameTime.deltaTime;

            if (_travelled < _dashDistance && !ctx.WorldInfo.TouchingWall) return;

            _phase = FlylzSkillPhase.Recover;
            _phaseStart = ctx.GameTime.now;

            _motor.SnapVelocity(Vector2.zero);
        }

        private void TickRecover(in LogicContext ctx, float elapsed)
        {
            _motor.SnapVelocity(Vector2.zero);

            if (elapsed < _config.slashRecoverTime) return;

            _index++;

            if (_index < _config.slashCount)
            {
                BeginWindup(in ctx);
                return;
            }

            _owner.SetPending(FlylzStateTag.Decide);
            _done = true;
        }
    }
}
