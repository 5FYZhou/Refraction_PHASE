using UnityEngine;

namespace Refraction.Presentation
{
    /// <summary>无状态物理探针：几何、圆扫 / 胶囊扫、法线与距离过滤、贴地纠偏都只在这里算，命中缓冲由调用方给</summary>
    /// <remarks>四个 motor 共用同一份算术，探针画在哪、扫到哪、贴回多少只有一个出处；自身与触发器一律不算阻挡</remarks>
    public static class BodyProbe
    {
        private const float StartOverlap = 0.001f;
        private const float ClearBottomInset = 0.05f;
        private const float ClearSideScale = 0.9f;

        #region 几何
        /// <summary>地面探圆的起始圆心：圆底边正好落在脚底上方 lift 处</summary>
        public static Vector2 GroundCenter(Vector2 bodyPos, float feetY, in GroundProbeSettings probe) =>
            new(bodyPos.x, feetY + probe.lift + probe.radius);

        public static float GroundTravel(in GroundProbeSettings probe) => probe.lift + probe.distance;

        public static Vector2 LedgeCenter(
            Vector2 bodyPos, float feetY, int side, in GroundProbeSettings probe, float ahead, float radius) =>
            new(bodyPos.x + ahead * side, feetY + probe.lift + radius);

        public static float LedgeTravel(in GroundProbeSettings probe, float depth) => probe.lift + depth;

        public static Vector2 WallOrigin(Vector2 bodyPos, int side, in WallProbeSettings probe) =>
            bodyPos + new Vector2(probe.origin.x * side, probe.origin.y);

        public static Vector2 WallSize(in WallProbeSettings probe) =>
            new(probe.radius * 2f, Mathf.Max(probe.height, probe.radius * 2f));
        #endregion

        #region 采样
        /// <summary>向下圆扫地面：只认坡度以内的朝上面，取最近命中。gap 正=悬空，负=陷入</summary>
        public static bool Ground(
            Vector2 bodyPos,
            float feetY,
            in GroundProbeSettings probe,
            Transform self,
            RaycastHit2D[] hits,
            out RaycastHit2D hit,
            out float gap)
        {
            Vector2 center = GroundCenter(bodyPos, feetY, probe);

            int count = Physics2D.CircleCastNonAlloc(
                center, probe.radius, Vector2.down, hits,
                GroundTravel(probe), probe.layerMask);

            float minUp = Mathf.Cos(probe.maxSlopeAngle * Mathf.Deg2Rad);
            float nearest = float.MaxValue;

            hit = default;
            gap = 0f;

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D other = hits[i];

                if (!Accept(other, self)) continue;
                if (Vector2.Dot(other.normal, Vector2.up) < minUp) continue;
                if (other.distance >= nearest) continue;

                nearest = other.distance;
                hit = other;
            }

            if (hit.collider == null) return false;

            gap = nearest - probe.lift;
            return true;
        }

        /// <summary>沿 side 的胶囊扫墙：只认基本正对角色的面，取最近命中。side 为 -1/1，探针与方向都随它镜像</summary>
        public static bool Wall(
            Vector2 bodyPos,
            int side,
            in WallProbeSettings probe,
            Transform self,
            RaycastHit2D[] hits,
            out RaycastHit2D hit)
        {
            Vector2 origin = WallOrigin(bodyPos, side, probe);
            Vector2 dir = new(side, 0f);

            int count = Physics2D.CapsuleCastNonAlloc(
                origin, WallSize(probe), CapsuleDirection2D.Vertical, 0f, dir,
                hits, probe.distance, probe.layerMask);

            float minFacing = Mathf.Cos(probe.maxTiltAngle * Mathf.Deg2Rad);
            float nearest = float.MaxValue;

            hit = default;

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D other = hits[i];

                if (!Accept(other, self)) continue;
                if (Vector2.Dot(other.normal, -dir) < minFacing) continue;
                if (other.distance >= nearest) continue;

                nearest = other.distance;
                hit = other;
            }

