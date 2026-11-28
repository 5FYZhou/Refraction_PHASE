using Refraction.Presentation.Actor;
using UnityEngine;

namespace Refraction.Presentation.Combat
{
    /// <summary>进门触发器上的转发器：Trigger 是子物体，触发器消息只送到碰撞体所在的那个 GameObject</summary>
    public sealed class BossRoomTrigger : MonoBehaviour
    {
        private BossRoom _owner;

        public void Init(BossRoom owner) => _owner = owner;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other != null && other.gameObject.layer == 7)
                if (_owner != null) _owner.OnPlayerEnter();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other != null && other.gameObject.layer == 7
                )
                if (_owner != null) _owner.OnPlayerExit();
        }
    }
}
