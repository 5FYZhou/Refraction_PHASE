using Refraction.Foundation;
using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>玩家移动执行器：地面/墙面/头顶探测、贴地吸附与身体压高都在这一层，逻辑层只收 WorldInfo</summary>
    public sealed class PlayerMotor : MoveMotor
    {
        [SerializeField]
        private Collider2D bodyCollider;

        [Header("贴地吸附")]
        [Tooltip("踩地时把刚体放回地面上。\n关掉就退回纯物理落地：脚下离地几厘米也会被判成踩地，而逻辑层踩地后不再施加重力，角色会一直悬在那一高度。")]
        [SerializeField]
        private bool snapToGround = true;

        [Tooltip("吸附后脚底与地面之间保留的间隙（米）。\n0.005 与 Box2D 的 linear slop 相同，正好是物理引擎自己落地后的静止间隙。")]
        [Min(0f)]
        [SerializeField]
        private float groundSkin = 0.005f;

        [Tooltip("贴地纠偏的死区（米）：脚底与目标的偏差没超过它就不动。\n没有死区时，物理求解器每帧留下的那点误差都会触发一次瞬移，身体就会原地微抖。")]
        [Min(0f)]
        [SerializeField]
        private float snapDeadZone = 0.012f;

        [Header("身体参考点")]
        [Tooltip("脚底参考点（View 下的 Bottom）。地面探测、贴地、蹲起都以它为基准。\n留空则按名字在 View 下自动找，再找不到退回用碰撞体底边。")]
        [SerializeField]
        private Transform feetRef;

        [Tooltip("头顶参考点（View 下的 Top）。站立身高由它与脚底参考点量出，头顶探测从蹲姿头顶往上扫。\n留空则按名字自动找，再找不到退回用碰撞体高度。")]
        [SerializeField]
        private Transform headRef;

        [Header("地面检测 · 圆形射线")]
        [Tooltip("探地面用的圆形射线参数。脚下的圆会向下扫一小段，只看朝上的面。")]
        [SerializeField]
        private GroundProbeSettings groundProbe = new();

        [Header("墙面检测 · 胶囊射线")]
        [Tooltip("探墙用的胶囊射线参数。沿角色朝向扫，只看基本正对角色的面。")]
        [SerializeField]
        private WallProbeSettings wallProbe = new();

        [Header("头顶检测 · 圆形射线")]
        [Tooltip("起身前探头顶用的圆形射线参数。蹲姿头顶到站姿头顶之间只要有阻挡，就站不起来。")]
        [SerializeField]
        private HeadProbeSettings headProbe = new();

        [Header("掉落回位")]
        [Tooltip("回到上次落脚点时脚下已经没有地面（弱地碎掉、世界反转）：沿水平方向逐列找最近的可站面，历史地面也按同一半径筛。\n填 0 等于关掉本地搜索，直接退存档点 / 出生点。")]
        [Min(0f)]
        [SerializeField]
        private float fallbackGroundRadius = 6f;

        private static readonly Color GroundTint = new(1f, 0.85f, 0.2f, 0.95f);
        private static readonly Color GroundedTint = new(0.2f, 1f, 0.45f, 0.95f);
        private static readonly Color WallTint = new(0.2f, 0.75f, 1f, 0.95f);
        private static readonly Color WallTouchTint = new(1f, 0.45f, 0.2f, 0.95f);

        private Vector2 _baseColliderSize;
        private Vector2 _baseColliderOffset;
        private float _baseColliderBottom;
        private float _bodyScale = 1f;

        private float _baseBodyHeight;
        private float _baseWallHeight;
        private float _baseWallOriginY;
        private bool _warnedBodyShape;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
        private readonly Collider2D[] _overlaps = new Collider2D[32];

        private readonly GroundHistory _groundHistory = new();

        private bool _grounded;
        private bool _touchingWall;
        private int _wallSide = 1;
        private float _groundGap;
        private RaycastHit2D _groundHit;
        private RaycastHit2D _wallHit;

        /// <summary>有顶底参考点就量参考点，没有就量碰撞体</summary>
        public override float BodyHeight => _baseBodyHeight;

        /// <summary>脚底到枢轴的高度差</summary>
        public override float FeetOffsetY => feetRef != null ? feetRef.position.y - transform.position.y : ColliderBottomOffset();

        public override Collider2D BodyCollider => bodyCollider;

        protected override void Awake()
        {
            base.Awake();

            Require.Assigned(bodyCollider, nameof(PlayerMotor), nameof(bodyCollider));

            CacheRefs();
            CacheBodyMetrics();
        }

        #region 身体尺寸
        /// <summary>身体高度倍率的下限，防止配置写 0 把碰撞体压成一条线。</summary>
        private const float MinBodyScale = 0.05f;

        /// <summary>改碰撞体 size 与 offset 压身高，不压 transform.scale：非等比缩放会让胶囊退化，脚底跟着漂</summary>
        /// <remarks>脚底由 offset 补回、原地不动；竖直胶囊高度不得小于宽度，压到更矮时宽度跟着收；墙探针 height 与 origin.y 同步，否则蹲着还用站立高度探墙</remarks>
        public override void SetBodyScale(float scale)
        {
            if (bodyCollider == null) return;

            scale = Mathf.Clamp(scale, MinBodyScale, 1f);

            // 幂等：差值小于 0.0005 视为没变——过渡期每帧都调，改形状等于让物理重算接触，白改会引入小扰动
            if (Mathf.Abs(scale - _bodyScale) < 0.0005f) return;
            _bodyScale = scale;

            Vector2 size = _baseColliderSize;
            size.y = _baseColliderSize.y * scale;

            switch (bodyCollider)
            {
                case CapsuleCollider2D capsule when capsule.direction == CapsuleDirection2D.Vertical:
                    size.x = Mathf.Min(_baseColliderSize.x, size.y);
                    capsule.size = size;
                    capsule.offset = new Vector2(_baseColliderOffset.x, _baseColliderBottom + size.y * 0.5f);
                    break;

                case BoxCollider2D box:
                    box.size = size;
                    box.offset = new Vector2(_baseColliderOffset.x, _baseColliderBottom + size.y * 0.5f);
                    break;

                default:
                    WarnBodyShape();
                    return;
            }

            // 形状绕中点缩，墙探针跟着下移
            float centerDrop = (_baseColliderSize.y - size.y) * 0.5f
                               * Mathf.Abs(bodyCollider.transform.lossyScale.y);
            wallProbe.height = _baseWallHeight * scale;
            wallProbe.origin.y = _baseWallOriginY - centerDrop;
        }

        /// <summary>头顶能否腾出 crouchHeight 到 standHeight 的空间：圆心比蹲姿头顶再抬一个 radius，圆的底边才正好压在头上</summary>
        /// <remarks>触发器（门、区域）与自身碰撞体都不算阻挡：只靠 layerMask 排除，谁把 mask 设成 ~0 就永远站不起来</remarks>
        public override bool CanStandUp(float standHeight, float crouchHeight)
        {
            if (bodyCollider == null) return true;

            float radius = headProbe.radius;

            Vector2 origin = new(
                HeadWorldX() + headProbe.offset.x * FaceSign,
                FeetWorldY() + crouchHeight + headProbe.offset.y + radius);

            float distance = Mathf.Max(0f, standHeight - crouchHeight);

            return BodyProbe.HeadClear(origin, distance, headProbe, transform, _hits);
        }

        /// <summary>没连线参考点才按名字找 View/Bottom 与 View/Top；改层级要连 PlayerController 一起改，那边按同一套名字找</summary>
        private void CacheRefs()
        {
            if (feetRef != null && headRef != null) return;

            Transform view = transform.Find(ViewNode);
            if (view == null) return;

            if (feetRef == null) feetRef = view.Find(BottomNode);
            if (headRef == null) headRef = view.Find(TopNode);
        }

        private const string ViewNode = "View";
        private const string BottomNode = "Bottom";
        private const string TopNode = "Top";

        /// <summary>记下站立时的碰撞体与墙探针尺寸，蹲下只改运行时值，起身靠这些还原</summary>
        private void CacheBodyMetrics()
        {
            if (bodyCollider == null) return;

            _baseColliderSize = BodyProbe.ColliderSize(bodyCollider);
            _baseColliderOffset = BodyProbe.ColliderOffset(bodyCollider);
            _baseColliderBottom = _baseColliderOffset.y - _baseColliderSize.y * 0.5f;
            _bodyScale = 1f;

            _baseWallHeight = wallProbe.height;
            _baseWallOriginY = wallProbe.origin.y;

            _baseBodyHeight = feetRef != null && headRef != null
                ? Mathf.Abs(headRef.position.y - feetRef.position.y)
                : (BodyProbe.ColliderTop(bodyCollider, transform) - BodyProbe.ColliderBottom(bodyCollider, transform))
                  * Mathf.Abs(bodyCollider.transform.lossyScale.y);
        }

        /// <summary>脚底世界高度：基准取刚体而非 transform——贴地写的是刚体，Transform 要等物理步结束才跟上，混用会拿上一帧身体纠偏</summary>
        private float FeetWorldY()
        {
            if (feetRef != null) return Body.position.y + (feetRef.position.y - transform.position.y);

            return bodyCollider != null ? Body.position.y + ColliderBottomOffset() : Body.position.y;
        }

        /// <summary>头顶参考点的世界横向位置，同样以刚体位置为基准</summary>
        private float HeadWorldX()
        {
            if (headRef == null) return Body.position.x;

            return Body.position.x + (headRef.position.x - transform.position.x);
        }

        /// <summary>碰撞体最低点相对根节点的高度（世界单位）：挂在子物体上时要把 localPosition 与子缩放算进来，只乘根缩放会把脚算错、贴地时把人往下拽</summary>
        private float ColliderBottomOffset()
        {
            if (bodyCollider == null) return -1f;

            Transform body = bodyCollider.transform;
            float rootScaleY = Mathf.Abs(transform.lossyScale.y);
            float bottomLocal = BodyProbe.ColliderBottom(bodyCollider, transform);

            if (body == transform) return bottomLocal * rootScaleY;

            return body.localPosition.y * rootScaleY
                 + bottomLocal * Mathf.Abs(body.lossyScale.y);
        }

        private void WarnBodyShape()
        {
            if (_warnedBodyShape) return;

            _warnedBodyShape = true;
            Debug.LogWarning(
                "[PlayerMotor] 身体碰撞体只支持竖直胶囊或矩形，当前形状无法改变高度，已忽略本次 SetBodyScale。\n" +
                "请把玩家身上的 Collider2D 换成 CapsuleCollider2D（Direction = Vertical）或 BoxCollider2D。");
        }
        #endregion

        #region 物理检测
        /// <summary>探地面并贴回：探针把脚下 0.08 内都算踩地，物理静止间隙只有 0.005，不贴就悬在半空且越跳越矮</summary>
        protected override bool SampleGround()
        {
            _grounded = BodyProbe.Ground(
                Body.position, FeetWorldY(), groundProbe, transform, _hits,
                out _groundHit, out _groundGap);

            if (_grounded)
            {
                BodyProbe.Settle(Body, _groundGap, groundSkin, snapDeadZone, snapToGround, Config.enableGravity);
                _groundHistory.Push(Body.position, _groundHit.collider);
            }

            return _grounded;
        }

        protected override bool SampleWall(int side)
        {
            _touchingWall = BodyProbe.Wall(Body.position, side, wallProbe, transform, _hits, out _wallHit);
            _wallSide = side;

            return _touchingWall;
        }

        private const float FallbackScanStep = 0.25f;
        private const float FallbackScanRise = 0.5f;
        private const float FallbackScanDepth = 6f;
        private const float FallbackEyeLift = 0.1f;

        /// <summary>瞬移落位后随身的历史地面全部作废：过门后掉下去不该被送回门另一侧</summary>
        protected override void OnTeleported() => _groundHistory.Clear();

        public override bool IsStandable(Vector2 pivot) => StandableAt(FeetOf(pivot));

        /// <summary>本地回退：原落点 → 踩过的历史地面 → 水平逐列扫描，三级都不成立才返回 false</summary>
        /// <remarks>历史与扫描只认朝上面且身体盒不插墙，宁可退回锚点也不把人塞进墙里</remarks>
        public override bool TryResolveLocalFallback(Vector2 lastPivot, out Vector2 pivot)
        {
            pivot = lastPivot;

            if (IsStandable(lastPivot)) return true;
            if (fallbackGroundRadius <= 0f) return false;

            Vector2 lastFeet = FeetOf(lastPivot);

            for (int i = 0; i < _groundHistory.Count; i++)
            {
                if (!_groundHistory.TryGet(i, out Vector2 past, out Collider2D ground)) continue;
                if (ground == null || !ground.enabled || !ground.gameObject.activeInHierarchy) continue;
                if (Mathf.Abs(past.x - lastFeet.x) > fallbackGroundRadius) continue;
                if (!IsStandable(past)) continue;

                pivot = past;
                return true;
            }

            return TryScanGround(lastPivot, lastFeet, out pivot);
        }

        /// <summary>逐列向下扫：先比与原脚底的高度差、再比水平距离，候选还要过净空盒、视线与二次触地</summary>
        private bool TryScanGround(Vector2 lastPivot, Vector2 lastFeet, out Vector2 pivot)
        {
            pivot = lastPivot;

            int columns = Mathf.FloorToInt(fallbackGroundRadius / FallbackScanStep);
            float bestDy = float.MaxValue;
            float bestDx = float.MaxValue;
            Vector2 bestFeet = default;
            bool found = false;

            Vector2 eye = new(0f, FallbackEyeLift);

            for (int i = -columns; i <= columns; i++)
            {
                float dx = i * FallbackScanStep;

                if (Mathf.Abs(dx) > fallbackGroundRadius) continue;

                Vector2 from = new(lastFeet.x + dx, lastFeet.y + FallbackScanRise);

                if (!BodyProbe.RayStand(from, FallbackScanDepth, groundProbe, transform, _hits, out RaycastHit2D hit)) continue;

                Vector2 candidate = hit.point;
                float dy = Mathf.Abs(candidate.y - lastFeet.y);
                float adx = Mathf.Abs(dx);

                if (dy > bestDy) continue;
                if (Mathf.Approximately(dy, bestDy) && adx >= bestDx) continue;
                if (!BodyClearAt(candidate)) continue;
                if (!BodyProbe.ClearPath(lastFeet + eye, candidate + eye, groundProbe.layerMask, transform, _hits)) continue;
                if (!StandableAt(candidate)) continue;

                bestDy = dy;
                bestDx = adx;
                bestFeet = candidate;
                found = true;
            }

            if (!found) return false;

            pivot = PivotOf(bestFeet);
            return true;
        }

        private bool StandableAt(Vector2 feet) =>
            BodyProbe.Ground(feet, feet.y, groundProbe, transform, _hits, out _, out _) && BodyClearAt(feet);

        private bool BodyClearAt(Vector2 feet)
        {
            if (bodyCollider == null) return true;

            Vector3 scale = bodyCollider.transform.lossyScale;
            Vector2 size = new(
                Mathf.Abs(_baseColliderSize.x * scale.x),
                Mathf.Abs(_baseColliderSize.y * scale.y));

            return BodyProbe.BodyClear(feet, size, transform, _overlaps, groundProbe.layerMask);
        }

        private Vector2 FeetOf(Vector2 pivot) => new(pivot.x, pivot.y + FeetOffsetY);

        private Vector2 PivotOf(Vector2 feet) => new(feet.x, feet.y - FeetOffsetY);

        private void OnDrawGizmosSelected()
        {
            bool playing = Application.isPlaying;

            // 非播放时没有刚体位置，退回 transform 与碰撞体底边
            float feetY = playing ? FeetWorldY() : transform.position.y + ColliderBottomOffset();
            Vector2 basePos = transform.position;

            ProbeGizmos.Ground(groundProbe, basePos, feetY, playing && _grounded ? GroundedTint : GroundTint);

            if (playing && _grounded)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.45f, 1f);
                Gizmos.DrawSphere(_groundHit.point, 0.03f);
            }

            ProbeGizmos.Wall(wallProbe, basePos, playing ? _wallSide : FaceSign,
                playing && _touchingWall ? WallTouchTint : WallTint);

            if (playing && _touchingWall)
            {
                Gizmos.color = new Color(1f, 0.45f, 0.2f, 1f);
                Gizmos.DrawSphere(_wallHit.point, 0.03f);
            }

            // 头顶：圆心已抬了一个 radius，圆底边贴着站立头顶
            if (bodyCollider != null)
            {
                float headY = playing ? feetY + _baseBodyHeight : bodyCollider.bounds.max.y;
                Vector2 head = new(
                    transform.position.x + headProbe.offset.x * FaceSign,
                    headY + headProbe.offset.y + headProbe.radius);

                ProbeGizmos.Head(head, headProbe.radius);
            }

            _groundHistory.DrawGizmos(FeetOffsetY, fallbackGroundRadius);
        }
        #endregion
    }
}
