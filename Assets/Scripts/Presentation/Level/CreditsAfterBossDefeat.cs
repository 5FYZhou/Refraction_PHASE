using Refraction.Data;
using Refraction.Presentation.Actor;
using Refraction.Presentation.UI;
using UnityEngine;

namespace Refraction.Presentation.Level
{
    /// <summary>Level 12 收尾：Flylz 被击败、死亡闪白亮满之后接上“制作人员”滚动字幕</summary>
    /// <remarks>不改 Boss 本身：闪白与爆炸的时长都从同一份 FlylzConfig 里读。闪白起手在死亡当帧，
    /// 爆炸按 flashDelay 排在闪白刚亮的那一刻、并且是在物理帧里判定的——所以接管要等闪白亮满
    /// 再加 enterDelay，否则时间被冻住（timeScale = 0）就再也轮不到爆炸。
    /// 接管时字幕的黑场藏在白幕后头，保持段与淡出沿用闪白自己的时长，中间不会漏出游戏画面。只触发一次。</remarks>
    public sealed class CreditsAfterBossDefeat : MonoBehaviour, ISceneRoot, IRenderTicked
    {
        [Tooltip("Boss 参数资产：只用来读死亡闪白与爆炸的时长，留空按 1.1 秒兜底")]
        [SerializeField]
        private FlylzConfig config;

        [Tooltip("闪白亮满之后再等多久才接管（秒，不受 timeScale 影响）：留够时间让死亡爆炸在物理帧里触发出来")]
        [Min(0f)]
        [SerializeField]
        private float enterDelay = 0.3f;

        private FlylzController _boss;
        private GameRoot _root;
        private float _deadAt = -1f;
        private bool _played;

        public int Order => SceneOrder.World;

        private void Start()
        {
            _root = GameRoot.Instance;
            _root?.RegisterSceneRoot(this);
        }

        private void OnDestroy()
        {
            if (_root != null) _root.UnregisterSceneRoot(this);
        }

        public void Attach()
        {
            _boss = FindObjectOfType<FlylzController>(true);
        }

        public void RenderTick(float deltaTime)
        {
            if (_played || _boss == null || !_boss.IsDead) return;

            if (_deadAt < 0f) _deadAt = Time.unscaledTime;

            if (Time.unscaledTime - _deadAt < EnterTime()) return;

            _played = true;

            GameRoot root = GameRoot.Instance;

            if (root == null) return;

            root.UIMgr.ShowPanel<CreditsPanel>(panel =>
                panel.Play(true, HoldTime(), FadeOutTime()));
        }

        /// <summary>接管时刻：闪白亮满（延迟 + 淡入）再往后让 enterDelay，爆炸才有物理帧可用</summary>
        private float EnterTime()
        {
            if (config == null) return 0.75f + 0.35f;

            return config.flashDelay + config.flashFadeIn + Mathf.Max(0f, enterDelay);
        }

        private float HoldTime() => config != null ? config.flashHold : 0.4f;

        private float FadeOutTime() => config != null ? config.flashFadeOut : 0.35f;
    }
}
