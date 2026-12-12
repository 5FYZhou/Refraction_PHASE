using System.Collections.Generic;
using Cinemachine;
using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic.Events;
using Refraction.Presentation.Actor;
using UnityEngine;

namespace Refraction.Presentation.CameraRig
{
    /// <summary>镜头：多房间选块与 priority 切换，外加单向 / 四向震动</summary>
    /// <remarks>震动只对挂了 CinemachineImpulseListener 的 Virtual Camera 生效，通道必须与那边的 ChannelMask 一致</remarks>
    public sealed class CameraController : MonoBehaviour, ISceneRoot, IRenderTicked, ICameraRig
    {
        private const int ActivePriority = 10;
        private const int InactivePriority = 0;

        private static readonly Vector2[] OmniDirections =
        {
            Vector2.right,
            Vector2.up,
            Vector2.left,
            Vector2.down,
        };

        public int Order => SceneOrder.World;

        [Tooltip("镜头震动的冲量源。留空则运行时在本物体上补一个，冲量固定走通道 1。")]
        [SerializeField]
        private CinemachineImpulseSource impulseSource;

        [Tooltip("世界震屏的衰减曲线：横轴是震动进度 0→1，纵轴是这一刻的振幅倍率。只对四向抖动生效。")]
        [SerializeField]
        private AnimationCurve omniDecay = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        [Tooltip("世界震屏的抖动频率（次/秒）：越高越碎，20 左右接近手持抖动。")]
        [Min(1f)]
        [SerializeField]
        private float omniFrequency = 20f;

        [Tooltip("镜头选块参数。留空走 Resources/Data/Settings/CameraConfig。")]
        [SerializeField]
        private CameraConfig config;

        private GameRoot _root;
        private CinemachineImpulseSource _omniSource;
        private CinemachineVirtualCameraBase _selfVcam;
        private CinemachineBrain _brain;
        private CameraBoundSelector _selector;
        private CameraBound _activeBound;
        private CinemachineVirtualCameraBase _activeVcam;
        private Transform _player;
        private IPlayerAnchor _playerAnchor;
        private readonly List<CinemachineFramingTransposer> _lookTransposers = new();
        private CameraConfig _cfg;
        private bool _boundsReady;
        private int _entryCutFrames;

        private float _omniAmp;
        private float _omniDuration;
        private float _omniRemain;
        private float _omniAcc;
        private int _omniIndex;

        private void Awake()
        {
            EnsureSource();
            _selfVcam = GetComponent<CinemachineVirtualCameraBase>();
        }

        private void OnEnable() => EventBus<RequestCameraShake>.Subscribe(OnRequestCameraShake);

        private void OnDisable()
        {
            EventBus<RequestCameraShake>.Unsubscribe(OnRequestCameraShake);

            _omniRemain = 0f;
        }

        private void Start()
        {
            _root = GameRoot.Instance;
            if (_root == null) return;
            _root.BindCameraRig(this);
            _root.RegisterSceneRoot(this);
        }

        private void OnDestroy()
        {
            if (_root == null) return;
            _root.UnbindCameraRig(this);
            _root.UnregisterSceneRoot(this);
        }

        public void Attach()
        {
            EnsureSource();
            _root ??= GameRoot.Instance;
            if (_root != null)
            {
                _root.BindCameraRig(this);
                _root.RegisterSceneRoot(this);
            }
            PrepareBounds();
        }

        public void RenderTick(float deltaTime)
        {
            TickShake(deltaTime);

            if (_entryCutFrames > 0 && --_entryCutFrames == 0 && _brain != null)
                _brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, _cfg.switchBlendTime);

            if (_player == null || _selector == null) return;

            CameraBound bound = _selector.Select(_player.position, _cfg);
            if (bound != _activeBound) ApplySelection(bound);

            ApplyLook();
        }

        // 每台 vcam 都写同一份偏移：blend 期间两台都在求值，只写 active 会让过渡起点错位
        private void ApplyLook()
        {
            if (_cfg == null || _lookTransposers.Count == 0) return;

            float y = _playerAnchor != null ? _playerAnchor.LookY : 0f;

            for (int i = 0; i < _lookTransposers.Count; i++)
            {
                CinemachineFramingTransposer transposer = _lookTransposers[i];
                if (transposer == null) continue;

                Vector3 offset = transposer.m_TrackedObjectOffset;
                if (Mathf.Approximately(offset.y, y)) continue;

                offset.y = y;
                transposer.m_TrackedObjectOffset = offset;
            }
        }

