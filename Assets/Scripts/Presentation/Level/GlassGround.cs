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

        public bool TryGetMirrorNormal(Collider2D surface, Vector2 point, Vector2 velocity, out Vector2 normal)
        {
            Collider2D body = surface != null ? surface : GetComponent<Collider2D>();

            if (body == null)
            {
                normal = transform.up;
                return true;
            }

            Vector2 delta = point - body.ClosestPoint(point);

            if (delta.sqrMagnitude > 1e-6f)
            {
                normal = delta.normalized;
                return true;
            }

            // 已经陷进体内：最近点退化成自身，改按离哪个面近取法线
            if (body is BoxCollider2D box)
            {
                Vector2 local = (Vector2)box.transform.InverseTransformPoint(point) - box.offset;
                Vector2 half = box.size * 0.5f;

                float dx = Mathf.Abs(local.x) / Mathf.Max(half.x, 1e-4f);
                float dy = Mathf.Abs(local.y) / Mathf.Max(half.y, 1e-4f);

                Vector2 axis = dx >= dy
                    ? new Vector2(Mathf.Sign(local.x), 0f)
                    : new Vector2(0f, Mathf.Sign(local.y));

                normal = box.transform.TransformDirection(axis).normalized;
                return true;
            }

            normal = velocity.sqrMagnitude > 1e-6f ? -velocity.normalized : transform.up;

            return true;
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
