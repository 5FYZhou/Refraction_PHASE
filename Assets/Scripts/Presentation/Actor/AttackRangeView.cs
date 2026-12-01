using UnityEngine;

namespace Refraction.Presentation.Actor
{
    /// <summary>把判定盒画成半透明网格：攻击开始闪一下再淡出</summary>
    /// <remarks>网格顶点落在盒的局部空间并挂成子物体，跟着盒转向；没碰撞体或没着色器时全部方法空转</remarks>
    public sealed class AttackRangeView
    {
        private const string RangeName = "RangeFlash";

        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly MeshRenderer _renderer;
        private readonly Color _color;

        private float _duration;
        private float _left;

        public AttackRangeView(Collider2D zone, Color color)
        {
            if (zone == null) return;

            _color = color;
            _mesh = BuildMesh(zone);

            Shader shader = Shader.Find("Sprites/Default");

            if (shader == null || _mesh == null) return;

            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            if (_material.HasProperty("_MainTex")) _material.mainTexture = Texture2D.whiteTexture;

            GameObject go = new(RangeName) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(zone.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;

            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.sortingOrder = 30000;
            _renderer.enabled = false;
        }

        /// <summary>亮起并按 duration 秒淡出；duration ≤ 0 表示一直亮到 Hide</summary>
        public void Flash(float duration)
        {
            _duration = Mathf.Max(0f, duration);
            _left = _duration;

            SetAlpha(1f);
        }

        public void Hide()
        {
            _left = 0f;

            SetAlpha(0f);
        }

        public void Tick(float deltaTime)
        {
            if (_renderer == null || _left <= 0f) return;

            _left -= deltaTime;

            SetAlpha(_left <= 0f ? 0f : _left / _duration);
        }

        public void Dispose()
        {
            if (_renderer != null) Object.Destroy(_renderer.gameObject);

            if (_material != null) Object.Destroy(_material);
            if (_mesh != null) Object.Destroy(_mesh);
        }

        private void SetAlpha(float alpha)
        {
            if (_renderer == null) return;

            Color color = _color;
            color.a *= alpha;

            _material.color = color;
            _renderer.enabled = alpha > 0f;
        }

        private static Mesh BuildMesh(Collider2D zone)
        {
            Mesh mesh = zone.CreateMesh(false, false);

            if (mesh == null || mesh.vertexCount < 3) return null;

            mesh.hideFlags = HideFlags.HideAndDontSave;

            Rebase(mesh, zone);

            return mesh;
        }

        /// <summary>CreateMesh 的顶点落在 Rigidbody2D 空间（没挂则是世界空间），挂到盒下面之前必须换回局部空间</summary>
        private static void Rebase(Mesh mesh, Collider2D zone)
        {
            Vector3[] points = mesh.vertices;
            Rigidbody2D body = zone.attachedRigidbody;
            Transform box = zone.transform;

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 world = body != null ? body.transform.TransformPoint(points[i]) : points[i];
                points[i] = box.InverseTransformPoint(world);
            }

            mesh.vertices = points;
            mesh.RecalculateBounds();
        }
    }
}
