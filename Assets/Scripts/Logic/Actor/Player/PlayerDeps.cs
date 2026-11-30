using Refraction.Logic.Combat;
using UnityEngine;

namespace Refraction.Logic.Actor
{
    /// <summary>玩家的外部依赖槽：装配期建好，写入方后写，逻辑持引用现读</summary>
    /// <remarks>谁写谁清：写入方在销毁时调 Clear，玩家可能比它活得久</remarks>
    public sealed class PlayerDeps
    {
        /// <summary>未装配为 null，白攻击不出弹</summary>
        public IBulletLauncher Launcher { get; set; }

        /// <summary>未装配为 null，蓄满不落影</summary>
        public IAfterimageSpawner Afterimages { get; set; }

        /// <summary>站立开火点，局部坐标</summary>
        public Vector2 MuzzleStand { get; set; }

        /// <summary>下蹲开火点</summary>
        public Vector2 MuzzleCrouch { get; set; }

        public void Clear()
        {
            Launcher = null;
            Afterimages = null;
        }
    }
}
