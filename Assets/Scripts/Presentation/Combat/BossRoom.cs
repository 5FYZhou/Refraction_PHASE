using Refraction.Foundation;
using Refraction.Logic.Level;
using Refraction.Presentation.Actor;
using Refraction.Presentation.Level;
using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>Boss 房：左右两扇门 + 进门触发器，开战落门锁人，打完升门放行</summary>
    /// <remarks>门在场景里按「关死」的长方形摆，运行时先收到顶边；伸缩时上边钉死、往下长，碰撞体跟着变，不用开关碰撞体</remarks>
    public sealed class BossRoom : MonoBehaviour, IBossRoom, IReverse
    {
        private const string LeftDoorName = "DoorLeft";
        private const string RightDoorName = "DoorRight";
        private const string TriggerName = "Trigger";
        private const string FightTriggerName = "FightTrigger";

        [Tooltip("这间房的 Boss（实现 IManagedBoss）：直接拖场景里那只。留空 = 这间房永远不开战。")]
        [SerializeField]
        private MonoBehaviour boss;

        [Tooltip("左门：留空按名字找 DoorLeft。")]
        [SerializeField]
        private Transform leftDoor;

        [Tooltip("右门：留空按名字找 DoorRight。")]
        [SerializeField]
        private Transform rightDoor;

        [Tooltip("门的落 / 升速度（单位/秒，按整扇门高折算进度）：0 = 瞬间到位。")]
        [Min(0f)]
        [SerializeField]
        private float doorSpeed = 14f;

        private BossRoomSignalHandler _onEnter;
        private DoorSlot _left;
        private DoorSlot _right;
        private float _span = 1f;
        private float _open = 1f;
        private float _target = 1f;
        private bool _armed = true;
        private bool _fightSent;
        private bool _cleared;

        public IManagedBoss Boss => boss as IManagedBoss;

        private void Awake()
        {
            CacheDoors();
            CacheTriggers();

            _open = 1f;
            _target = 1f;

            ApplyDoors();
        }

        private void Start()
        {
            _onEnter = CombatRoot.RegisterBossRoom(this);

            Attach();
        }

        private void OnDestroy()
        {
            CombatRoot.UnregisterBossRoom(this);

            LevelRoot.Current?.UnregisterReverse(this);
        }

        public void Attach() => LevelRoot.Current?.RegisterReverse(this);

        public void Apply(WorldPolarity world)
        {
            bool black = world == WorldPolarity.Black;

            _left?.ApplyPolarity(black);
            _right?.ApplyPolarity(black);
        }

        public void FixedTick(float deltaTime)
        {
            if (Mathf.Approximately(_open, _target)) return;

            if (doorSpeed <= 0f) _open = _target;
            else _open = Mathf.MoveTowards(_open, _target, doorSpeed / Mathf.Max(0.01f, _span) * deltaTime);

            ApplyDoors();
        }

        public void CloseDoors() => _target = 0f;

        /// <summary>开门等于这场战斗结束：重打时战斗区要能再报一次，玩家死在房里那条路就走这里</summary>
        public void OpenDoors()
        {
            _target = 1f;

            if (!_cleared) _fightSent = false;
        }

        public void Clear()
        {
            _cleared = true;
            OpenDoors();
        }

        /// <summary>已击败的 Boss 房整间收掉：门、触发器一起消失，不留下打不开的墙</summary>
        public void Deactivate() => gameObject.SetActive(false);

        /// <summary>触发器只认 Player 层，所以进来的一定是玩家，不再按碰撞体反查</summary>
        public void OnPlayerEnter()
        {
            if (_cleared || !_armed || _onEnter == null) return;
            if (!_onEnter(this, BossRoomSignal.PlayerEntered)) return;

            _armed = false;
        }

        /// <summary>战斗区：一场战斗只让 Boss 开演一次，锁玩家输入也只这一次</summary>
        public void OnFightEnter()
        {
            if (_cleared || _fightSent || _onEnter == null) return;
            if (!_onEnter(this, BossRoomSignal.FightReached)) return;

            _fightSent = true;
        }

        /// <summary>退出进门触发器只重新上膛：战斗区的闩不能在这里拆，否则打到一半走回门口再进来会重演一遍</summary>
        public void OnPlayerExit()
        {
            if (_cleared) return;

            _armed = true;
        }

        private void CacheDoors()
        {
            if (leftDoor == null) leftDoor = transform.Find(LeftDoorName);
            if (rightDoor == null) rightDoor = transform.Find(RightDoorName);

            if (leftDoor == null || rightDoor == null)
            {
                Debug.LogWarning($"[BossRoom] 找不到 {LeftDoorName} / {RightDoorName} 子物体：这间房关不住人。");
                return;
            }

            _left = new DoorSlot(leftDoor);
            _right = new DoorSlot(rightDoor);

            _span = Mathf.Max(_left.Height, _right.Height);
        }

        /// <summary>触发器是子物体：就地补一个转发器，和敌人探测器同一套做法</summary>
        private void CacheTriggers()
        {
            BindTrigger(TriggerName, false);
            BindTrigger(FightTriggerName, true);
        }

        private void BindTrigger(string childName, bool fight)
        {
            Transform zone = transform.Find(childName);
            if (zone == null)
            {
                Debug.LogWarning($"[BossRoom] 找不到 {childName} 子物体：这一环永远不会触发。");
                return;
            }

            Collider2D trigger = zone.GetComponent<Collider2D>();
            if (trigger == null || !trigger.isTrigger)
            {
                Debug.LogWarning($"[BossRoom] {childName} 上没有触发器碰撞体（Is Trigger 未勾选）：这一环永远不会触发。");
                return;
            }

            BossRoomTrigger forwarder = zone.GetComponent<BossRoomTrigger>();
            if (forwarder == null) forwarder = zone.gameObject.AddComponent<BossRoomTrigger>();

            forwarder.Init(this, fight);
        }

        private void ApplyDoors()
        {
            _left?.Apply(_open);
            _right?.Apply(_open);
        }

        /// <summary>一扇门：场景里的位置与高度就是「关死」，open = 1 时缩到顶边</summary>
        private sealed class DoorSlot
        {
            private readonly Transform _door;
            private readonly SpriteRenderer _sprite;
            private readonly Color _closedColor;
            private readonly Vector3 _closedPosition;
            private readonly Vector3 _closedScale;

            public DoorSlot(Transform door)
            {
                _door = door;
                _closedPosition = door.localPosition;
                _closedScale = door.localScale;

                _sprite = door.GetComponent<SpriteRenderer>();
                _closedColor = _sprite != null ? _sprite.color : Color.white;

                float unit = _sprite != null && _sprite.sprite != null ? _sprite.sprite.bounds.size.y : 1f;

                Height = Mathf.Abs(_closedScale.y) * unit;
            }

            public float Height { get; }

            public void Apply(float open)
            {
                if (_door == null) return;

                Vector3 scale = _closedScale;
                scale.y = _closedScale.y * (1f - open);

                Vector3 position = _closedPosition;
                position.y += Height * open * 0.5f;

                _door.localScale = scale;
                _door.localPosition = position;
            }

            public void ApplyPolarity(bool black)
            {
                if (_sprite == null) return;

                _sprite.color = ColorInvert.Of(_closedColor, black);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Transform left = leftDoor != null ? leftDoor : transform.Find(LeftDoorName);
            Transform right = rightDoor != null ? rightDoor : transform.Find(RightDoorName);
            Transform zone = transform.Find(TriggerName);

            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);

            DrawClosedDoor(left);
            DrawClosedDoor(right);

            if (zone == null) return;

            Collider2D trigger = zone.GetComponent<Collider2D>();
            if (trigger is BoxCollider2D box) Gizmos.DrawWireCube(box.bounds.center, box.bounds.size);
        }

        private static void DrawClosedDoor(Transform door)
        {
            if (door == null) return;

            SpriteRenderer sprite = door.GetComponent<SpriteRenderer>();

            Vector2 unit = sprite != null && sprite.sprite != null ? sprite.sprite.bounds.size : Vector2.one;

            Vector3 size = new(
                Mathf.Abs(door.localScale.x) * unit.x,
                Mathf.Abs(door.localScale.y) * unit.y,
                0f);

            Gizmos.DrawWireCube(door.position, size);
        }
#endif
    }
}
