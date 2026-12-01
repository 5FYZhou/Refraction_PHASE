using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>地面探测参数：圆形射线从脚下向下扫，只归表现层，逻辑层不感知</summary>
    [System.Serializable]
    public sealed class GroundProbeSettings
    {
        [Tooltip("探测圆最低点相对脚底（View/Bottom）的高度。\n留一点余量起扫：脚陷进地面几厘米时，探针不会从地面内部开始扫（那样会扫出空结果，人被判成离地）。")]
        [Min(0f)]
        public float lift = 0.06f;

        [Tooltip("探圆半径")]
        [Min(0.01f)]
        public float radius = 0.42f;

        [Tooltip("脚底以下多深以内还算踩地：探针最远扫到脚底下方这个距离。\n同时也是贴地吸附允许一帧拉回的最大悬空量。")]
        [Min(0f)]
        public float distance = 0.08f;

        [Tooltip("能站立的最大坡度。倾角超过这个值的面不算地面（斜坡可以，竖直墙面不行）。")]
        [Range(0f, 89f)]
        public float maxSlopeAngle = 50f;

        [Tooltip("地面所在的层。")]
        public LayerMask layerMask = ~0;
    }

    /// <summary>墙面探测参数：胶囊射线沿朝向扫，origin.x 与扫描方向都随朝向镜像，少镜像一边就只剩单向探墙</summary>
    [System.Serializable]
    public sealed class WallProbeSettings
    {
        [Tooltip("探测胶囊的中心，相对角色根节点的偏移。\nx 随角色朝向镜像")]
        public Vector2 origin = Vector2.zero;

        [Tooltip("胶囊半径")]
        [Min(0.01f)]
        public float radius = 0.28f;

        [Tooltip("胶囊总高。建议小于角色身高，否则下滑时会刮到地面误判成墙。")]
        [Min(0.02f)]
        public float height = 0.8f;

        [Tooltip("沿角色面向方向探查的距离。")]
        [Min(0f)]
        public float distance = 0.06f;

        [Tooltip("墙面法线与朝向方向允许的最大夹角。\n超过这个角度的面（斜坡、地面）不算墙。")]
        [Range(0f, 89f)]
        public float maxTiltAngle = 30f;

        [Tooltip("墙所在的层。")]
        public LayerMask layerMask = ~0;
    }

    /// <summary>头顶探测参数：圆形射线从蹲姿头顶扫到站姿头顶，用来判断松开下蹲后能不能站起</summary>
    [System.Serializable]
    public sealed class HeadProbeSettings
    {
        [Tooltip("探测圆的半径。取接近身体半宽的数值，太小会漏掉窄梁，太大会在门框边上误判。")]
        [Min(0.01f)]
        public float radius = 0.42f;

        [Tooltip("探测圆的偏移，相对蹲姿头顶（圆心已经自动抬了一个 radius，所以 0 = 圆底正好贴蹲姿头顶）。\nx 随角色朝向镜像，y 向上为正；填负数等于把起扫点往下挪，会让上端漏检。")]
        public Vector2 offset = Vector2.zero;

        [Tooltip("阻挡站立的层。玩家自己那层可以放进来，自身的碰撞体会被代码排除。")]
        public LayerMask layerMask = ~0;
    }
}
