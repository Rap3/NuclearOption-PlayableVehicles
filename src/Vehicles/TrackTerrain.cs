using UnityEngine;

namespace PlayableVehicles
{
    internal struct TrackTerrain
    {
        private float _loose;
        public float Snow { get; private set; }
        public float Slide { get; private set; }
        public float Mu { get; private set; }
        public float Rolling { get; private set; }
        private float _downhill;

        public static float Traverse(float steer, float yaw, float left, float right, bool moving)
        {
            if (moving || left <= 0f || right <= 0f) return 0f;
            float supported = Mathf.Clamp01(5f * Mathf.Min(left, right) / (left + right));
            return supported * Mathf.InverseLerp(0.35f, 0f, Mathf.Abs(steer))
                * Mathf.InverseLerp(0.25f, 0.04f, Mathf.Abs(yaw));
        }

        public float LateralScale(float scale, float traverse, float lateral)
        {
            if (_downhill * lateral <= 0f) return scale;
            float slope = Mathf.InverseLerp(0.08f, 0.34f, Mathf.Abs(_downhill));
            return scale * (1f - 0.5f * slope * traverse);
        }

        public void Sample(Surface surface, float snow, float blend)
        {
            float loose = surface == Surface.Sand ? 1f : surface == Surface.Fields ? 0.45f
                : surface == Surface.Lush ? 0.30f : 0f;
            _loose += (loose - _loose) * blend;
            Snow += ((surface == Surface.Snow ? snow : 0f) - Snow) * blend;
        }

        public void Resolve(Grip grip, float loadRatio, float speed, float spin, float downhill,
            float lateralSpeed, float blend)
        {
            _downhill = downhill;
            float grade = Mathf.InverseLerp(0.32f, 0.56f, Mathf.Abs(downhill));
            float slip = Mathf.InverseLerp(0.08f, 0.85f, Mathf.Sign(downhill) * lateralSpeed);
            Slide += (grade * slip - Slide) * blend;

            float loose = _loose + Snow;
            float pressure = Mathf.Clamp01(loadRatio - 1f);
            float churn = Mathf.Clamp01(Mathf.Abs(spin) / 3f);
            float plough = Mathf.Min(1.6f, speed * speed / 400f);
            Rolling = grip.Rolling + 0.009f * Snow
                + loose * (0.046f * plough + 0.009f * pressure + 0.03f * churn);
            float gripLoss = 0.045f * Snow + 0.025f * _loose + loose * (0.01f * pressure + 0.018f * churn);
            Mu = (grip.Mu - gripLoss) * (1f - Slide * (0.12f + 0.10f * loose));
        }
    }

    internal struct TrackFootprint
    {
        private float _left, _right, _leftHeight, _rightHeight;
        private bool _hasLeft, _hasRight;

        public static float Support(float upright, float groundUp, float across)
        {
            float body = Mathf.InverseLerp(0.08f, 0.38f, upright);
            float ground = Mathf.InverseLerp(0.10f, 0.42f, groundUp);
            float tread = Mathf.InverseLerp(0.89f, 0.65f, Mathf.Abs(across));
            float k = Mathf.Min(body, Mathf.Min(ground, tread));
            return k * k * (3f - 2f * k);
        }

        public void Add(int side, float offset, float height)
        {
            if (side == 0)
            {
                if (_hasLeft && _left >= -offset) return;
                _left = -offset;
                _leftHeight = height;
                _hasLeft = true;
            }
            else
            {
                if (_hasRight && _right >= offset) return;
                _right = offset;
                _rightHeight = height;
                _hasRight = true;
            }
        }

        public float Margin => _hasLeft && _hasRight ? Mathf.Min(_left, _right)
            : _hasLeft ? _left : _hasRight ? _right : 0f;

        public float Forecast(float rollRate, float leftLoad, float rightLoad)
        {
            float margin = Margin;
            bool left = rollRate > 0f;
            if (margin <= 0f || rollRate == 0f || (left ? !_hasLeft : !_hasRight)) return margin;
            float total = leftLoad + rightLoad;
            if (total <= 0f) return margin;
            float opposite = left ? rightLoad : leftLoad;
            float unloading = Mathf.InverseLerp(0.15f, 0f, opposite / total);
            if (unloading <= 0f) return margin;
            float angle = Mathf.Min(0.35f, 0.10f * Mathf.Abs(rollRate)) * unloading;
            float edge = left ? _left : _right;
            float height = Mathf.Max(0f, left ? _leftHeight : _rightHeight);
            return Mathf.Min(margin, edge * Mathf.Cos(angle) - height * Mathf.Sin(angle));
        }

        public float DriveScale(float forecast)
            => !_hasLeft && !_hasRight ? 1f : Mathf.Clamp01(Mathf.Min(Margin, forecast) / 0.25f);
    }
}
