using System.Collections.Generic;
using Refraction.Foundation;
using Refraction.Logic.Level;
using Refraction.Presentation.Level;
using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>把子物体统一补成可探测地面：场景只管摆位置和缩放，Layer 与碰撞框由这里补</summary>
    public class GroundIniter : MonoBehaviour, IReverse, IReverseFade
    {
        /// <summary>地面层级，与 TagManager 第 7 项 Ground 对应，索引 6</summary>
        private const int GroundLayer = 6;

        private readonly List<SpriteRenderer> _sprites = new();

        private readonly List<Color> _designColors = new();

        private WorldPolarity _world = WorldPolarity.White;
        private float _fade = 1f;

        private void Awake()
        {
            Capture();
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

        public void Init()
        {
            // true = 未激活的子物体也要算，否则隐藏的地面踩不到
            Transform[] children = GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child == transform) continue;

                child.gameObject.layer = GroundLayer;
                EnsureCollider(child.gameObject);

                if (child.TryGetComponent(out SpriteRenderer sprite)) sprite.sortingOrder = -5;
            }

            Refresh();
        }

        private void Capture()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);

            _sprites.Clear();
            _designColors.Clear();

            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];

                if (child != transform && child.TryGetComponent(out SpriteRenderer sprite))
                {
                    _sprites.Add(sprite);
                    _designColors.Add(sprite.color);
                }
            }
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
            bool black = _world == WorldPolarity.Black;

            for (int i = 0; i < _sprites.Count; i++)
            {
                SpriteRenderer sprite = _sprites[i];
                if (sprite == null) continue;

                Color design = _designColors[i];

                // 只反 rgb，透明度留设计值 × 反向演出的淡入进度
                Color color = ColorInvert.Of(design, black);
                color.a = design.a * _fade;

                sprite.color = color;
            }
        }

        /// <summary>已有 BoxCollider2D 就原样保留：那是关卡手调的，覆盖会把地形改掉</summary>
        private static void EnsureCollider(GameObject target)
        {
            if (target.TryGetComponent(out BoxCollider2D _)) return;

            BoxCollider2D box = target.AddComponent<BoxCollider2D>();

            // 新建的框是 1×1，按精灵实际尺寸补齐，否则非 1×1 的精灵会踩空或陷进地面
            if (target.TryGetComponent(out SpriteRenderer spriteRenderer)
                && spriteRenderer.sprite != null)
            {
                Bounds bounds = spriteRenderer.sprite.bounds;
                box.size = bounds.size;
                box.offset = bounds.center;
            }
        }
    }
}
