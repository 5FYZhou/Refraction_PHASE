using Refraction.Logic.Actor;

namespace Refraction.Presentation.Actor
{
    /// <summary>Boss 契约：战斗根直接持有并驱动，不进 EnemyMgr</summary>
    public interface IManagedBoss
    {
        BossType Type { get; }

        bool IsDead { get; }

        float IntroTime { get; }

        float DeathTime { get; }

        void Active(bool on);

        /// <summary>演完才放开 AI：Active 之后、这一步之前碰撞与执行器一直关着</summary>
        void PlayIntro();

        void ManagedTick(float deltaTime);

#if UNITY_EDITOR
        void DebugKill();
#endif
    }
}