            return hit.collider != null;
        }

        /// <summary>向下圆扫悬崖：前方这个深度内没有任何朝上的面才算悬崖，平台侧壁不算</summary>
        public static bool Ledge(
            Vector2 bodyPos,
            float feetY,
            int side,
            in GroundProbeSettings probe,
            float ahead,
            float depth,
            float radius,
            Transform self,
            RaycastHit2D[] hits)
        {
            Vector2 center = LedgeCenter(bodyPos, feetY, side, probe, ahead, radius);

            int count = Physics2D.CircleCastNonAlloc(
                center, radius, Vector2.down, hits,
                LedgeTravel(probe, depth), probe.layerMask);

            float minUp = Mathf.Cos(probe.maxSlopeAngle * Mathf.Deg2Rad);

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];

                if (!Accept(hit, self)) continue;
                if (Vector2.Dot(hit.normal, Vector2.up) < minUp) continue;

                return false;
            }

            return true;
        }

        /// <summary>细射线向下定一个可站面：只认朝上面，与起点重叠的面（distance≈0，多半是墙侧）直接丢，取最高的那个</summary>
        public static bool RayStand(
            Vector2 origin,
            float distance,
            in GroundProbeSettings probe,
            Transform self,
            RaycastHit2D[] hits,
            out RaycastHit2D hit)
        {
            int count = Physics2D.RaycastNonAlloc(origin, Vector2.down, hits, distance, probe.layerMask);

            float minUp = Mathf.Cos(probe.maxSlopeAngle * Mathf.Deg2Rad);
            float nearest = float.MaxValue;

            hit = default;

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D other = hits[i];

                if (!Accept(other, self)) continue;
                if (other.distance <= StartOverlap) continue;
                if (Vector2.Dot(other.normal, Vector2.up) < minUp) continue;
                if (other.distance >= nearest) continue;

                nearest = other.distance;
                hit = other;
            }

            return hit.collider != null;
        }

        /// <summary>身体净空盒：盒底抬一点避开地面、横向收一点容忍贴墙，盒里有实体就站不住</summary>
        public static bool BodyClear(
            Vector2 feet,
            Vector2 size,
            Transform self,
            Collider2D[] overlaps,
            LayerMask mask)
        {
            float width = size.x * ClearSideScale;
            float height = size.y - ClearBottomInset;

            if (width <= 0f || height <= 0f) return true;

            Vector2 center = new(feet.x, feet.y + ClearBottomInset + height * 0.5f);

            int count = Physics2D.OverlapBoxNonAlloc(center, new Vector2(width, height), 0f, overlaps, mask);

            for (int i = 0; i < count; i++)
            {
                Collider2D col = overlaps[i];

                if (col == null || col.isTrigger || col.transform.IsChildOf(self)) continue;

                return false;
            }

            return true;
        }

        /// <summary>两点之间的直线视线：中间有实体就算穿墙，落点直接作废</summary>
        public static bool ClearPath(Vector2 from, Vector2 to, LayerMask mask, Transform self, RaycastHit2D[] hits)
        {
            int count = Physics2D.LinecastNonAlloc(from, to, hits, mask);

            for (int i = 0; i < count; i++)
            {
                if (Accept(hits[i], self)) return false;
            }

            return true;
        }

        /// <summary>向上圆扫头顶：中途只要有阻挡就站不起来。origin 已抬过一个 radius，圆底贴着蹲姿头顶</summary>
        public static bool HeadClear(
            Vector2 origin,
            float distance,
            in HeadProbeSettings probe,
            Transform self,
            RaycastHit2D[] hits)
        {
            int count = Physics2D.CircleCastNonAlloc(
                origin, probe.radius, Vector2.up, hits, distance, probe.layerMask);

            for (int i = 0; i < count; i++)
            {
                if (Accept(hits[i], self)) return false;
            }

            return true;
        }
        #endregion

        /// <summary>贴回地面：偏差在死区内跳过，只改 y 与竖直速度，水平速度不动</summary>
        public static void Settle(
            Rigidbody2D body,
            float gap,
            float skin,
            float deadZone,
            bool snap,
            bool gravity)
        {
            if (!snap) return;

            float error = gap - skin;   // 正=悬空要下移，负=陷入要上抬

            if (Mathf.Abs(error) > deadZone)
            {
                Vector2 pos = body.position;
                pos.y -= error;
                body.position = pos;
            }

            if (gravity && body.velocity.y != 0f)
            {
                Vector2 velocity = body.velocity;
                body.velocity = new Vector2(velocity.x, 0f);
            }
        }

        #region 量体
        public static Vector2 ColliderSize(Collider2D col)
        {
            switch (col)
            {
                case CapsuleCollider2D capsule: return capsule.size;
                case BoxCollider2D box: return box.size;
                case CircleCollider2D circle: return Vector2.one * (circle.radius * 2f);
                default: return Vector2.one;
            }
        }

        public static Vector2 ColliderOffset(Collider2D col)
        {
            switch (col)
            {
                case CapsuleCollider2D capsule: return capsule.offset;
                case BoxCollider2D box: return box.offset;
                case CircleCollider2D circle: return circle.offset;
                default: return Vector2.zero;
            }
        }

        /// <summary>碰撞体最低点相对根节点的局部高度（未乘缩放）；未知形状退回世界包围盒，宁可差一点也别把方向算反</summary>
        public static float ColliderBottom(Collider2D col, Transform self)
        {
            switch (col)
            {
                case CapsuleCollider2D capsule: return capsule.offset.y - capsule.size.y * 0.5f;
                case BoxCollider2D box: return box.offset.y - box.size.y * 0.5f;
                case CircleCollider2D circle: return circle.offset.y - circle.radius;
                default:
                    return col != null ? col.bounds.min.y - self.position.y : -1f;
            }
        }

        /// <summary>碰撞体最高点相对根节点的局部高度（未乘缩放）；改分支时必须与 ColliderBottom 同步，否则身高会算错</summary>
        public static float ColliderTop(Collider2D col, Transform self)
        {
            switch (col)
            {
                case CapsuleCollider2D capsule: return capsule.offset.y + capsule.size.y * 0.5f;
                case BoxCollider2D box: return box.offset.y + box.size.y * 0.5f;
                case CircleCollider2D circle: return circle.offset.y + circle.radius;
                default:
                    return col != null ? col.bounds.max.y - self.position.y : 1f;
            }
        }
        #endregion

        private static bool Accept(RaycastHit2D hit, Transform self) =>
            hit.collider != null
            && !hit.collider.isTrigger
            && !hit.collider.transform.IsChildOf(self);    }
}