        private void TickShake(float deltaTime)
        {
            if (_omniRemain <= 0f || deltaTime <= 0f) return;

            _omniRemain -= deltaTime;
            _omniAcc += deltaTime;

            float step = 1f / Mathf.Max(1f, omniFrequency);

            while (_omniAcc >= step)
            {
                _omniAcc -= step;
                FireOmniPulse(step);
            }
        }

        public void Follow(Transform target)
        {
            PrepareBounds();
            _player = target;
            _playerAnchor = target != null ? target.GetComponentInParent<IPlayerAnchor>() : null;

            ApplyLook();

            IReadOnlyList<CameraBound> bounds = CameraBound.All;
            for (int i = 0; i < bounds.Count; i++)
            {
                CinemachineVirtualCameraBase vcam = bounds[i] != null ? bounds[i].Vcam : null;
                if (vcam != null) vcam.Follow = target;
            }
            if (_selfVcam != null) _selfVcam.Follow = target;

            ApplySelection(_selector != null ? _selector.Select(target.position, _cfg) : null);

            if (_cfg != null && _cfg.sceneEntryCut && _brain != null)
            {
                _brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.Cut, 0f);
                _entryCutFrames = 2;
            }

            SnapActive();
        }

        private void SnapActive()
        {
            CinemachineVirtualCameraBase vcam = _activeVcam != null ? _activeVcam : _selfVcam;
            if (vcam == null) return;

            vcam.CancelDamping(true);

            CameraState state = vcam.State;
            vcam.ForceCameraPosition(state.RawPosition, state.RawOrientation);

            Camera main = Camera.main;
            if (main != null) main.transform.SetPositionAndRotation(state.FinalPosition, state.FinalOrientation);

            vcam.CancelDamping();
        }

        public void Release()
        {
            _player = null;
            _playerAnchor = null;
            _activeBound = null;
            _activeVcam = null;
        }

        public void SwitchBound(CameraBound bound) => ApplySelection(bound);

        public Vector3 Position
        {
            get
            {
                if (_activeVcam != null) return _activeVcam.State.FinalPosition;
                if (_selfVcam != null) return _selfVcam.State.FinalPosition;
                Camera main = Camera.main;
                return main != null ? main.transform.position : Vector3.zero;
            }
        }

        private void PrepareBounds()
        {
            if (_boundsReady) return;
            _boundsReady = true;

            _cfg = config != null ? config : CameraConfig.Default;
            _selector = new CameraBoundSelector();

            Camera main = Camera.main;
            if (main != null) _brain = main.GetComponent<CinemachineBrain>();
            if (_brain != null)
                _brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.EaseInOut, _cfg.switchBlendTime);

            IReadOnlyList<CameraBound> bounds = CameraBound.All;
            GameObject prefab = Resources.Load<GameObject>(ResPath.CameraVcam);
            if (prefab == null) Debug.LogWarning("[镜头] 缺 VirtualCamera prefab：多房间生成 vcam 被跳过。", this);

            CameraBound home = null;
            for (int i = 0; i < bounds.Count; i++)
            {
                CameraBound bound = bounds[i];
                if (bound == null) continue;

                if (_selfVcam != null && bound.Vcam == _selfVcam)
                {
                    home = bound;
                    continue;
                }

                CinemachineVirtualCameraBase vcam = bound.Vcam;
                if (vcam == null && prefab != null)
                {
                    GameObject go = Instantiate(prefab, bound.transform);
                    // prefab 带 CameraController：留着会多注册一份 scene root 与震屏订阅
                    CameraController extra = go.GetComponent<CameraController>();
                    if (extra != null)
                    {
                        extra.enabled = false;
                        Destroy(extra);
                    }
                    vcam = go.GetComponent<CinemachineVirtualCameraBase>();
                    bound.Vcam = vcam;
                }
                if (vcam != null) ConfigureVcam(vcam, bound.Shape);
            }

            if (home == null && bounds.Count > 0 && _selfVcam != null)
            {
                home = bounds[0];
                home.Vcam = _selfVcam;
            }

            if (_selfVcam != null) ConfigureVcam(_selfVcam, home?.Shape);
        }

        private void ConfigureVcam(CinemachineVirtualCameraBase vcam, Collider2D shape)
        {
            vcam.Priority = InactivePriority;

            if (vcam is CinemachineVirtualCamera cam)
            {
                CinemachineFramingTransposer transposer = cam.GetCinemachineComponent<CinemachineFramingTransposer>();
                if (transposer != null && !_lookTransposers.Contains(transposer)) _lookTransposers.Add(transposer);
            }

            CinemachineConfiner2D confiner = vcam.GetComponent<CinemachineConfiner2D>();
            if (confiner == null) return;

            confiner.m_BoundingShape2D = shape;
            confiner.m_MaxWindowSize = _cfg.maxOrthoSize;
            confiner.m_Damping = _cfg.confinerDamping;
            confiner.m_Padding = _cfg.confinerPadding;
            confiner.InvalidateCache();
        }

        private void ApplySelection(CameraBound bound)
        {
            CinemachineVirtualCameraBase next = bound != null && bound.Vcam != null ? bound.Vcam : _selfVcam;
            if (next == null) return;

            _activeBound = bound;
            if (next == _activeVcam) return;

            if (_activeVcam != null) _activeVcam.Priority = InactivePriority;
            _activeVcam = next;
            _activeVcam.Priority = ActivePriority;
        }

        private void OnRequestCameraShake(RequestCameraShake evt)
        {
            if (evt.mode == CameraShakeMode.Omni)
            {
                BeginOmni(evt);
                return;
            }

            if (evt.impulse.sqrMagnitude <= 0f) return;

            EnsureSource();
            if (impulseSource == null) return;

            // 时长在 CreateEvent 时才从定义里读，逐次改写即可让每次请求各震各的
            if (impulseSource.m_ImpulseDefinition != null && evt.duration > 0f)
                impulseSource.m_ImpulseDefinition.m_ImpulseDuration = evt.duration;

            impulseSource.GenerateImpulseWithVelocity(new Vector3(evt.impulse.x, evt.impulse.y, 0f));
        }

        private void BeginOmni(RequestCameraShake evt)
        {
            float amp = evt.impulse.magnitude;
            if (amp <= 0f || evt.duration <= 0f) return;

            _omniAmp = amp;
            _omniDuration = evt.duration;
            _omniRemain = evt.duration;
            _omniAcc = 0f;
            _omniIndex = 0;

            FireOmniPulse(1f / Mathf.Max(1f, omniFrequency));
        }

        /// <summary>按当前进度取衰减后的振幅，沿下一条方向推一格：四个方向轮着来才是上下左右都晃</summary>
        private void FireOmniPulse(float step)
        {
            EnsureOmniSource();
            if (_omniSource == null) return;

            float progress = 1f - Mathf.Clamp01(_omniRemain / _omniDuration);

            float decay = omniDecay != null && omniDecay.length > 0 ? omniDecay.Evaluate(progress) : 1f - progress;

            float amp = _omniAmp * decay;
            if (amp <= 0f) return;

            CinemachineImpulseDefinition definition = _omniSource.m_ImpulseDefinition;
            if (definition != null) definition.m_ImpulseDuration = Mathf.Max(step * 2f, 0.02f);

            Vector2 dir = OmniDirections[_omniIndex & 3];
            _omniIndex++;

            _omniSource.GenerateImpulseWithVelocity(new Vector3(dir.x * amp, dir.y * amp, 0f));
        }

        /// <summary>冲量源的默认定义是 Legacy 且没有 RawSignal，直接补组件发不出任何震动</summary>
        private void EnsureSource()
        {
            if (impulseSource != null) return;

            impulseSource = GetComponent<CinemachineImpulseSource>();
            if (impulseSource != null) return;

            impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();

            CinemachineImpulseDefinition definition = impulseSource.m_ImpulseDefinition;
            definition.m_ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            definition.m_ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Recoil;
            definition.m_ImpulseChannel = 1;
        }

        /// <summary>四向抖动单独一个源：脉冲的时长每帧在改，和受击共用一份定义会打乱正在播的那次</summary>
        private void EnsureOmniSource()
        {
            if (_omniSource != null) return;

            _omniSource = gameObject.AddComponent<CinemachineImpulseSource>();

            CinemachineImpulseDefinition definition = _omniSource.m_ImpulseDefinition;
            definition.m_ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            definition.m_ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            definition.m_ImpulseChannel = 1;
        }
    }
}
