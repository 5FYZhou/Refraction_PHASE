using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>常驻系统眼里的玩家：给镜头落位与地图面板用</summary>
    public interface IPlayerAnchor
    {
        bool IsTransiting { get; }

        bool MapOpen { get; }

        /// <summary>站立观察的垂直偏移，世界单位：负向下、正向上、0 无；玩家逻辑已乘好距离，相机只读</summary>
        float LookY { get; }

        Transform Transform { get; }
    }
}
