using System.Collections.Generic;
using Refraction.Data;
using UnityEngine;

namespace Refraction.Presentation.CameraRig
{
    /// <summary>按玩家位置选镜头房间：重叠取优先级、新块看进入深度、切换走滞回，缝隙返回 null 交给手摆 vcam</summary>
    /// <remarks>每帧至多一次，全程无堆分配；块少，直接遍历注册表</remarks>
    public sealed class CameraBoundSelector
    {
        private readonly IReadOnlyList<CameraBound> _bounds;
        private CameraBound _current;
        private CameraBound _pending;
        private int _frames;
        private bool _initialized;

        public CameraBoundSelector(IReadOnlyList<CameraBound> bounds = null)
        {
            _bounds = bounds ?? CameraBound.All;
        }

        public CameraBound Current => _current;

        public CameraBound Select(Vector2 point, CameraConfig config)
        {
            CameraConfig cfg = config != null ? config : CameraConfig.Default;
            int need = Mathf.Max(1, cfg.hysteresisFrames);
            float minDepth = cfg.minEnterDepth;

            CameraBound best = null;
            int bestPriority = int.MinValue;
            float bestDepth = float.NegativeInfinity;

            for (int i = 0; i < _bounds.Count; i++)
            {
                CameraBound bound = _bounds[i];
                if (bound == null || !bound.Contains(point)) continue;

                float depth = 0f;
                if (bound != _current && minDepth > 0f)
                {
                    // 采样上限必须高于阈值：Depth 在 [0,上限) 二分，传阈值本身会让结果恒小于阈值
                    depth = bound.Depth(point, minDepth * 2f);
                    if (depth < minDepth) continue;
                }

                if (bound.Priority > bestPriority || (bound.Priority == bestPriority && depth > bestDepth))
                {
                    best = bound;
                    bestPriority = bound.Priority;
                    bestDepth = depth;
                }
            }

            if (!_initialized)
            {
                _initialized = true;
                _current = best;
                return _current;
            }

            if (best == _current)
            {
                _pending = null;
                _frames = 0;
                return _current;
            }

            if (best != _pending)
            {
                _pending = best;
                _frames = 0;
            }

            _frames++;
            if (_frames >= need)
            {
                _current = best;
                _pending = null;
                _frames = 0;
            }

            return _current;
        }
    }
}
