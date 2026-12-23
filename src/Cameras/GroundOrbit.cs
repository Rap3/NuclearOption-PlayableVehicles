using UnityEngine;

namespace PlayableVehicles
{
    internal struct GroundOrbit
    {
        private const float TurnRate = 720f;
        private const float MaxFrameTurn = 24f;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public void Reset(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        public void Step(float yaw, float pitch, float tau, float dt, bool limitTurn)
        {
            if (dt <= 0f) return;
            if (tau <= 0f)
            {
                Reset(yaw, pitch);
                return;
            }

            float dx = yaw - Yaw;
            if (Mathf.Abs(dx) >= 360f)
            {
                dx %= 360f;
                Yaw = yaw - dx;
            }
            float dy = pitch - Pitch;
            float error = Mathf.Sqrt(dx * dx + dy * dy);
            if (error <= 0.0001f)
            {
                Reset(yaw, pitch);
                return;
            }

            float cruise = limitTurn ? Mathf.Max(0f, error / TurnRate - tau) : 0f;
            float step = cruise >= dt ? TurnRate * dt
                : error - (error - TurnRate * cruise) * Mathf.Exp(-(dt - cruise) / tau);
            if (limitTurn) step = Mathf.Min(step, MaxFrameTurn);
            float fraction = Mathf.Clamp01(step / error);
            Yaw += dx * fraction;
            Pitch += dy * fraction;
        }
    }

    internal struct CameraClearance
    {
        private const float HoldTime = 0.06f;
        private float _length, _hold;
        private bool _restricted;

        public float Step(float requested, float hit, float margin, float moveIn, float moveOut, float dt)
        {
            float hard = Mathf.Clamp(hit - 0.01f, 0f, requested);
            float soft = Mathf.Clamp(hit - margin, 0f, hard);
            if (!_restricted) _length = requested;
            _length = Mathf.Min(_length, hard);
            if (soft < _length)
                _length = Mathf.MoveTowards(_length, soft, moveIn * requested * dt);

            if (soft < requested && soft <= _length + 0.001f)
                _hold = HoldTime;
            else if (dt > 0f)
            {
                float travelTime = Mathf.Max(0f, dt - _hold);
                _hold = Mathf.Max(0f, _hold - dt);
                _length = Mathf.MoveTowards(_length, soft, moveOut * requested * travelTime);
            }
            _restricted = _length < requested;
            return _length;
        }

        public static float HullLift(Vector3 end, Vector3 min, Vector3 max)
        {
            if (end.y >= max.y || end.y < min.y) return 0f;
            float outsideX = Mathf.Max(min.x - end.x, end.x - max.x);
            float outsideZ = Mathf.Max(min.z - end.z, end.z - max.z);
            float weight = 1f - Mathf.Clamp01(Mathf.Max(outsideX, outsideZ) / 0.8f);
            return (max.y - end.y) * weight * weight * (3f - 2f * weight);
        }

        public static float BeforeHull(Vector3 start, Vector3 end, Vector3 min, Vector3 max)
        {
            float entry = 0f;
            for (int i = 0; i < 3; i++)
            {
                if (end[i] < min[i] || end[i] > max[i]) return 1f;
                float edge = Mathf.Clamp(start[i], min[i], max[i]);
                if (edge != start[i])
                    entry = Mathf.Max(entry, (edge - start[i]) / (end[i] - start[i]));
            }
            return entry > 0f ? Mathf.Max(0f, entry - 0.001f) : 1f;
        }
    }
}
