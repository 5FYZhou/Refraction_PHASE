namespace Refraction.Logic.Actor
{
    /// <summary>刷新模式：进场景就重置，或只认存档与死亡复活</summary>
    public enum EnemyRefreshMode
    {
        /// <summary>每次进场景都满血复活，等于没有跨场景记忆</summary>
        OnEnterScene = 0,

        /// <summary>打倒后跨场景保留，只在玩家存档 / 死亡复活时重置</summary>
        OnRespawn = 1,
    }
}
