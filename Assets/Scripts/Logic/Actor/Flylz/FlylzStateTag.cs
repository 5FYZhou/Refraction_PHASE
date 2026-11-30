namespace Refraction.Logic.Actor
{
    /// <summary>Boss flylz 的独立状态：Idle 未开战，Decide / Observe / Approach 是循环，其余六个是黑白技能</summary>
    public enum FlylzStateTag
    {
        None = 0,

        Idle,

        Decide,

        Observe,

        Approach,

        DashSweep,

        SlashChain,

        FanBarrage,

        BlinkShot,

        Summon,
    }
}
