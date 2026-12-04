using System.Collections;
using Refraction.Data;
using Refraction.Logic.Events;
using Refraction.Logic.Level;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Refraction.Presentation.UI
{
    /// <summary>“制作人员”黑场滚动字幕：主界面按钮与 Level 12 击败 Flylz 后的闪白收尾共用同一块面板</summary>
    /// <remarks>全流程走 unscaled 时间：从关卡进入时会把游戏冻结。从关卡进入播完（或 Esc 跳过）淡成纯黑后加载主界面；
    /// 从主界面进入只做黑场淡入淡出，结束时还原主界面 BGM。</remarks>
    public sealed class CreditsPanel : BasePanel
    {
        private const string MenuSceneName = SceneName.Begin;

        [Header("结构")]
        [Tooltip("遮罩区：上下界之间的那条缝，字幕在它里面滚动")]
        [SerializeField] private RectTransform viewport;

        [Tooltip("滚动内容根：LOGO 与字幕都挂在它下面")]
        [SerializeField] private RectTransform content;

        [Tooltip("LOGO 占位（后续换成美术素材的 Image）")]
        [SerializeField] private RectTransform logoSlot;

        [Tooltip("上界：跟着字幕一起滚的第一块装饰线")]
        [SerializeField] private RectTransform borderTop;

        [Tooltip("下界：跟着字幕一起滚的最后一块装饰线")]
        [SerializeField] private RectTransform borderBottom;

        [Tooltip("字幕正文，留白就是空行")]
        [SerializeField] private TMP_Text rollText;

        [Tooltip("收尾句（摆在下界下面），字号比正文小一号")]
        [SerializeField] private TMP_Text footerText;

        [Tooltip("滚动内容的 CanvasGroup：开场让上界在屏幕中央渐显")]
        [SerializeField] private CanvasGroup contentGroup;

        [Tooltip("整块面板的 CanvasGroup：主界面淡入淡出用")]
        [SerializeField] private CanvasGroup selfGroup;

        [Tooltip("黑场上的内容（遮罩区 + 上下界）的 CanvasGroup：关卡里结尾淡到纯黑用")]
        [SerializeField] private CanvasGroup stageGroup;

        [Tooltip("闪白衔接用的纯白全屏图：从白淡到黑")]
        [SerializeField] private Graphic whiteVeil;

        [Header("排版")]
        [Tooltip("LOGO 占位高度（参考分辨率像素）")]
        [SerializeField] private float logoHeight = 200f;

        [Tooltip("块与块之间的留白（参考分辨率像素）：上界 / LOGO / 字幕 / 下界 之间")]
        [SerializeField] private float blockGap = 44f;

        [Tooltip("字幕正文宽度（参考分辨率像素）：超出遮罩区宽度时自动收窄")]
        [SerializeField] private float textWidth = 1200f;

        [Tooltip("下界之后多留的白（参考分辨率像素）")]
        [SerializeField] private float bottomPad = 60f;

        [Header("时间（秒，均不受 timeScale 影响）")]
        [Tooltip("滚动速度（参考分辨率像素/秒）")]
        [Min(1f)]
        [SerializeField] private float scrollSpeed = 110f;

        [Tooltip("开场：上界停在屏幕正中渐显的时长（秒）")]
        [Min(0f)]
        [SerializeField] private float introFade = 0.6f;

        [Tooltip("渐显完成之后、字幕开始滚动之前的停顿")]
        [Min(0f)]
        [SerializeField] private float leadIn = 0.6f;

        [Tooltip("最后一行字幕走到屏幕中央之后，整块内容边滚边淡掉——这是淡掉用的时长")]
        [Min(0f)]
        [SerializeField] private float contentFadeOut = 1.5f;

        [Tooltip("内容完全淡掉之后、退出黑场之前停留的时长")]
        [Min(0f)]
        [SerializeField] private float endHold = 0.2f;

        [Tooltip("结尾淡出时长：关卡里淡到纯黑，主界面里淡回菜单")]
        [Min(0f)]
        [SerializeField] private float fadeOut = 0.8f;

        [Tooltip("从闪白接入时，白幕淡成黑场的时长（与 Boss 闪白的淡出衔接）")]
        [Min(0f)]
        [SerializeField] private float whiteFade = 0.35f;

        [Tooltip("从主界面接入时，菜单淡成黑场的时长")]
        [Min(0f)]
        [SerializeField] private float menuFadeIn = 0.35f;

        public override E_UILayer Layer => E_UILayer.System;

        public override bool CanBeHideByKey => true;

        public override bool LiveWithScene => false;

        private Coroutine _roll;
        private bool _fromLevel;
        private bool _frozen;
        private bool _closing;
        private float _whiteHold;
        private float _whiteFade;

        /// <summary>最后一行字幕（有收尾句就是收尾句）的中心在内容坐标里的位置：滚到屏幕中央就开始淡出</summary>
        private float _lastTextCenterY;

        /// <summary>fromWhite = 从 Boss 死亡闪白接入：白幕压在黑场上再淡掉，避免看到闪白后面那一帧游戏画面</summary>
        /// <remarks>whiteHold / whiteFade 由调用方按那一次闪白的保持与淡出时长给，白幕才能把闪白整段接过来；给 0 用面板自己的配置。</remarks>
        public void Play(bool fromWhite, float whiteHold = 0f, float whiteFade = 0f)
        {
            if (root == null) root = GameRoot.Instance;
            if (root == null) return;

            StopRoll();

            _closing = false;
            _fromLevel = root.LevelId > 0;
            _whiteHold = whiteHold;
            _whiteFade = whiteFade;

            Layout();

            // 关卡里整块黑场直接压满（白幕负责衔接），主界面从透明淡上来
            selfGroup.alpha = fromWhite ? 1f : 0f;
            stageGroup.alpha = 1f;
            SetVeilAlpha(fromWhite ? 1f : 0f);

            // 内容先藏起来，等黑场/白幕就位再由上界渐显接上
            if (contentGroup != null) contentGroup.alpha = introFade > 0f ? 0f : 1f;

            if (_fromLevel && !_frozen)
            {
                _frozen = true;
                root.Pause?.PushFreeze(this);

                // 时间冻住之后没人再去关「走路」这类循环音效，这里主动掐掉，免得字幕期间一直响
                root.Audio?.SetLoopSfx(AudioId.None, false);
            }

            root.Audio?.EnqueueBgm(AudioId.BgmScene3, resumeFromLastTime: false);

            _roll = StartCoroutine(CoRoll(fromWhite));
        }

        /// <summary>Esc 走 UIMgr 的顶层关闭：这里统一收场，避免出现「字幕没了、游戏还冻着」</summary>
        public override void HideMe()
        {
            base.HideMe();

            if (!_closing) Finish();
        }

        /// <summary>冻结期间玩家的渲染帧照跑，会不停把「走路」这类循环音重新开起来，每帧收一次尾</summary>
        private void LateUpdate()
        {
            if (!_frozen) return;

            root?.Audio?.SetLoopSfx(AudioId.None, false);
        }

        protected override void OnDestroy()
        {
            StopRoll();
            Unfreeze();

            base.OnDestroy();
        }

        /// <summary>按当前文本重算正文高度：以后加名字、改行数都不用再动预制体</summary>
        private void Layout()
        {
            if (viewport == null || content == null || rollText == null) return;

            Canvas.ForceUpdateCanvases();

            float viewWidth = viewport.rect.width > 1f ? viewport.rect.width : 1920f;
            float width = Mathf.Min(textWidth, viewWidth);

            RectTransform textRect = rollText.rectTransform;
            textRect.pivot = new Vector2(0.5f, 1f);
            textRect.sizeDelta = new Vector2(width, textRect.sizeDelta.y);

            float textHeight = rollText.GetPreferredValues(rollText.text, width, 0f).y;

            textRect.sizeDelta = new Vector2(width, textHeight);

            float topHeight = borderTop != null ? Mathf.Max(0f, borderTop.sizeDelta.y) : 0f;
            float bottomHeight = borderBottom != null ? Mathf.Max(0f, borderBottom.sizeDelta.y) : 0f;

            // 上界 → LOGO → 字幕 → 下界 → 收尾句：整块一起滚，所以都按顶边依次往下摆
            float cursor = 0f;

            if (borderTop != null)
            {
                PlaceBand(borderTop, cursor, topHeight);
                cursor += topHeight + blockGap;
            }

            if (logoSlot != null)
            {
                float slotWidth = logoSlot.sizeDelta.x > 1f ? logoSlot.sizeDelta.x : 640f;
                float slotHeight = LogoHeight(slotWidth);

                logoSlot.pivot = new Vector2(0.5f, 1f);
                logoSlot.sizeDelta = new Vector2(slotWidth, slotHeight);
                logoSlot.anchoredPosition = new Vector2(0f, -cursor);
                cursor += slotHeight + blockGap;
            }

            float textTop = cursor;

            textRect.anchoredPosition = new Vector2(0f, -cursor);
            cursor += textHeight + blockGap;

            // 没有收尾句时，最后一行就是正文末行
            _lastTextCenterY = textTop + textHeight * 0.5f;

            if (borderBottom != null)
            {
                PlaceBand(borderBottom, cursor, bottomHeight);
                cursor += bottomHeight + blockGap;
            }

            if (footerText != null)
            {
                RectTransform footerRect = footerText.rectTransform;
                footerRect.pivot = new Vector2(0.5f, 1f);
                footerRect.sizeDelta = new Vector2(width, footerRect.sizeDelta.y);

                float footerHeight = footerText.GetPreferredValues(footerText.text, width, 0f).y;

                footerRect.sizeDelta = new Vector2(width, footerHeight);
                footerRect.anchoredPosition = new Vector2(0f, -cursor);

                _lastTextCenterY = cursor + footerHeight * 0.5f;
                cursor += footerHeight;
            }

            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(width, cursor + bottomPad);

            // 开场姿态：上界停在屏幕正中，渐显之后再一起滚
            content.anchoredPosition = new Vector2(0f, StartY());
        }

        /// <summary>开场时内容的位置：让上界正好落在屏幕垂直中央（没有上界就退化成整块在屏幕中央）</summary>
        private float StartY()
        {
            float viewHeight = viewport.rect.height > 1f ? viewport.rect.height : 1080f;
            float bandHeight = borderTop != null ? Mathf.Max(0f, borderTop.sizeDelta.y) : 0f;

            return bandHeight * 0.5f - viewHeight * 0.5f;
        }

        /// <summary>以块顶边为基准摆放：pivot 取中心，镜像翻转也不会让装饰线跑到别处</summary>
        private static void PlaceBand(RectTransform band, float top, float height)
        {
            band.anchorMin = new Vector2(0.5f, 1f);
            band.anchorMax = new Vector2(0.5f, 1f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = new Vector2(0f, -(top + height * 0.5f));
        }

        /// <summary>LOGO 占位高度：槽位里已经换成美术图就按图的比例算，还没图时用配置里的高度</summary>
        private float LogoHeight(float slotWidth)
        {
            Image image = logoSlot != null ? logoSlot.GetComponentInChildren<Image>(true) : null;

            if (image != null && image.sprite != null)
            {
                Rect rect = image.sprite.rect;

                if (rect.width > 1f) return slotWidth * (rect.height / rect.width);
            }

            return logoHeight;
        }

        private IEnumerator CoRoll(bool fromWhite)
        {
            if (fromWhite)
            {
                // 白幕已经压满：先把闪白剩下来的保持段走完，再淡到黑场，中间不露出游戏画面
                if (_whiteHold > 0f) yield return CoWait(_whiteHold);

                float fade = _whiteFade > 0f ? _whiteFade : whiteFade;

                if (fade > 0f)
                {
                    float elapsed = 0f;

                    while (elapsed < fade)
                    {
                        elapsed += Time.unscaledDeltaTime;

                        SetVeilAlpha(1f - Mathf.Clamp01(elapsed / fade));

                        yield return null;
                    }
                }

                SetVeilAlpha(0f);
            }
            else if (menuFadeIn > 0f)
            {
                float elapsed = 0f;

                while (elapsed < menuFadeIn)
                {
                    elapsed += Time.unscaledDeltaTime;

                    selfGroup.alpha = Mathf.Clamp01(elapsed / menuFadeIn);

                    yield return null;
                }
            }

            selfGroup.alpha = 1f;

            // 开场：上界停在屏幕正中渐显，不从上界外面慢慢滚进来
            float from = StartY();

            content.anchoredPosition = new Vector2(0f, from);

            if (introFade > 0f)
            {
                if (contentGroup != null) contentGroup.alpha = 0f;

                float elapsed = 0f;

                while (elapsed < introFade)
                {
                    elapsed += Time.unscaledDeltaTime;

                    if (contentGroup != null) contentGroup.alpha = Mathf.Clamp01(elapsed / introFade);

                    yield return null;
                }

                if (contentGroup != null) contentGroup.alpha = 1f;
            }

            if (leadIn > 0f) yield return CoWait(leadIn);

            float viewHeight = viewport.rect.height > 1f ? viewport.rect.height : 1080f;

            // 最后一行字幕走到屏幕中央时开始淡出：位置换算是「内容坐标 c 在屏幕上的 y = 半屏高 + ay - c」
            float fadeStartY = _lastTextCenterY - viewHeight * 0.5f;

            float to = content.rect.height;

            float distance = to - from;
            float duration = distance / Mathf.Max(1f, scrollSpeed);
            float scrolled = 0f;
            float faded = -1f;

            while (scrolled < duration)
            {
                scrolled += Time.unscaledDeltaTime;

                float t = duration > 0f ? Mathf.Clamp01(scrolled / duration) : 1f;
                float y = Mathf.Lerp(from, to, t);

                content.anchoredPosition = new Vector2(0f, y);

                if (faded < 0f && y >= fadeStartY) faded = 0f;

                // 边滚边淡：完全淡掉就收滚，黑场留白交给下面的收场
                if (faded >= 0f && contentFadeOut > 0f)
                {
                    faded += Time.unscaledDeltaTime;

                    SetContentAlpha(1f - Mathf.Clamp01(faded / contentFadeOut));

                    if (faded >= contentFadeOut) break;
                }

                yield return null;
            }

            // 滚动先走完（或中途没赶上阈值）时，把剩下的渐隐补完：按剩余不透明度折算时长，淡出速率不变
            if (contentGroup != null && contentGroup.alpha > 0.001f)
            {
                float rest = contentFadeOut * contentGroup.alpha;

                yield return CoFade(contentGroup, contentGroup.alpha, 0f, Mathf.Max(0f, rest));
            }

            if (endHold > 0f) yield return CoWait(endHold);

            _roll = null;

            if (fadeOut > 0f)
            {
                if (_fromLevel)
                {
                    yield return CoFade(stageGroup, 1f, 0f, fadeOut);
                }
                else
                {
                    yield return CoFade(selfGroup, 1f, 0f, fadeOut);
                }
            }

            Finish();
        }

        /// <summary>收场：关卡里盖黑幕回主界面，主界面里还原本来的菜单 BGM</summary>
        private void Finish()
        {
            if (_closing) return;

            _closing = true;

            StopRoll();
            Unfreeze();

            if (root == null) return;

            if (!_fromLevel)
            {
                root.Audio?.EnqueueBgm(AudioId.BgmMenu);
                root.UIMgr?.HidePanel<CreditsPanel>();
                return;
            }

            // 跳过时面板可能已经先被关掉，靠这层黑幕挡住「回到游戏画面」的那一帧
            root.UIMgr?.Transition?.Cover();

            EventBus<RequestLoadScene>.Publish(new RequestLoadScene(MenuSceneName));

            root.StartCoroutine(CoHideAfterSceneLoad(MenuSceneName));
        }

        /// <summary>面板跨场景常驻：等主界面装配完再关掉，转场淡出时才露出菜单</summary>
        private IEnumerator CoHideAfterSceneLoad(string sceneName)
        {
            yield return null;

            while (SceneManager.GetActiveScene().name == sceneName)
            {
                yield return null;
            }

            yield return null;

            root?.UIMgr?.HidePanel<CreditsPanel>();
        }

        private IEnumerator CoFade(CanvasGroup group, float from, float to, float time)
        {
            if (group == null) yield break;

            float elapsed = 0f;

            while (elapsed < time)
            {
                elapsed += Time.unscaledDeltaTime;

                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / time));

                yield return null;
            }

            group.alpha = to;
        }

        private IEnumerator CoWait(float time)
        {
            float elapsed = 0f;

            while (elapsed < time)
            {
                elapsed += Time.unscaledDeltaTime;

                yield return null;
            }
        }

        private void SetVeilAlpha(float alpha)
        {
            if (whiteVeil == null) return;

            Color color = whiteVeil.color;

            color.a = Mathf.Clamp01(alpha);

            whiteVeil.color = color;
            whiteVeil.raycastTarget = color.a > 0.001f;
        }

        private void SetContentAlpha(float alpha)
        {
            if (contentGroup == null) return;

            contentGroup.alpha = Mathf.Clamp01(alpha);
        }

        private void StopRoll()
        {
            if (_roll == null) return;

            StopCoroutine(_roll);
            _roll = null;
        }

        private void Unfreeze()
        {
            if (!_frozen) return;

            _frozen = false;

            root?.Pause?.PopFreeze(this);
        }
    }
}
