using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

namespace Refraction.Presentation.CameraRig
{
    /// <summary>一间镜头房间：形状给 Confiner2D，优先级给选块器，vcam 留空则由 rig 按模板生成</summary>
    /// <remarks>第一个 bound 的 vcam 是场景里手摆的那台；注册走 OnEnable / OnDisable，别用 FindObjectsOfType</remarks>
    public sealed class CameraBound : MonoBehaviour
    {
        private static readonly List<CameraBound> Registry = new();

        [Tooltip("重叠时优先级高的胜出；同级取进入更深的。")]
        [SerializeField] private int priority;

        [Tooltip("该块的相机。第一块填场景手摆的那台，其余留空由 rig 生成。")]
        [SerializeField] private CinemachineVirtualCameraBase vcam;

        [Tooltip("限位形状：PolygonCollider2D 或 CompositeCollider2D，留空则取本物体上的。")]
        [SerializeField] private Collider2D shape;

        public static IReadOnlyList<CameraBound> All => Registry;

        public int Priority { get => priority; set => priority = value; }

        public CinemachineVirtualCameraBase Vcam { get => vcam; set => vcam = value; }

        public Collider2D Shape { get => shape; set => shape = value; }

        private void Awake()
        {
            if (shape == null) ResolveShape();
        }

        private void OnEnable()
        {
            if (!Registry.Contains(this)) Registry.Add(this);
        }

        private void OnDisable() => Registry.Remove(this);

        private void OnValidate()
        {
            if (shape == null) ResolveShape();
            if (shape == null || !(shape is PolygonCollider2D || shape is CompositeCollider2D))
                Debug.LogWarning($"[CameraBound] {name} 需要 PolygonCollider2D 或 CompositeCollider2D。", this);
        }

        public bool Contains(Vector2 point)
        {
            Collider2D s = shape;
            return s != null && s.enabled && s.OverlapPoint(point);
        }

        /// <summary>正 = 内部内切半径（上限 maxDepth），负 = 到边界的外部距离；ClosestPoint 对内恒返回原点，内部只能采样</summary>
        public float Depth(Vector2 point, float maxDepth)
        {
            Collider2D s = shape;
            if (s == null || !s.enabled) return float.NegativeInfinity;

            if (!s.OverlapPoint(point)) return -Vector2.Distance(point, s.ClosestPoint(point));
            if (maxDepth <= 0f) return 1f;

            float lo = 0f;
            float hi = maxDepth;
            for (int i = 0; i < 4; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (DeepEnough(point, mid)) lo = mid;
                else hi = mid;
            }

            return lo;
        }

        private bool DeepEnough(Vector2 point, float depth)
        {
            Collider2D s = shape;
            Vector2 dx = new(depth, 0f);
            Vector2 dy = new(0f, depth);
            return s.OverlapPoint(point + dx) && s.OverlapPoint(point - dx)
                && s.OverlapPoint(point + dy) && s.OverlapPoint(point - dy);
        }

        private void ResolveShape()
        {
            CompositeCollider2D composite = GetComponent<CompositeCollider2D>();
            if (composite != null)
            {
                shape = composite;
                return;
            }

            shape = GetComponent<PolygonCollider2D>();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Collider2D s = shape;
            if (s == null) return;

            Gizmos.color = new Color(0.35f, 0.7f, 1f, 0.8f);

            PolygonCollider2D poly = s as PolygonCollider2D;
            if (poly == null)
            {
                Gizmos.DrawWireCube(s.bounds.center, s.bounds.size);
                return;
            }

            Vector2[] pts = poly.points;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 a = poly.transform.TransformPoint(pts[i]);
                Vector2 b = poly.transform.TransformPoint(pts[(i + 1) % pts.Length]);
                Gizmos.DrawLine(a, b);
            }
        }
#endif
    }
}
