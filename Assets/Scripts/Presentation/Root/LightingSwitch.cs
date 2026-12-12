using System.Collections.Generic;
using Refraction.Data;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Refraction.Presentation
{
    /// <summary>光照开关：按 LightingConfig 控制主相机后处理与自发光材质</summary>
    /// <remarks>材质只换 renderer 引用，不碰资产；退出 Play 自动还原，每次场景加载后重应用</remarks>
    public static class LightingSwitch
    {
        private const string SelfGlowShaderName = "Shader Graphs/SpriteSelfGlow";
        private const string SpriteDefaultShaderName = "Sprites/Default";

        private static readonly Dictionary<Renderer, Material> Originals = new();
        private static readonly Dictionary<Material, Material> Substitutes = new();
        private static bool _useSpriteDefault;

        public static void Apply()
        {
            LightingConfig config = LightingConfig.Default;
            ApplyPostProcessing(config.mainCameraPostProcessing);

            _useSpriteDefault = config.useSpriteDefault;

            List<Renderer> stale = null;
            foreach (Renderer renderer in Originals.Keys)
            {
                if (renderer != null) continue;
                stale ??= new List<Renderer>();
                stale.Add(renderer);
            }

            if (stale != null)
                for (int i = 0; i < stale.Count; i++) Originals.Remove(stale[i]);

            Renderer[] renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) ApplyTo(renderers[i]);
        }

        public static void ApplyTo(GameObject root)
        {
            if (root == null) return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) ApplyTo(renderers[i]);
        }

        private static void ApplyTo(Renderer renderer)
        {
            if (renderer == null) return;

            if (!_useSpriteDefault)
            {
                if (Originals.TryGetValue(renderer, out Material original))
                {
                    renderer.sharedMaterial = original;
                    Originals.Remove(renderer);
                }

                return;
            }

            Material material = renderer.sharedMaterial;
            if (material == null || material.shader == null) return;
            if (material.shader.name != SelfGlowShaderName) return;
            if (Originals.ContainsKey(renderer)) return;

            Material substitute = GetSubstitute(material);
            if (substitute == null) return;

            Originals[renderer] = material;
            renderer.sharedMaterial = substitute;
            renderer.SetPropertyBlock(null);
        }

        private static Material GetSubstitute(Material source)
        {
            if (Substitutes.TryGetValue(source, out Material cached)) return cached;

            Shader shader = Shader.Find(SpriteDefaultShaderName);
            if (shader == null) return null;

            Material substitute = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                name = source.name + "_NoGlow",
            };

            if (source.HasProperty("_MainTex")) substitute.mainTexture = source.mainTexture;
            if (source.HasProperty("_Color")) substitute.color = source.GetColor("_Color");

            Substitutes[source] = substitute;
            return substitute;
        }

        private static void ApplyPostProcessing(bool enable)
        {
            Camera main = Camera.main;
            if (main == null) return;

            UniversalAdditionalCameraData data = main.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) return;

            data.renderPostProcessing = enable;
        }
    }
}
