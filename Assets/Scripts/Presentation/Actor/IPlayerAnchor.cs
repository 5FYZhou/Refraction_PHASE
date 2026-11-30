using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>常驻系统眼里的玩家：只给转场钉镜头与地图面板用</summary>
    public interface IPlayerAnchor
    {
        bool IsTransiting { get; }

        bool MapOpen { get; }

        Transform Transform { get; }
    }
}
