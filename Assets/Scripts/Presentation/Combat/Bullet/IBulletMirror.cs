using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>
    /// 子弹镜面：根据子弹运动轨迹确定实际入射面，
    /// 返回世界空间法线。
    /// </summary>
    public interface IBulletMirror
    {
        bool TryGetMirrorNormal(
            Collider2D surface,
            Vector2 previousPosition,
            Vector2 currentPosition,
            Vector2 velocity,
            float projectileRadius,
            out Vector2 normal);
    }
}
