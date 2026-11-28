using System.Collections.Generic;

namespace Refraction.Logic
{
    /// <summary>敌人死亡账本：记本轮游戏里哪些敌人已经打倒，跨关保留</summary>
    /// <remarks>键是「场景名 + 层级路径」，与注册顺序无关；装配时查到就当场回收，存档 / 死亡复活时整本清空</remarks>
    public sealed class EnemyBook
    {
        private readonly HashSet<string> _dead = new();

        public bool IsDead(string key) => !string.IsNullOrEmpty(key) && _dead.Contains(key);

        public void MarkDead(string key)
        {
            if (string.IsNullOrEmpty(key)) return;

            _dead.Add(key);
        }

        public void Clear() => _dead.Clear();
    }
}
