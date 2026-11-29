using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Refraction.Presentation.UI
{
    /// <summary>一次性爆炸闪白：延迟 → 淡入 → 保持 → 淡出 → 自关，走 unscaled 时间、不改 timeScale</summary>
    /// <remarks>建在 System 层的第一个兄弟位，切场景黑幕排在它后面压住它；raycastTarget 恒关，闪到最亮也不吃点击与 Esc。</remarks>
    public sealed class ScreenFlashMask : MonoBehaviour
    {
        /// <summary>一次闪白的形状：曲线为空或没有关键帧时按线性</summary>
        public struct FlashParams
        {
            public float delay;
            public float fadeIn;
            public AnimationCurve fadeInCurve;
            public float hold;
            public float fadeOut;
            public AnimationCurve fadeOutCurve;
            public Color color;
        }

        private Image _image;
        private Coroutine _fade;

        public static ScreenFlashMask Create(Transform parent)
        {
            GameObject go = new("ScreenFlashMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScreenFlashMask));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            ScreenFlashMask mask = go.GetComponent<ScreenFlashMask>();
            mask.Init();
            return mask;
        }

        private void Init()
        {
            _image = GetComponent<Image>();
            _image.raycastTarget = false;

            SetColor(Color.white, 0f);
        }

        /// <summary>播一次：正在播时不重入，避免同一场死亡被叠加触发</summary>
        public void Play(in FlashParams p)
        {
            if (_fade != null) return;

            _fade = StartCoroutine(CoPlay(p));
        }

        private IEnumerator CoPlay(FlashParams p)
        {
            SetColor(p.color, 0f);

            if (p.delay > 0f) yield return CoWait(p.delay);

            yield return CoRamp(p.color, p.fadeIn, p.fadeInCurve, 0f, 1f);

            SetColor(p.color, 1f);

            if (p.hold > 0f) yield return CoWait(p.hold);

            yield return CoRamp(p.color, p.fadeOut, p.fadeOutCurve, 1f, 0f);

            SetColor(p.color, 0f);

            _fade = null;
        }

        private IEnumerator CoRamp(Color color, float time, AnimationCurve curve, float from, float to)
        {
            float elapsed = 0f;

            while (elapsed < time)
            {
                elapsed += Time.unscaledDeltaTime;

                float t = time > 0f ? Mathf.Clamp01(elapsed / time) : 1f;

                SetColor(color, Mathf.Lerp(from, to, Weight(curve, t)));

                yield return null;
            }

            SetColor(color, to);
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

        private static float Weight(AnimationCurve curve, float t) =>
            curve != null && curve.length > 0 ? curve.Evaluate(t) : t;

        private void SetColor(Color color, float alpha)
        {
            if (_image == null) return;

            color.a = Mathf.Clamp01(color.a * alpha);

            _image.color = color;
        }
    }
}
