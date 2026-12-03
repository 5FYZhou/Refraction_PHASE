using Refraction.Foundation;
using UnityEngine;

namespace Refraction.Data
{
    /// <summary>多机位镜头配置：房间切换、Confiner2D 窗口与选块滞回的可调参数</summary>
    /// <remarks>资产放 Resources/Data/Settings/CameraConfig.asset，缺资产时用脚本默认值并告警</remarks>
    [CreateAssetMenu(fileName = "CameraConfig", menuName = "Refraction/Settings/CameraConfig")]
    public sealed class CameraConfig : ScriptableObject
    {
        private static CameraConfig _default;

        [Tooltip("房间切换 blend 时长（秒）：0 = 硬切，通常 0.2~0.35。")]
        [Min(0f)]
        public float switchBlendTime = 0.3f;

        [Tooltip("进场景 / 复活 / 同关传送是否对 active vcam 硬落位（本次走 Cut，随后恢复 blend）。")]
        public bool sceneEntryCut = true;

        [Tooltip("正交相机最大尺寸，同时写进 Confiner2D 的 m_MaxWindowSize；必须大于 0，否则 confiner 无法烘焙。")]
        [Min(0.1f)]
        public float maxOrthoSize = 6f;

        [Tooltip("Confiner2D 的 m_Damping（秒）：房间过渡交给 Brain blend，这里通常留 0。")]
        [Range(0f, 1f)]
        public float confinerDamping = 0f;

        [Tooltip("Confiner2D 的 m_Padding（世界单位）：凹形或大窗口贴边露底时给一点。")]
        [Range(0f, 1f)]
        public float confinerPadding = 0.2f;

        [Tooltip("选块滞回帧数：新块要连续这么多帧胜出才切换，防重叠边界反复横跳。")]
        [Min(0)]
        public int hysteresisFrames = 3;

        [Tooltip("新块最小进入深度（世界单位）：只贴着边界不算进入；0 = 只看包含。")]
        [Min(0f)]
        public float minEnterDepth = 0.05f;

        public static CameraConfig Default
        {
            get
            {
                if (_default != null) return _default;

                _default = Resources.Load<CameraConfig>(ResPath.CameraConfig);

                if (_default == null)
                {
                    _default = CreateInstance<CameraConfig>();
                    _default.hideFlags = HideFlags.HideAndDontSave;
                    Debug.LogWarning($"[镜头] 缺 Resources/{ResPath.CameraConfig}.asset：临时用脚本默认值，资产里改不到。");
                }

                return _default;
            }
        }
    }
}
