using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>最近踩过的地面环形缓冲：同一条地面只刷新落点，回退时从新到旧试</summary>
    public sealed class GroundHistory
    {
        public const int Capacity = 8;

        private readonly Vector2[] _pivots = new Vector2[Capacity];
        private readonly Collider2D[] _grounds = new Collider2D[Capacity];
        private int _head;
        private int _count;

        public int Count => _count;

        /// <summary>记一次落脚；地面为空直接忽略，同一条地面只刷新位置、不占新槽</summary>
        public void Push(Vector2 pivot, Collider2D ground)
        {
            if (ground == null) return;

            for (int i = 0; i < _count; i++)
            {
                int slot = Slot(i);

                if (!ReferenceEquals(_grounds[slot], ground)) continue;

                _pivots[slot] = pivot;
                return;
            }

            _head = (_head + 1) % Capacity;
            _pivots[_head] = pivot;
            _grounds[_head] = ground;

            if (_count < Capacity) _count++;
        }

        /// <summary>从新到旧取第 index 项；index 越界返回 false</summary>
        public bool TryGet(int index, out Vector2 pivot, out Collider2D ground)
        {
            pivot = default;
            ground = null;

            if (index < 0 || index >= _count) return false;

            int slot = Slot(index);

            pivot = _pivots[slot];
            ground = _grounds[slot];
            return true;
        }

        private static readonly Color NewestColor = new(0.2f, 1f, 0.45f, 1f);
        private static readonly Color OldestColor = new(0.55f, 0.65f, 0.8f, 0.35f);
        private static readonly Color ContactColor = new(0.3f, 0.9f, 1f, 0.9f);
        private static readonly Color SpanColor = new(0.35f, 0.75f, 1f, 0.4f);

        /// <summary>画出环里每个落脚点：绿色最新、越旧越淡，青线指到它记的那块地面，蓝线是回退搜索的半径</summary>
        public void DrawGizmos(float feetOffsetY, float radius)
        {
            if (!TryGet(0, out Vector2 newest, out _)) return;

            Vector2 newestFeet = new(newest.x, newest.y + feetOffsetY);
            Vector2 prev = newestFeet;

            if (radius > 0f) DrawSpan(newestFeet, radius);

            for (int i = 0; i < _count; i++)
            {
                if (!TryGet(i, out Vector2 pivot, out Collider2D ground)) continue;

                float t = _count > 1 ? i / (_count - 1f) : 0f;
                Vector2 feet = new(pivot.x, pivot.y + feetOffsetY);

                Gizmos.color = Color.Lerp(NewestColor, OldestColor, t);
                Gizmos.DrawLine(prev, feet);
                Gizmos.DrawSphere(pivot, Mathf.Lerp(0.1f, 0.05f, t));
                Gizmos.DrawWireSphere(feet, 0.05f);

                if (ground != null)
                {
                    Gizmos.color = new Color(ContactColor.r, ContactColor.g, ContactColor.b, ContactColor.a * (1f - t));
                    Gizmos.DrawLine(feet, ground.ClosestPoint(pivot));
                }

                prev = feet;
            }
        }

        private static void DrawSpan(Vector2 feet, float radius)
        {
            Gizmos.color = SpanColor;

            Vector2 left = new(feet.x - radius, feet.y);
            Vector2 right = new(feet.x + radius, feet.y);

            Gizmos.DrawLine(left, right);
            Gizmos.DrawLine(left, left + Vector2.up * 0.3f);
            Gizmos.DrawLine(right, right + Vector2.up * 0.3f);
        }

        public void Clear()
        {
            System.Array.Clear(_pivots, 0, Capacity);
            System.Array.Clear(_grounds, 0, Capacity);

            _head = 0;
            _count = 0;
        }

        private int Slot(int fromNewest) => (_head - fromNewest + Capacity) % Capacity;
    }
}
