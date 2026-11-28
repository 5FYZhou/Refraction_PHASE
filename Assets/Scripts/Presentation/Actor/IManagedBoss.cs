using Refraction.Logic.Actor;

namespace Refraction.Presentation.Actor
{
    /// <summary>Boss 契约：战斗根直接持有并驱动，不进 EnemyMgr</summary>
    /// <remarks>不进 EnemyMgr 也不进全体刷新：复位只能走 Active 关再开</remarks>
    public interface IManagedBoss
    {
        BossType Type { get; }

        bool IsDead { get; }

        /// <summary>开 = 复位后显形，关 = 收起；重打也走这里</summary>
        void Active(bool on);

        /// <summary>每物理帧推进；未装配、已死或隐藏时自己短路</summary>
        void ManagedTick(float deltaTime);

#if UNITY_EDITOR
        /// <summary>编辑器专用：把血打空，供 T 键跳过 Boss 战</summary>
        void DebugKill();
#endif
    }
}
