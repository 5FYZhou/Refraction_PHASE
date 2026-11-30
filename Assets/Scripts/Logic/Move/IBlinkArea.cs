using UnityEngine;

namespace Refraction.Logic.Move
{
    /// <summary>瞬移落点约束：战斗区域是表现层的触发器，逻辑层只拿这个窄接口</summary>
    public interface IBlinkArea
    {
        /// <summary>把落点收进区域（已按身体半径内缩）；没有区域时原样返回</summary>
        Vector2 Clamp(Vector2 point);
    }
}
