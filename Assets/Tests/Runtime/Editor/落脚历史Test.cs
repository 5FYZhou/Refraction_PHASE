using System.Collections.Generic;
using NUnit.Framework;
using Refraction.Presentation;
using UnityEngine;

namespace Refraction.Tests
{
    public sealed class 落脚历史Test
    {
        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void 清理()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            }

            _spawned.Clear();
        }

        private Collider2D 造地面(string name)
        {
            GameObject go = new(name);
            go.AddComponent<BoxCollider2D>();
            _spawned.Add(go);

            return go.GetComponent<Collider2D>();
        }

        [Test]
        public void 超过容量_挤掉最旧的地面()
        {
            GroundHistory history = new();
            Collider2D oldest = 造地面("A");

            history.Push(Vector2.zero, oldest);

            for (int i = 1; i <= GroundHistory.Capacity; i++)
            {
                history.Push(new Vector2(i, 0f), 造地面("G" + i));
            }

            Assert.AreEqual(GroundHistory.Capacity, history.Count, "满 8 块之后不再增长，只覆盖最旧的一格");

            bool keepsOldest = false;

            for (int i = 0; i < history.Count; i++)
            {
                history.TryGet(i, out _, out Collider2D ground);

                if (ReferenceEquals(ground, oldest)) keepsOldest = true;
            }

            Assert.IsFalse(keepsOldest, "最早那块已经被最新一块挤出缓冲");
        }

        [Test]
        public void 同一条地面_只刷新落点不占新槽()
        {
            GroundHistory history = new();
            Collider2D ground = 造地面("A");

            history.Push(new Vector2(1f, 0f), ground);
            history.Push(new Vector2(2f, 0f), ground);

            Assert.AreEqual(1, history.Count, "原地踩同一条地面不该越记越多");

            history.TryGet(0, out Vector2 pivot, out _);

            Assert.AreEqual(2f, pivot.x, 0.0001f, "落点刷成最后一次踩到的位置");
        }

        [Test]
        public void 读取_从新到旧排序()
        {
            GroundHistory history = new();

            history.Push(new Vector2(1f, 0f), 造地面("A"));
            history.Push(new Vector2(2f, 0f), 造地面("B"));
            history.Push(new Vector2(3f, 0f), 造地面("C"));

            history.TryGet(0, out Vector2 newest, out _);
            history.TryGet(2, out Vector2 oldest, out _);

            Assert.AreEqual(3f, newest.x, 0.0001f, "index 0 是最近踩的那块");
            Assert.AreEqual(1f, oldest.x, 0.0001f, "index 越大越旧");
        }

        [Test]
        public void 越界取_返回false()
        {
            GroundHistory history = new();

            history.Push(Vector2.zero, 造地面("A"));

            Assert.IsFalse(history.TryGet(-1, out _, out _), "负下标没有意义");
            Assert.IsFalse(history.TryGet(1, out _, out _), "超出已记录数量就取不到");
            Assert.IsTrue(history.TryGet(0, out _, out _), "记录里的第一条永远可读");
        }
    }
}
