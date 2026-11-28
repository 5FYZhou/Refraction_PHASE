using System.Collections.Generic;
using Refraction.Logic.Actor;

namespace Refraction.Logic
{
    /// <summary>Boss 账本：记本轮游戏里哪些种类的 Boss 已经打倒，一种只记一次</summary>
    /// <remarks>跨关保留、退出播放才清；Boss 战的门票全靠它，漏记就是同一只 Boss 能反复刷</remarks>
    public sealed class BossBook
    {
        private readonly HashSet<BossType> _defeated = new();

        public bool IsDefeated(BossType type) => type != BossType.None && _defeated.Contains(type);

        public void MarkDefeated(BossType type)
        {
            if (type == BossType.None) return;

            _defeated.Add(type);
        }

        public void Clear() => _defeated.Clear();
    }
}
