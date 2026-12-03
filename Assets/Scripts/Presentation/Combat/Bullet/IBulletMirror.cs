using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>子弹镜面：撞上时按碰撞体表面反射而不是被消耗，玻璃地面与未来的 mirror 都实现它</summary>
    /// <remarks>point / velocity 是世界空间状态，拿到的外法线交给 Vector2.Reflect</remarks>
    public interface IBulletMirror
    {
        /// <summary>取撞到那个面的外法线：侧面入射原路弹回，斜面入射按斜面翻折</summary>
        bool TryGetMirrorNormal(Collider2D surface, Vector2 point, Vector2 velocity, out Vector2 normal);
    }
}
