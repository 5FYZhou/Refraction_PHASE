using UnityEngine;

namespace Refraction.Foundation
{
    /// <summary>黑白极性的唯一取色口径：黑 = 255 - rgb，alpha 不动；颜色、粒子渐变、Gradient 一律从这里取反</summary>
    public static class ColorInvert
    {
        public static Color Of(Color color) => new(1f - color.r, 1f - color.g, 1f - color.b, color.a);

        public static Color Of(Color color, bool invert) => invert ? Of(color) : color;

        public static Color OfGlow(Color color)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            Color inverted = Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), s, v, true);
            inverted.a = color.a;
            return inverted;
        }

        public static Color OfGlow(Color color, bool invert) => invert ? OfGlow(color) : color;

        /// <summary>颜色随生命模块的彩键不参与翻转，只有白键渐变（纯 alpha 淡出）才是精确的</summary>
        public static ParticleSystem.MinMaxGradient Of(ParticleSystem.MinMaxGradient gradient)
        {
            switch (gradient.mode)
            {
                case ParticleSystemGradientMode.Color:
                    return new ParticleSystem.MinMaxGradient(Of(gradient.color));
                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(Of(gradient.colorMin), Of(gradient.colorMax));
                case ParticleSystemGradientMode.Gradient:
                    return new ParticleSystem.MinMaxGradient(Of(gradient.gradient));
                case ParticleSystemGradientMode.TwoGradients:
                    return new ParticleSystem.MinMaxGradient(Of(gradient.gradientMin), Of(gradient.gradientMax));
                default:
                    return gradient;
            }
        }

        public static Gradient Of(Gradient source)
        {
            GradientColorKey[] keys = source.colorKeys;

            for (int i = 0; i < keys.Length; i++) keys[i].color = Of(keys[i].color);

            Gradient inverted = new();
            inverted.SetKeys(keys, source.alphaKeys);
            inverted.mode = source.mode;

            return inverted;
        }
    }
}
