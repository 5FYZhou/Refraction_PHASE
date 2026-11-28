using UnityEngine;
using UnityEngine.Rendering;

namespace Refraction.Presentation.Effects
{
    /// <summary>攻击范围预警：把前方那块矩形铺成半透明红色网格，按次数闪烁，Hide 立刻熄灭</summary>
    /// <remarks>网格是 1×1 单元，宽高与位置每帧按世界矩形反算——敌人转身翻的是根节点 localScale，
    /// 挂在下面再用局部坐标算会翻两次</remarks>
    public sealed class AttackRangeFlash
    {
        private const string ShaderName = "Sprites/Default";
        private const string FallbackShaderName = "Unlit/Color";
        private const string FlashName = "AttackRangeFlash";
        private const int SortingOrder = 29999;

        private static readonly Color FlashColor = new(1f, 0.15f, 0.15f, 0.42f);

        private readonly GameObject _flash;
        private readonly Transform _rect;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly float _z;

        private int _count;
        private float _onTime;
        private float _interval;
        private float _elapsed = -1f;

        public AttackRangeFlash(Transform owner)
        {
            if (owner == null) return;

            Shader shader = Shader.Find(ShaderName);
            if (shader == null) shader = Shader.Find(FallbackShaderName);

            if (shader == null)
            {
                Debug.LogWarning($"[AttackRangeFlash] 找不到 {ShaderName} 与 {FallbackShaderName}：前摇红框不会显示。");
                return;
            }

            _z = owner.position.z;
            _mesh = BuildQuad();
            _mesh.hideFlags = HideFlags.HideAndDontSave;

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = FlashColor };
            if (_material.HasProperty("_MainTex")) _material.mainTexture = Texture2D.whiteTexture;

            _flash = new GameObject(FlashName);
            _rect = _flash.transform;
            _rect.SetParent(owner, false);
            _flash.AddComponent<MeshFilter>().sharedMesh = _mesh;

            MeshRenderer renderer = _flash.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = SortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _flash.SetActive(false);
        }

        public bool Blinking => _elapsed >= 0f;

        /// <summary>每帧按世界矩形摆放：位置直接给世界坐标，长宽按父级缩放反算，朝向翻转不会把框甩到另一侧</summary>
        public void Place(Vector2 center, Vector2 size)
        {
            if (_rect == null) return;

            if (size.x <= 0f || size.y <= 0f) return;

            _rect.position = new Vector3(center.x, center.y, _z);

            Vector3 parent = _rect.parent != null ? _rect.parent.lossyScale : Vector3.one;

            _rect.localScale = new Vector3(
                size.x / Mathf.Max(1e-4f, Mathf.Abs(parent.x)),
                size.y / Mathf.Max(1e-4f, Mathf.Abs(parent.y)),
                1f);
        }

        /// <summary>从头开始闪：亮 onTime、灭 interval，重复 count 次；0 次等于不闪</summary>
        public void StartBlink(int count, float onTime, float interval)
        {
            if (_flash == null || count <= 0)
            {
                Hide();
                return;
            }

            _count = count;
            _onTime = Mathf.Max(0f, onTime);
            _interval = Mathf.Max(0f, interval);
            _elapsed = 0f;

            SetVisible(_onTime > 0f);
        }

        /// <summary>按帧推进闪烁相位：闪完自动熄灭，外部要提前掐断直接调 Hide</summary>
        public void Tick(float deltaTime)
        {
            if (_flash == null || _elapsed < 0f) return;

            _elapsed += deltaTime;

            float cycle = _onTime + _interval;
            if (cycle <= 0f)
            {
                Hide();
                return;
            }

            int index = (int)(_elapsed / cycle);
            if (index >= _count)
            {
                Hide();
                return;
            }

            SetVisible(_elapsed - index * cycle < _onTime);
        }

        public void Hide()
        {
            _elapsed = -1f;

            if (_flash != null && _flash.activeSelf) _flash.SetActive(false);
        }

        public void Dispose()
        {
            Kill(_flash);
            Kill(_mesh);
            Kill(_material);
        }

        private void SetVisible(bool visible)
        {
            if (_flash.activeSelf != visible) _flash.SetActive(visible);
        }

        private static Mesh BuildQuad()
        {
            Mesh mesh = new()
            {
                vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(0.5f, -0.5f, 0f),
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };

            mesh.RecalculateBounds();

            return mesh;
        }

        private static void Kill(Object target)
        {
            if (target == null) return;

            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }
    }
}
