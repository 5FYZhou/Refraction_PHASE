using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>探针线框：位置与尺寸全部取自 BodyProbe 的几何，画出来的就是实际扫到的地方</summary>
    public static class ProbeGizmos
    {
        public static readonly Color GroundColor = new(1f, 0.85f, 0.2f, 0.95f);
        public static readonly Color WallColor = new(0.2f, 0.8f, 1f, 0.95f);
        public static readonly Color LedgeColor = new(1f, 0.4f, 0.75f, 0.95f);
        public static readonly Color HeadColor = new(0.65f, 0.4f, 1f, 0.95f);

        public static void Ground(in GroundProbeSettings probe, Vector2 bodyPos, float feetY) =>
            Ground(probe, bodyPos, feetY, GroundColor);

        public static void Ground(in GroundProbeSettings probe, Vector2 bodyPos, float feetY, Color color)
        {
            Vector2 start = BodyProbe.GroundCenter(bodyPos, feetY, probe);
            Vector2 end = start + Vector2.down * BodyProbe.GroundTravel(probe);

            Gizmos.color = color;
            Gizmos.DrawWireSphere(start, probe.radius);
            Gizmos.DrawWireSphere(end, probe.radius);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawLine(start + Vector2.left * probe.radius, end + Vector2.left * probe.radius);
            Gizmos.DrawLine(start + Vector2.right * probe.radius, end + Vector2.right * probe.radius);
        }

        public static void Wall(in WallProbeSettings probe, Vector2 bodyPos) =>
            Wall(probe, bodyPos, WallColor);

        /// <summary>两侧都画：逻辑只用朝向侧，但另一侧同样在扫，画出来才知道参数改没改到</summary>
        public static void Wall(in WallProbeSettings probe, Vector2 bodyPos, Color color)
        {
            Wall(probe, bodyPos, -1, color);
            Wall(probe, bodyPos, 1, color);
        }

        public static void Wall(in WallProbeSettings probe, Vector2 bodyPos, int side, Color color)
        {
            Vector2 origin = BodyProbe.WallOrigin(bodyPos, side, probe);
            Vector2 tip = origin + new Vector2(side, 0f) * probe.distance;

            Gizmos.color = color;
            Capsule(origin, probe.radius, probe.height);
            Capsule(tip, probe.radius, probe.height);
            Gizmos.DrawLine(origin, tip);
        }

        public static void Ledge(
            in GroundProbeSettings probe, Vector2 bodyPos, float feetY, float ahead, float depth, float radius) =>
            Ledge(probe, bodyPos, feetY, ahead, depth, radius, LedgeColor);

        public static void Ledge(
            in GroundProbeSettings probe, Vector2 bodyPos, float feetY, float ahead, float depth, float radius, Color color)
        {
            Gizmos.color = color;

            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 start = BodyProbe.LedgeCenter(bodyPos, feetY, side, probe, ahead, radius);
                Vector2 end = start + Vector2.down * BodyProbe.LedgeTravel(probe, depth);

                Gizmos.DrawWireSphere(start, radius);
                Gizmos.DrawWireSphere(end, radius);
                Gizmos.DrawLine(start, end);
            }
        }

        public static void Head(Vector2 center, float radius) => Head(center, radius, HeadColor);

        public static void Head(Vector2 center, float radius, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireSphere(center, radius);
        }

        /// <summary>竖直胶囊线框：上下两个圆 + 左右两条竖线；height 会先夹到不小于直径</summary>
        public static void Capsule(Vector2 center, float radius, float height)
        {
            float halfStraight = Mathf.Max(0f, height * 0.5f - radius);
            Vector2 top = center + Vector2.up * halfStraight;
            Vector2 bottom = center - Vector2.up * halfStraight;

            Gizmos.DrawWireSphere(top, radius);
            Gizmos.DrawWireSphere(bottom, radius);
            Gizmos.DrawLine(top + Vector2.left * radius, bottom + Vector2.left * radius);
            Gizmos.DrawLine(top + Vector2.right * radius, bottom + Vector2.right * radius);
        }
    }
}
