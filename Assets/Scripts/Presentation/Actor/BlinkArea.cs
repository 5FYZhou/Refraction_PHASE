using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>长方形瞬移可行区：世界坐标固定，内缩身体半径后夹点</summary>
    /// <remarks>区间在装配时定死，之后不跟着 Boss 漂移，连闪几次也出不去</remarks>
    public sealed class BlinkArea : IBlinkArea
    {
        private readonly Vector2 _center;
        private readonly Vector2 _half;
        private readonly float _margin;

        public BlinkArea(Rect worldRect, float margin)
        {
            _margin = margin;
            _center = worldRect.center;
            _half = worldRect.size * 0.5f;
        }

        public Vector2 Clamp(Vector2 point)
        {
            return new Vector2(
                ClampAxis(point.x, _center.x, _half.x),
                ClampAxis(point.y, _center.y, _half.y));
        }

        private float ClampAxis(float value, float center, float half)
        {
            if (half <= 0f) return value;

            float limit = half - _margin;

            if (limit <= 0f) return center;

            return Mathf.Clamp(value, center - limit, center + limit);
        }
    }
}
