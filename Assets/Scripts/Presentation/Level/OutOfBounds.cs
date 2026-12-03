using Refraction.Presentation.Actor;
using UnityEngine;

namespace Refraction.Presentation.Level
{
    /// <summary>出界触发器：玩家身体进入即按出界处理，摆放与图层跟其他关卡边界一致即可</summary>
    /// <remarks>只认 Enter 不认 Stay：回落脚点若恰在圈内也不会每个物理步重复扣血；扣血与回退共用 PlayerController.FallOut，与 Y 值兜底同一条路</remarks>
    public sealed class OutOfBounds : MonoBehaviour
    {
        private Collider2D _playerBody;
        private PlayerController _player;

        private void Awake()
        {
            Collider2D zone = GetComponent<Collider2D>();

            if (zone == null)
            {
                Debug.LogWarning($"[OutOfBounds] {name} 上没有 Collider2D，玩家掉进来也不会判定出界。");
                return;
            }

            if (zone.isTrigger) return;

            zone.isTrigger = true;
            Debug.LogWarning($"[OutOfBounds] {name} 的碰撞体不是 Trigger，已临时改成 Trigger；请在 Inspector 里勾上，否则它会挡住玩家。");
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null) return;

            if (_player == null) ResolvePlayer(other);

            if (_player == null || other != _playerBody) return;

            _player.FallOut();
        }

        /// <summary>玩家身体碰撞体是恒定的：只解析一次，之后只做引用比较；HurtCollider 之类的子碰撞体不算</summary>
        private void ResolvePlayer(Collider2D other)
        {
            MoveMotor motor = other.GetComponentInParent<MoveMotor>();

            if (motor == null || motor.BodyCollider != other) return;

            _player = motor.GetComponentInParent<PlayerController>();
            _playerBody = motor.BodyCollider;
        }
    }
}
