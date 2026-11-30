using Refraction.Data;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>Boss flylz 的状态组：悬浮 / 决策 / 观察 / 逼近 / 黑白各三个技能，切态判定都在这里</summary>
    /// <remarks>技能不被抢占，起手后一定走完三段；下一态由状态自己写进 Pending，状态组只负责取走</remarks>
    public sealed class FlylzMoveGroup : StateGroup<FlylzStateTag, LogicContext>
    {
        protected override FlylzStateTag EmptyTag => FlylzStateTag.None;

        private readonly FlylzLogic _owner;

        public FlylzMoveGroup(FlylzLogic owner, IMoveMotor motor, FlylzConfig config)
        {
            _owner = owner;

            RegisterState(new FlylzIdleState(motor));
            RegisterState(new FlylzDecideState(owner, motor));
            RegisterState(new FlylzObserveState(owner, motor));
            RegisterState(new FlylzApproachState(owner, motor));

            RegisterState(new FlylzDashSweepState(owner, motor, config));
            RegisterState(new FlylzSlashChainState(owner, motor, config));
            RegisterState(new FlylzFanBarrageState(owner, motor, config));
            RegisterState(new FlylzBlinkShotState(owner, motor, config));
            RegisterState(new FlylzSummonState(owner, motor, config));
        }

        public FlylzStateTag Current =>
            machine.CurrentState == null ? FlylzStateTag.None : machine.CurrentState.Tag;

        /// <summary>技能内部相位：只有技能态认这个字段，其余一律 None</summary>
        public FlylzSkillPhase Phase => machine.CurrentState switch
        {
            FlylzDashSweepState dash => dash.Phase,
            FlylzSlashChainState slash => slash.Phase,
            FlylzFanBarrageState fan => fan.Phase,
            FlylzBlinkShotState blink => blink.Phase,
            FlylzSummonState summon => summon.Phase,
            _ => FlylzSkillPhase.None,
        };

        public void Tick(in LogicContext ctx) => TickStates(ctx);

        /// <summary>没进战斗就悬浮；进了战斗取状态自己排的下一态，没排就回决策</summary>
        protected override FlylzStateTag Fallback(in LogicContext ctx)
        {
            if (!_owner.Engaged) return FlylzStateTag.Idle;

            FlylzStateTag pending = _owner.TakePending();

            return pending == FlylzStateTag.None ? FlylzStateTag.Decide : pending;
        }

        /// <summary>开战当帧从悬浮切进决策；技能与观察 / 逼近途中不许插队</summary>
        protected override bool TryDecidePreempt(in LogicContext ctx, out FlylzStateTag target)
        {
            target = EmptyTag;

            if (!_owner.Engaged) return false;
            if (Current != FlylzStateTag.Idle && Current != FlylzStateTag.None) return false;

            target = FlylzStateTag.Decide;

            return true;
        }

        protected override bool TryCommitPreempt(in LogicContext ctx, FlylzStateTag target) => true;
    }
}
