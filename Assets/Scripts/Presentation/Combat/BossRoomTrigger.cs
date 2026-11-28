using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>房间触发器上的转发器：Trigger / FightTrigger 都是子物体，消息只送到碰撞体所在的 GameObject</summary>
    public sealed class BossRoomTrigger : MonoBehaviour
    {
        private const int PlayerLayer = 7;

        private BossRoom _owner;
        private bool _fight;

        public void Init(BossRoom owner, bool fight)
        {
            _owner = owner;
            _fight = fight;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_owner == null || other == null || other.gameObject.layer != PlayerLayer) return;

            if (_fight) _owner.OnFightEnter();
            else _owner.OnPlayerEnter();
        }

        /// <summary>重打时人可能已经站在战斗区里（复活点在房内），等不到 Enter，靠停留补报</summary>
        private void OnTriggerStay2D(Collider2D other)
        {
            if (!_fight || _owner == null || other == null || other.gameObject.layer != PlayerLayer) return;

            _owner.OnFightEnter();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (_owner == null || _fight || other == null || other.gameObject.layer != PlayerLayer) return;

            _owner.OnPlayerExit();
        }
    }
}
