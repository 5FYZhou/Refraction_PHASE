using Refraction.Presentation.Actor;

namespace Refraction.Presentation.Combat
{
    /// <summary>房间上报的信号：进门（关门锁人）与走进战斗区（Boss 才开始演出）</summary>
    public enum BossRoomSignal
    {
        PlayerEntered = 0,

        FightReached = 1,
    }

    /// <summary>房间上报信号：返回 true 才算受理；false 时房间保持上膛，等下一次上报</summary>
    public delegate bool BossRoomSignalHandler(IBossRoom room, BossRoomSignal signal);

    /// <summary>Boss 房契约：战斗根按它关开门、推进门动画，并取它指认的 Boss</summary>
    public interface IBossRoom
    {
        IManagedBoss Boss { get; }

        /// <summary>门升降在这里推进：碰撞体跟着门走，慢一帧玩家就能从门缝里挤出去</summary>
        void FixedTick(float deltaTime);

        void CloseDoors();

        void OpenDoors();

        void Clear();

        /// <summary>已击败：整间房连同门与触发器一起关掉</summary>
        void Deactivate();
    }
}
