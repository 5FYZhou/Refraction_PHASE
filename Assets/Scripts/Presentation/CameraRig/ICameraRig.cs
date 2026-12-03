using UnityEngine;

namespace Refraction.Presentation.CameraRig
{
    /// <summary>镜头门面：GameRoot 与视差背景只认它，不认具体 vcam</summary>
    /// <remarks>Position 是实际渲染用的 FinalPosition，不是跟随目标的 RawPosition</remarks>
    public interface ICameraRig
    {
        void Follow(Transform target);

        void Release();

        void SwitchBound(CameraBound bound);

        Vector3 Position { get; }
    }
}
