using Refraction.Generated;
using Refraction.Logic.Events;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Refraction.Logic.Input
{
    public class InputProvider
    {
        private const string KeyPathPrefix = "<Keyboard>/";

        private InputSys _input = new();
        private bool _inputEnabled;
        private bool _uiEnabled = true;

        private Vector2 _move;
        private bool _jump;
        private bool _dash;
        private bool _jumpHeld;
        private bool _crouchHeld;
        private bool _attack;
        private bool _attackHeld;
        private bool _charge;
        private bool _reverse;
        private bool _interact;
        private bool _mapHeld;

        private InputSnapshot _step;
        private bool _escPressed;

        public InputProvider() { }

        public void Init()
        {
            _input.Enable();
            EventBus<GameStateChanged>.Subscribe(OnGameStateChanged);
        }
        public void Dispose()
        {
            _input.Disable();
            _input.Dispose();
            EventBus<GameStateChanged>.Unsubscribe(OnGameStateChanged);
        }

        public void Tick()
        {
            TickPlayer();
            TickUi();
        }

        private void TickPlayer()
        {
            if (!_inputEnabled) return;
            _move = Vector2.ClampMagnitude(
                _input.Player.Move.ReadValue<Vector2>(),
                1f
            );
            _jump |= _input.Player.Jump.WasPressedThisFrame();
            _dash |= _input.Player.Dash.WasPressedThisFrame();
            _attack |= _input.Player.Attack.WasPressedThisFrame();
            _charge |= _input.Player.Charge.WasPressedThisFrame();
            _reverse |= _input.Player.Reverse.WasPressedThisFrame();
            _interact |= _input.Player.Interact.WasPressedThisFrame();

            _jumpHeld = _input.Player.Jump.IsPressed();
            _crouchHeld = _input.Player.Crouch.IsPressed();
            _attackHeld = _input.Player.Attack.IsPressed();
            // 目前禁止打开地图
            _mapHeld = false;
        }

        private void TickUi()
        {
            if (!_uiEnabled) return;

            _escPressed = _input.UI.Cancel.WasPressedThisFrame();
        }

        public InputSnapshot Snapshot => _step;

        public UIInputSnapshot UiSnapshot => new(_escPressed);

        // 清累计，否则同帧第二步再吃一次
        public void BeginStep()
        {
            _step = new(_move, _jump, _dash, _jumpHeld, _crouchHeld, _attack, _charge, _interact, _reverse, _attackHeld, _mapHeld);

            _jump = false;
            _dash = false;
            _attack = false;
            _charge = false;
            _reverse = false;
            _interact = false;
        }

        public void EndStep() => _step = default;
        
        public void OnGameStateChanged(GameStateChanged evt)
        {
            SetInputEnabled(evt.inputAllowed);
            SetUiEnabled(!evt.sceneBusy);
        }

        private void SetInputEnabled(bool enable)
        {
            if (_inputEnabled == enable) return;

            _inputEnabled = enable;

            if (!enable)
                Clear();
        }

        // 两个门别合并：暂停时玩家输入要关，Esc 还要能按
        private void SetUiEnabled(bool enable)
        {
            if (_uiEnabled == enable) return;

            _uiEnabled = enable;

            if (!enable) _escPressed = false;
        }

        public void Clear()
        {
            _move = Vector2.zero;
            _jump = false;
            _dash = false;
            _jumpHeld = false;
            _crouchHeld = false;
            _attack = false;
            _attackHeld = false;
            _charge = false;
            _reverse = false;
            _interact = false;
            _mapHeld = false;
            _step = default;
        }

        #region 按键
        public string GetKey(PlayerKeyTag tag)
        {
            InputAction action = ActionOf(tag);
            if (action == null) return null;

            string part = PartOf(tag);
            ReadOnlyArray<InputBinding> bindings = action.bindings;

            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding binding = bindings[i];
                if (!IsKeyboard(binding) || !MatchesPart(binding, part)) continue;

                string path = binding.effectivePath;

                return string.IsNullOrEmpty(path) ? null : path.Substring(path.LastIndexOf('/') + 1);
            }

            return null;
        }

        /// <summary>空键名=空路径，不触发</summary>
        public void SetKey(PlayerKeyTag tag, string keyName)
        {
            InputAction action = ActionOf(tag);
            if (action == null) return;

            string part = PartOf(tag);
            string path = string.IsNullOrEmpty(keyName) ? string.Empty : KeyPathPrefix + keyName;

            bool wasEnabled = action.enabled;
            if (wasEnabled) action.Disable();

            ReadOnlyArray<InputBinding> bindings = action.bindings;

            for (int i = 0; i < bindings.Count; i++)
            {
                if (!IsKeyboard(bindings[i]) || !MatchesPart(bindings[i], part)) continue;

                action.ApplyBindingOverride(i, path);
            }

            if (wasEnabled) action.Enable();
        }

        private InputAction ActionOf(PlayerKeyTag tag)
        {
            switch (tag)
            {
                case PlayerKeyTag.MoveUp:
                case PlayerKeyTag.MoveDown:
                case PlayerKeyTag.MoveLeft:
                case PlayerKeyTag.MoveRight:
                    return _input.Player.Move;
                case PlayerKeyTag.Jump:
                    return _input.Player.Jump;
                case PlayerKeyTag.Dash:
                    return _input.Player.Dash;
                case PlayerKeyTag.Attack:
                    return _input.Player.Attack;
                case PlayerKeyTag.Crouch:
                    return _input.Player.Crouch;
                case PlayerKeyTag.Charge:
                    return _input.Player.Charge;
                case PlayerKeyTag.Reverse:
                    return _input.Player.Reverse;
                case PlayerKeyTag.Interact:
                    return _input.Player.Interact;
                default:
                    return null;
            }
        }

        private static string PartOf(PlayerKeyTag tag)
        {
            switch (tag)
            {
                case PlayerKeyTag.MoveUp: return "up";
                case PlayerKeyTag.MoveDown: return "down";
                case PlayerKeyTag.MoveLeft: return "left";
                case PlayerKeyTag.MoveRight: return "right";
                default: return null;
            }
        }

        private static bool IsKeyboard(in InputBinding binding)
        {
            return binding.path != null && binding.path.StartsWith(KeyPathPrefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesPart(in InputBinding binding, string part)
        {
            if (part == null) return !binding.isPartOfComposite;

            return binding.isPartOfComposite && string.Equals(binding.name, part, StringComparison.OrdinalIgnoreCase);
        }
        #endregion
    }
}
