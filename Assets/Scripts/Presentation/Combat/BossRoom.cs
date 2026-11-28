using Refraction.Presentation.Actor;
using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>Boss 房：左右两扇门 + 进门触发器，开战砸门锁人，打完升门放行</summary>
    /// <remarks>门在场景里按「开着」的高度摆，关门就是两扇门各下移 doorDrop；碰撞体跟着门走，所以不用开关碰撞体</remarks>
    public sealed class BossRoom : MonoBehaviour, IBossRoom
    {
        private const string LeftDoorName = "DoorLeft";
        private const string RightDoorName = "DoorRight";
        private const string TriggerName = "Trigger";

        [Tooltip("这间房的 Boss（实现 IManagedBoos）：直接拖场景里那只。留空 = 这间房永远不开战。")]
        [SerializeField]
        private MonoBehaviour boss;

        [Tooltip("左门：留空按名字找 DoorLeft。")]
        [SerializeField]
        private Transform leftDoor;

        [Tooltip("右门：留空按名字找 DoorRight。")]
        [SerializeField]
        private Transform rightDoor;

        [Tooltip("关门时每扇门下移的距离（单位）：按门的实际高度填，填小了会留缝，玩家能从缝里挤出去。")]
        [Min(0f)]
        [SerializeField]
        private float doorDrop = 4.4f;

        [Tooltip("门的升降速度（单位/秒）：0 = 瞬间到位。")]
        [Min(0f)]
        [SerializeField]
        private float doorSpeed = 14f;

        private BossRoomEnterHandler _onEnter;
        private Vector3 _leftOpen;
        private Vector3 _rightOpen;
        private float _closed;
        private float _target;
        private bool _armed = true;
        private bool _cleared;

        public IManagedBoss Boss => boss as IManagedBoss;

        private void Awake()
        {
            CacheDoors();
            CacheTrigger();
            Boss.Active(false);
        }

        private void Start() => _onEnter = CombatRoot.RegisterBossRoom(this);

        private void OnDestroy() => CombatRoot.UnregisterBossRoom(this);

        public void FixedTick(float deltaTime)
        {
            if (Mathf.Approximately(_closed, _target)) return;

            if (doorSpeed <= 0f) _closed = _target;
            else
            {
                float span = Mathf.Max(0.01f, doorDrop);

                _closed = Mathf.MoveTowards(_closed, _target, doorSpeed / span * deltaTime);
            }

            ApplyDoors();
        }

        public void CloseDoors() => _target = 1f;

        public void OpenDoors() => _target = 0f;

        public void Clear()
        {
            _cleared = true;
            OpenDoors();
        }

        /// <summary>触发器只认 Player 层，所以进来的一定是玩家，不再按碰撞体反查</summary>
        public void OnPlayerEnter()
        {
            if (_cleared || !_armed || _onEnter == null) return;

            _armed = false;
            _onEnter(this);
        }

        /// <summary>退出去重新上膛：玩家死在房里、复活在门外时，靠这一步才能再进一次</summary>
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

            _leftOpen = leftDoor.localPosition;
            _rightOpen = rightDoor.localPosition;
        }

        /// <summary>触发器是子物体：就地补一个转发器，和敌人探测器同一套做法</summary>
        private void CacheTrigger()
        {
            Transform zone = transform.Find(TriggerName);
            if (zone == null)
            {
                Debug.LogWarning($"[BossRoom] 找不到 {TriggerName} 子物体：这间房的 Boss 永远不会出场。");
                return;
            }

            Collider2D trigger = zone.GetComponent<Collider2D>();
            if (trigger == null || !trigger.isTrigger)
            {
                Debug.LogWarning($"[BossRoom] {TriggerName} 上没有触发器碰撞体（Is Trigger 未勾选）：这间房的 Boss 永远不会出场。");
                return;
            }

            BossRoomTrigger forwarder = zone.GetComponent<BossRoomTrigger>();
            if (forwarder == null) forwarder = zone.gameObject.AddComponent<BossRoomTrigger>();

            forwarder.Init(this);
        }

        private void ApplyDoors()
        {
            Vector3 offset = Vector3.down * (doorDrop * _closed);

            if (leftDoor != null) leftDoor.localPosition = _leftOpen + offset;
            if (rightDoor != null) rightDoor.localPosition = _rightOpen + offset;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Transform left = leftDoor != null ? leftDoor : transform.Find(LeftDoorName);
            Transform right = rightDoor != null ? rightDoor : transform.Find(RightDoorName);
            Transform zone = transform.Find(TriggerName);

            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);

            if (left != null) Gizmos.DrawLine(left.position, left.position + Vector3.down * doorDrop);
            if (right != null) Gizmos.DrawLine(right.position, right.position + Vector3.down * doorDrop);

            if (zone == null) return;

            Collider2D trigger = zone.GetComponent<Collider2D>();
            if (trigger is BoxCollider2D box) Gizmos.DrawWireCube(box.bounds.center, box.bounds.size);
        }
#endif
    }
}
