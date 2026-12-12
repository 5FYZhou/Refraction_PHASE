using Refraction.Foundation;
using UnityEngine;

namespace Refraction.Data
{
    /// <summary>光照降级开关：主相机后处理与自发光材质，进场景时重读资产</summary>
    /// <remarks>资产放 Resources/Data/Settings/LightingConfig.asset；缺资产时用脚本默认值并告警。</remarks>
    [CreateAssetMenu(fileName = "LightingConfig", menuName = "Refraction/Settings/LightingConfig")]
    public sealed class LightingConfig : ScriptableObject
    {
        private static LightingConfig _default;

        [Tooltip("主相机是否开后处理（Bloom / Vignette）；即是否开启光照效果。切场景时会重写新场景的主相机。")]
        public bool mainCameraPostProcessing = true;

        [Tooltip("是否使用泛光纹理，勾选意为不使用。只在运行时改，不改资产。")]
        public bool useSpriteDefault = false;

        public static LightingConfig Default
        {
            get
            {
                if (_default != null) return _default;

                _default = Resources.Load<LightingConfig>(ResPath.LightingConfig);

                if (_default == null)
                {
                    _default = CreateInstance<LightingConfig>();
                    _default.hideFlags = HideFlags.HideAndDontSave;
                    Debug.LogWarning($"[光照] 缺 Resources/{ResPath.LightingConfig}.asset：临时用脚本默认值，资产里改不到。");
                }

                return _default;
            }
        }
    }
}
