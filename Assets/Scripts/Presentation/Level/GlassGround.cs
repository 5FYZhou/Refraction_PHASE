using Refraction.Foundation;
using Refraction.Logic.Level;
using Refraction.Presentation.Combat;
using UnityEngine;

namespace Refraction.Presentation.Level
{
    /// <summary>玻璃地面：子弹撞上按镜面反射、不吃子弹；自身是能踩的实体地面，随世界极性反色</summary>
    /// <remarks>反射面就是碰撞体表面：撞侧面原路弹回，斜下撞上面朝斜上飞；预制体旋转后法线跟着碰撞体走</remarks>
    public sealed class GlassGround : MonoBehaviour, IBulletMirror, IReverse, IReverseFade
    {
        /// <summary>地面层级，与 TagManager 第 7 项 Ground 对应，索引 6</summary>
        private const int GroundLayer = 6;

        private SpriteRenderer _sprite;
        private Color _designColor = Color.white;
        private WorldPolarity _world = WorldPolarity.White;
        private float _fade = 1f;

        public bool TryGetMirrorNormal(
    Collider2D surface,
    Vector2 previousPosition,
    Vector2 currentPosition,
    Vector2 velocity,
    float projectileRadius,
    out Vector2 normal)
        {
            Collider2D body = surface != null
                ? surface
                : GetComponent<Collider2D>();

            if (body == null)
            {
                normal = -velocity.normalized;
                return true;
            }

            if (body is BoxCollider2D box)
            {
                normal = BoxNormal(
                    box,
                    previousPosition,
                    currentPosition,
                    velocity,
                    projectileRadius);

                return normal.sqrMagnitude > 1e-6f;
            }

            // 非 BoxCollider2D 暂时采用最近点法线
            Vector2 delta = currentPosition - body.ClosestPoint(currentPosition);

            normal = delta.sqrMagnitude > 1e-6f
                ? delta.normalized
                : -velocity.normalized;

            return normal.sqrMagnitude > 1e-6f;
        }

        /// <summary>
        /// 通过运动线段与扩张后的盒子求交，确定实际入射面。
        /// 扩张量用于补偿子弹碰撞体自身尺寸。
        /// </summary>
        private static Vector2 BoxNormal(
            BoxCollider2D box,
            Vector2 previousPosition,
            Vector2 currentPosition,
            Vector2 velocity,
            float projectileRadius)
        {
            Transform t = box.transform;

            Vector2 start =
                (Vector2)t.InverseTransformPoint(previousPosition) - box.offset;

            Vector2 end =
                (Vector2)t.InverseTransformPoint(currentPosition) - box.offset;

            Vector2 delta = end - start;

            Vector2 half = box.size * 0.5f;

            // 将世界空间包围半径换算为局部空间扩张量
            Vector3 scale = t.lossyScale;

            float radiusX = projectileRadius /
                Mathf.Max(Mathf.Abs(scale.x), 1e-6f);

            float radiusY = projectileRadius /
                Mathf.Max(Mathf.Abs(scale.y), 1e-6f);

            half += new Vector2(radiusX, radiusY);

            Vector2 normal = Vector2.zero;

            float enter = 0f;
            float exit = 1f;

            float scoreX = Mathf.Abs(delta.x) / Mathf.Max(half.x, 1e-6f);
            float scoreY = Mathf.Abs(delta.y) / Mathf.Max(half.y, 1e-6f);

            bool hitX = ClipAxis(
                start.x,
                delta.x,
                -half.x,
                half.x,
                new Vector2(-1f, 0f),
                new Vector2(1f, 0f),
                scoreX,
                ref enter,
                ref exit,
                ref normal);

            bool hitY = ClipAxis(
                start.y,
                delta.y,
                -half.y,
                half.y,
                new Vector2(0f, -1f),
                new Vector2(0f, 1f),
                scoreY,
                ref enter,
                ref exit,
                ref normal);

            if (hitX && hitY && enter <= exit && enter <= 1f)
            {
                if (normal.sqrMagnitude > 1e-6f)
                {
                    return t.TransformDirection(normal).normalized;
                }
            }

            // 退化情况：起点已经位于扩张盒内部，或线段没有有效交点。
            // 优先根据上一帧位置选择最近的实际外表面。
            normal = NearestFaceNormal(start, half, delta);

            return t.TransformDirection(normal).normalized;
        }

