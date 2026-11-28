#if UNITY_EDITOR
using Refraction.Presentation.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Refraction.Presentation.Debugging
{
    /// <summary>编辑器专用：按 T 把当前正在打的那只 Boss 血量打空，跳过战斗直接验开门与收场</summary>
    /// <remarks>整份文件包在 UNITY_EDITOR 里；只在开战中生效，房间还没放 Boss 或已经收场时按键都空转</remarks>
    public sealed class BossKillHotkey : MonoBehaviour, ISceneRoot, IRenderTicked
    {
        private const string HostName = "[BossKillHotkey]";

        public int Order => SceneOrder.World;

        private GameRoot _root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (FindObjectOfType<BossKillHotkey>() != null) return;

            GameObject go = new(HostName);
            DontDestroyOnLoad(go);
            go.AddComponent<BossKillHotkey>();
        }

        private void Start()
        {
            _root = GameRoot.Instance;
            _root.RegisterSceneRoot(this);
        }

        private void OnDestroy()
        {
            if (_root != null) _root.UnregisterSceneRoot(this);
        }

        public void Attach() { }

        public void RenderTick(float deltaTime)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.tKey.wasPressedThisFrame) return;

            CombatRoot combat = GameRoot.Instance != null ? GameRoot.Instance.Combat : null;

            combat?.FightBoss?.DebugKill();
        }
    }
}
#endif
