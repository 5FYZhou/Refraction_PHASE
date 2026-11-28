using Refraction.Logic.Actor;

namespace Refraction.Presentation.Actor
{
    /// <summary>Boss 契约：战斗根直接持有并驱动，不进 EnemyMgr</summary>
    public interface IManagedBoss
    {
        BossType Type { get; }

        bool IsDead { get; }

        /// <summary>出场演出时长（秒）：玩家锁输入与演出粒子都按它计时</summary>
        float IntroTime { get; }

        /// <summary>死亡演出时长（秒）</summary>
        float DeathTime { get; }

        /// <summary>开 = 复位后显形，关 = 收起</summary>
        void Active(bool on, bool playPerformance);

        /// <summary>每物理帧推进；演出、已死或隐藏时自己短路</summary>
        void ManagedTick(float deltaTime);

#if UNITY_EDITOR
        /// <summary>编辑器专用：把血打空（T 键）</summary>
        void DebugKill();
#endif
    }
}
