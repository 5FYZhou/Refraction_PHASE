using System.Collections.Generic;
using NUnit.Framework;
using Refraction.Data;
using Refraction.Presentation.CameraRig;
using UnityEngine;

namespace Refraction.Tests
{
    /// <summary>选块：重叠取优先级、新块要够深、切块走滞回、缝隙回退、凹形缺口不算进块</summary>
    public sealed class 相机选块Test
    {
        private readonly List<GameObject> _objects = new();
        private CameraConfig _config;

        [SetUp]
        public void 建立()
        {
            _config = ScriptableObject.CreateInstance<CameraConfig>();
            _config.hysteresisFrames = 1;
            _config.minEnterDepth = 0f;
        }

        [TearDown]
        public void 清理()
        {
            for (int i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void 块内_返回该块()
        {
            CameraBound a = 造块("A", 矩形(2f, 2f), Vector2.zero, 1);
            CameraBoundSelector selector = new(new[] { a });

            Assert.AreSame(a, selector.Select(Vector2.zero, _config), "点在块内就该选这块");
        }

        [Test]
        public void 没有任何块_返回空()
        {
            CameraBoundSelector selector = new(new CameraBound[0]);

            Assert.IsNull(selector.Select(Vector2.zero, _config), "没块就是缝隙，交给手摆 vcam 兜底");
        }

        [Test]
        public void 缝隙_连续滞回帧后返回空()
        {
            CameraBound a = 造块("A", 矩形(1f, 1f), Vector2.zero, 1);
            CameraBoundSelector selector = new(new[] { a });
            _config.hysteresisFrames = 2;

            Assert.AreSame(a, selector.Select(Vector2.zero, _config), "首帧在块内直接认领当前块");
            Assert.AreSame(a, selector.Select(new Vector2(5f, 5f), _config), "第一帧还没确认出块，先保持原块");
            Assert.IsNull(selector.Select(new Vector2(5f, 5f), _config), "连续两帧都没块才回退到手摆 vcam");
        }

        [Test]
        public void 重叠_优先级高的胜出()
        {
            CameraBound a = 造块("A", 矩形(2f, 2f), Vector2.zero, 1);
            CameraBound b = 造块("B", 矩形(2f, 2f), new Vector2(1f, 0f), 5);
            CameraBoundSelector selector = new(new[] { a, b });

            Assert.AreSame(b, selector.Select(new Vector2(1f, 0f), _config), "两块都包含时选优先级高的");
        }

        [Test]
        public void 新块深度不足_保持原块()
        {
            CameraBound a = 造块("A", 矩形(4f, 4f), Vector2.zero, 1);
            CameraBound b = 造块("B", 矩形(2f, 2f), new Vector2(5f, 0f), 5);
            CameraBoundSelector selector = new(new[] { a, b });
            _config.minEnterDepth = 0.5f;

            Assert.AreSame(a, selector.Select(new Vector2(3.1f, 0f), _config), "只贴着新块边界不算进入");
            Assert.AreSame(b, selector.Select(new Vector2(3.8f, 0f), _config), "进入够深且优先级更高就切过去");
        }

        [Test]
        public void 切换_要连续滞回帧才生效()
        {
            CameraBound a = 造块("A", 矩形(5f, 5f), Vector2.zero, 1);
            CameraBound b = 造块("B", 矩形(3f, 3f), new Vector2(6f, 0f), 2);
            CameraBoundSelector selector = new(new[] { a, b });
            _config.hysteresisFrames = 3;

            Assert.AreSame(a, selector.Select(Vector2.zero, _config), "首帧在 A 内直接认领 A");
            Vector2 point = new(4f, 0f);
            Assert.AreSame(a, selector.Select(point, _config), "第一帧不切");
            Assert.AreSame(a, selector.Select(point, _config), "第二帧不切");
            Assert.AreSame(b, selector.Select(point, _config), "连续三帧指向同一块才切");
        }

        [Test]
        public void 凹块_缺口位置不算命中()
        {
            Vector2[] lShape =
            {
                new(-2f, -2f), new(2f, -2f), new(2f, 0f),
                new(0f, 0f), new(0f, 2f), new(-2f, 2f),
            };
            CameraBound a = 造块("L", lShape, Vector2.zero, 1);
            CameraBoundSelector selector = new(new[] { a });

            Assert.IsNull(selector.Select(new Vector2(1f, 1f), _config), "外接矩形内但凹口里，不算进块");
            Assert.AreSame(a, selector.Select(new Vector2(-1f, 1f), _config), "竖条那半边才算进块");
        }

        private CameraBound 造块(string name, Vector2[] points, Vector2 pos, int priority)
        {
            GameObject go = new(name);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            PolygonCollider2D collider = go.AddComponent<PolygonCollider2D>();
            collider.points = points;
            collider.isTrigger = true;

            CameraBound bound = go.AddComponent<CameraBound>();
            bound.Priority = priority;
            bound.Shape = collider;

            Physics2D.SyncTransforms();
            _objects.Add(go);
            return bound;
        }

        private static Vector2[] 矩形(float halfWidth, float halfHeight) => new[]
        {
            new Vector2(-halfWidth, -halfHeight),
            new Vector2(halfWidth, -halfHeight),
            new Vector2(halfWidth, halfHeight),
            new Vector2(-halfWidth, halfHeight),
        };
    }
}
