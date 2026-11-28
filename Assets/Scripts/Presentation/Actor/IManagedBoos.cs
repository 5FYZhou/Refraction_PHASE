using Refraction.Logic.Actor;

namespace Refraction.Presentation.Actor
{
    /// <summary>Boss 运行时契约：战斗根自己持有并驱动，不经过 EnemyMgr 登记</summary>
    /// <remarks>不进 EnemyMgr 就等于不进全体刷新与敌人列表：复位只能靠 Active(false) 再 Active(true)，别在别处补</remarks>
    public interface IManagedBoos
    {
        bool IsDead { get; }

        /// <summary>开 = 复位到出生状态再显形，关 = 收起；重打也走这里，别另开复位入口</summary>
        void Active(bool on);

        /// <summary>每物理帧推进；未装配、已死或隐藏时由实现自己短路</summary>
        void ManagedTick(float deltaTime);
    }
}
