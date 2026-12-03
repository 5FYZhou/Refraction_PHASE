using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>世界坐标里固定的长方形可行区：瞬移落点与召唤落点共用，按身体半径内缩后夹点 / 判包含</summary>
    /// <remarks>区间在装配时定死，之后不跟着 Boss 漂移；某个轴尺寸 ≤ 0 表示那一轴不限制</remarks>
    public sealed class WorldArea : IBlinkArea
    {
        private readonly Vector2 _center;
        private readonly Vector2 _half;
        private readonly float _margin;

        public WorldArea(Rect worldRect, float margin)
        {
            _margin = margin;
            _center = worldRect.center;
            _half = worldRect.size * 0.5f;
        }

        public Vector2 Clamp(Vector2 point) => new(
            ClampAxis(point.x, _center.x, _half.x),
            ClampAxis(point.y, _center.y, _half.y));

        public bool Contains(Vector2 point) => Inside(point.x, _center.x, _half.x) && Inside(point.y, _center.y, _half.y);

        private float ClampAxis(float value, float center, float half)
        {
            if (half <= 0f) return value;

            float limit = half - _margin;

            if (limit <= 0f) return center;

            return Mathf.Clamp(value, center - limit, center + limit);
        }

        private bool Inside(float value, float center, float half)
        {
            if (half <= 0f) return true;

            return Mathf.Abs(value - center) <= Mathf.Max(0f, half - _margin);
        }
    }
}
