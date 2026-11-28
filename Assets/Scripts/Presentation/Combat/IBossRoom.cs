using Refraction.Presentation.Actor;

namespace Refraction.Presentation.Combat
{
    /// <summary>进门回调：房间在注册时领走它，玩家踏进触发器就交回自己</summary>
    public delegate void BossRoomEnterHandler(IBossRoom room);

    /// <summary>Boss 房契约：战斗根按它关开门、推进门动画，并取它指认的 Boss 与自己的表对号</summary>
    public interface IBossRoom
    {
        IManagedBoss Boss { get; }

        /// <summary>门升降在这里推进：碰撞体跟着门走，慢一帧玩家就能从门缝里挤出去</summary>
        void FixedTick(float deltaTime);

        void CloseDoors();

        void OpenDoors();

        /// <summary>打完收工：开门并永久熄火，玩家再进出都不再开战</summary>
        void Clear();
    }
}
