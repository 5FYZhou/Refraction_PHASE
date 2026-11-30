namespace Refraction.Logic.Actor
{
    /// <summary>Boss 种类：Boss 战记账与「一种只打一次」的判据，新增 Boss 只许在末尾追加</summary>
    /// <remarks>数值会被 Boss 账本跨关记住，中间插值会让老存档把 A 的已击败算到 B 头上</remarks>
    public enum BossType
    {
        None = 0,

        Mmfly = 1,

        Flylz = 2,
    }
}
