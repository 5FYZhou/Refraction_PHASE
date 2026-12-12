using Refraction.Data;
using Refraction.Foundation;
using Refraction.Logic;
using Refraction.Logic.Move;
using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>移动执行器基类：只做刚体初始化与速度账本，探测与身体尺寸由子类给，规则与帧序见 Docs/说明/玩家状态机.md</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public abstract class MoveMotor : MonoBehaviour, IMoveMotor
    {
        private CharacterConfig _config;

        private Rigidbody2D _rb;
        private MoveLedger _ledger;

        private Vector2 _face;

        private MoveGates _gates;
        private bool _hasGates;

        protected CharacterConfig Config => _config;

        /// <summary>已初始化为 Dynamic、gravityScale = 0 的刚体：重力由账本施加，物理重力再叠一层跳跃高度就失控</summary>
        protected Rigidbody2D Body => _rb;

        /// <summary>站立碰撞体高度（不含压缩）</summary>
        public abstract float BodyHeight { get; }

        public abstract float FeetOffsetY { get; }

        /// <summary>身体高度倍率（1=站立），脚底不动</summary>
        public abstract void SetBodyScale(float scale);

        public virtual Collider2D BodyCollider => null;

        public Vector2 BodyPosition => _rb.position;

        public virtual bool IsStandable(Vector2 pivot) => false;

        public virtual bool TryResolveLocalFallback(Vector2 lastPivot, out Vector2 pivot)
        {
            pivot = lastPivot;
            return false;
        }

        /// <summary>头顶空间是否够从蹲姿站起</summary>
        public abstract bool CanStandUp(float standHeight, float crouchHeight);

        public Vector2 Face
        {
            get => _face;
            set
            {
                if (value.sqrMagnitude <= 0f) return;

                _face = value;

                if (value.x == 0f) return;

                Vector3 scale = transform.localScale;
                scale.x = Mathf.Abs(scale.x) * (value.x < 0f ? -1f : 1f);
                transform.localScale = scale;
            }
        }

        /// <summary>朝向符号：-1 朝左，1 朝右。没定过时退回缩放方向。</summary>
        public int FaceSign
        {
            get
            {
                if (Mathf.Abs(_face.x) > Mathf.Epsilon) return _face.x < 0f ? -1 : 1;
                return transform.localScale.x < 0f ? -1 : 1;
            }
        }

        protected virtual void Awake()
        {
            InitRb();

            _ledger = new MoveLedger(
                readVelocity: () => _rb.velocity,
                writeVelocity: v => _rb.velocity = v);

            if (_config != null) _ledger.Configure(_config);
        }

        /// <summary>参数由 Controller 装配时注入，Awake 时读不到</summary>
        public void BindConfig(CharacterConfig config)
        {
            _config = Require.Assigned(config, nameof(MoveMotor), nameof(config));

            if (_ledger != null) _ledger.Configure(_config);
            OnConfigBound();
        }

        protected virtual void OnConfigBound() { }

        private void InitRb()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        /// <summary>采样世界：先探地并贴回，再探墙——贴地会改位置，顺序反了墙探针量到的是没贴地的身体</summary>
        public WorldInfo SampleWorld()
        {
            bool grounded = SampleGround();

            int facing = FaceSign;
            bool touchingWall = SampleWall(facing);
            bool ledgeAhead = SampleLedge(facing);

            return new WorldInfo(grounded, touchingWall, _rb.velocity, facing, _rb.position, ledgeAhead);
        }

        /// <summary>探朝向侧的悬崖，默认没有：不想走下平台的角色才实现</summary>
        protected virtual bool SampleLedge(int side) => false;

        /// <summary>探地面并返回是否踩地；贴回必须在这里做，逻辑层读到踩地就不加重力，人会悬在半空</summary>
        protected abstract bool SampleGround();

        /// <summary>探墙并返回是否贴墙；side 是朝向（-1 左 / 1 右），探针与扫描方向都要随它镜像</summary>
        protected abstract bool SampleWall(int side);

        public void BeginStep(float now, float deltaTime)
        {
            _ledger.BeginStep(now, deltaTime);
        }

        public void FaceTowards(Vector2 dir)
        {
            if (dir.sqrMagnitude <= 0f) return;
            Face = dir;
        }

        public void MoveTowardsX(Vector2 dir, float speed)
        {
            FaceTowards(dir);
            _ledger.MoveTowardsX(dir, speed);
        }

        public void AddImpulse(Vector2 deltaVelocity)
        {
            _ledger.AddImpulse(deltaVelocity);
        }

        public void AddExternalVelocity(Vector2 velocity) => _ledger.AddExternalVelocity(velocity);

        public void BrakeTowardsX()
        {
            _ledger.BrakeTowardsX();
        }

        public void SetVelocityX(float speed) => _ledger.SetVelocityX(speed);

        public void SetVelocityY(float velocityY) => _ledger.SetVelocityY(velocityY);

        public void Commit()
        {
            if (!MotorEnabled) return;

            _ledger.Commit();
        }

        public Vector2 LedgerVelocity => _ledger != null ? _ledger.Velocity : Vector2.zero;

        public void ApplyGravity(in LogicContext ctx) => _ledger.ApplyGravity(ctx);

        public void SnapVelocity(Vector2 velocity) => _ledger.SnapVelocity(velocity, SetFace);

        public void ScaleVelocityY(float multiplier) => _ledger.ScaleVelocityY(multiplier);

        public void SetSpeedScaleX(float scale) => _ledger.SpeedScaleX = scale;

        public void SetGravityEnable(bool enable) => _ledger.SetGravityEnable(enable);

        /// <summary>必须在 ApplyGravity 前调：ledger 同帧读这个值，晚了要等下一帧</summary>
        public void SetGravity(float gravity) => _ledger.SetGravity(gravity);

        private void SetFace(Vector2 face)
        {
            Face = face;
        }

        public void CommitGates(in MoveGates gates)
        {
            _gates = gates;
            _hasGates = true;
        }

        /// <summary>帧末最后一步：门禁写绝对速度，排在 Commit 之后才不会被子类状态与重力覆盖</summary>
        public void ApplyGates()
        {
            if (!_hasGates) return;

            _hasGates = false;
            _ledger.ApplyGates(in _gates);
        }

        /// <summary>关闭时当帧清空速度：逻辑停跑后没人 Commit，残余惯性只能在这里抹</summary>
        public bool MotorEnabled { get; private set; } = true;

        public void SetMotorEnabled(bool enable)
        {
            MotorEnabled = enable;

            if (enable) return;

            _ledger.ResetExternal();
            _rb.velocity = Vector2.zero;
        }

        public void SpawnAt(Vector2 position, Vector2 velocity)
        {
            _rb.position = position;
            // 相机跟的是 Transform
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _rb.velocity = velocity;
            _ledger.ResetExternal();

            OnTeleported();
        }

        protected virtual void OnTeleported() { }
    }
}