        /// <summary>对一个坐标轴执行 slab 区间裁剪</summary>
        private static bool ClipAxis(
            float origin,
            float direction,
            float min,
            float max,
            Vector2 minNormal,
            Vector2 maxNormal,
            float score,
            ref float enter,
            ref float exit,
            ref Vector2 normal)
        {
            if (Mathf.Abs(direction) < 1e-7f)
            {
                return origin >= min && origin <= max;
            }

            float t1 = (min - origin) / direction;
            float t2 = (max - origin) / direction;

            Vector2 n1 = minNormal;
            Vector2 n2 = maxNormal;

            if (t1 > t2)
            {
                (t1, t2) = (t2, t1);
                (n1, n2) = (n2, n1);
            }

            const float epsilon = 1e-5f;

            if (t1 > enter + epsilon ||
                (Mathf.Abs(t1 - enter) <= epsilon &&
                 score > 0f &&
                 (normal.sqrMagnitude < 1e-6f)))
            {
                enter = t1;
                normal = n1;
            }

            exit = Mathf.Min(exit, t2);

            return enter <= exit;
        }

        /// <summary>退化情况：选择距离上一帧位置最近的外表面</summary>
        private static Vector2 NearestFaceNormal(
            Vector2 point,
            Vector2 half,
            Vector2 direction)
        {
            float left = Mathf.Abs(point.x + half.x);
            float right = Mathf.Abs(half.x - point.x);
            float bottom = Mathf.Abs(point.y + half.y);
            float top = Mathf.Abs(half.y - point.y);

            Vector2 best = Vector2.zero;
            float minDistance = float.PositiveInfinity;

            CheckFace(Vector2.left, left, direction, ref best, ref minDistance);
            CheckFace(Vector2.right, right, direction, ref best, ref minDistance);
            CheckFace(Vector2.down, bottom, direction, ref best, ref minDistance);
            CheckFace(Vector2.up, top, direction, ref best, ref minDistance);

            if (best.sqrMagnitude > 1e-6f)
                return best;

            // 最后兜底：选择归一化位移较大的轴
            float x = Mathf.Abs(direction.x) / Mathf.Max(half.x, 1e-6f);
            float y = Mathf.Abs(direction.y) / Mathf.Max(half.y, 1e-6f);

            return x > y
                ? new Vector2(-Mathf.Sign(direction.x), 0f)
                : new Vector2(0f, -Mathf.Sign(direction.y));
        }

        private static void CheckFace(
            Vector2 candidate,
            float distance,
            Vector2 direction,
            ref Vector2 best,
            ref float minDistance)
        {
            // 法线必须朝向子弹来路
            if (Vector2.Dot(candidate, direction) >= 0f)
                return;

            if (distance >= minDistance)
                return;

            minDistance = distance;
            best = candidate;
        }

        private void Awake()
        {
            Init();
        }

        private void Start()
        {
            Attach();
        }

        private void OnDestroy()
        {
            LevelRoot.Current?.UnregisterReverse(this);
            LevelRoot.Current?.UnregisterReverseFade(this);
        }

        public void Attach()
        {
            LevelRoot.Current?.RegisterReverse(this);
            LevelRoot.Current?.RegisterReverseFade(this);
        }

        public void Apply(WorldPolarity world)
        {
            _world = world;
            Refresh();
        }

        public void ApplyFade(float scale)
        {
            _fade = scale;
            Refresh();
        }

        private void Refresh()
        {
            if (_sprite == null) return;

            Color color = ColorInvert.Of(_designColor, _world == WorldPolarity.Black);
            color.a = _designColor.a * _fade;

            _sprite.color = color;
        }

        private void Init()
        {
            gameObject.layer = GroundLayer;

            _sprite = GetComponent<SpriteRenderer>();

            if (_sprite == null)
            {
                Debug.LogWarning($"[GlassGround] {name} 上没有 SpriteRenderer，反色与反转淡入都看不到。");
            }
            else
            {
                _designColor = _sprite.color;
            }

            Collider2D body = GetComponent<Collider2D>();

            if (body == null) body = AddBox();

            if (body.isTrigger)
            {
                Debug.LogWarning($"[GlassGround] {name} 的碰撞体是 Trigger，玩家踩不上去；子弹仍然照常反射。");
            }
        }

        private BoxCollider2D AddBox()
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();

            // 新建的框是 1×1，按精灵实际尺寸补齐，否则非 1×1 的精灵会踩空或陷进地面
            if (_sprite != null && _sprite.sprite != null)
            {
                Bounds bounds = _sprite.sprite.bounds;
                box.size = bounds.size;
                box.offset = bounds.center;
            }

            return box;
        }
    }
}
