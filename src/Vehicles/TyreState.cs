using UnityEngine;

namespace PlayableVehicles
{
    internal struct TyreState
    {
        private const float InertiaShare = 0.04f;
        private const float MaxSpin = 8f;
        private const float SlideLoss = 0.16f;
        private bool _ready;
        public float Speed { get; private set; }
        public float Spin { get; private set; }
        public float Slip { get; private set; }
        public float Slide { get; private set; }
        public bool Locked { get; private set; }
        public float GripFactor => 1f - SlideLoss * Slide;

        private static float SpeedLimit(float groundSpeed, float gearSpeed)
            => Mathf.Min(groundSpeed + MaxSpin, Mathf.Max(groundSpeed, 0.98f * gearSpeed));

        public void FreeSpin(float dt, float speed, float drive, float brake, float staticLoad, float gearSpeed)
        {
            if (!_ready)
            {
                Speed = speed;
                _ready = true;
            }
            float impulse = 9.81f * dt / InertiaShare;
            Speed = Mathf.MoveTowards(Speed + drive * impulse / staticLoad, 0f, brake * 0.78f * impulse);
            float cap = SpeedLimit(Mathf.Abs(speed), gearSpeed);
            Speed = Mathf.Clamp(Speed, -cap, cap);
            Spin = drive * (Speed - speed) > 0f ? Speed - speed : 0f;
            Slip = Slide = 0f;
            Locked = false;
        }

        public Vector2 Step(float dt, float vLong, float vLat, float drive, float brake, bool service,
            float load, float staticLoad, float limit, float rolling, float lateralBoost, float stopRate,
            float gearSpeed = float.PositiveInfinity)
        {
            if (!_ready)
            {
                Speed = vLong;
                _ready = true;
            }

            float absLong = Mathf.Abs(vLong);
            float slipScale = Mathf.Max(1f, Mathf.Max(absLong, Mathf.Abs(Speed)));
            float slip = (Speed - vLong) / slipScale;
            float lateralScale = Mathf.Max(0.25f, absLong * 0.14f);
            float sideSlide = Mathf.InverseLerp(1.5f, 3f, Mathf.Abs(vLat) / Mathf.Max(0.7f, lateralScale));
            float target = Mathf.Max(sideSlide, Mathf.InverseLerp(0.10f, 0.50f, Mathf.Abs(slip)));
            float tau = target > Slide ? 0.06f : 0.16f;
            Slide += (target - Slide) * (1f - Mathf.Exp(-dt / tau));

            float brakeForce = brake * (service ? 0.78f * Mathf.Lerp(staticLoad, load, 0.6f) : limit);
            float resistance = brakeForce * GroundProbe.Tanh(absLong / 0.25f)
                + rolling * load * GroundProbe.Tanh(absLong / 0.3f);
            float inertiaRate = InertiaShare * staticLoad / (9.81f * dt);
            float available = limit * GripFactor;
            float request = drive + inertiaRate * (Speed - vLong) - Mathf.Sign(vLong) * resistance;
            float longitudinal = request;
            float lateral = -available * lateralBoost * GroundProbe.Tanh(vLat / lateralScale);
            float skid = Mathf.InverseLerp(0.2f, 0.9f, -slip * Mathf.Sign(vLong));
            if (skid > 0f && request * vLong < 0f)
            {
                float scale = available / Mathf.Sqrt(vLong * vLong + vLat * vLat);
                float along = Mathf.Min(Mathf.Abs(request), absLong * scale);
                longitudinal = Mathf.Lerp(request, -Mathf.Sign(vLong) * along, skid);
                lateral = Mathf.Lerp(lateral, -vLat * scale, skid);
            }
            if ((longitudinal - drive) * vLong < 0f)
            {
                float stop = stopRate * absLong;
                longitudinal = drive + Mathf.Clamp(longitudinal - drive, -stop, stop);
            }
            lateral = Mathf.Clamp(lateral, -stopRate * Mathf.Abs(vLat), stopRate * Mathf.Abs(vLat));
            float magnitude = Mathf.Sqrt(longitudinal * longitudinal + lateral * lateral);
            if (magnitude > available)
            {
                longitudinal *= available / magnitude;
                lateral *= available / magnitude;
            }

            float free = Speed + (drive - longitudinal) / inertiaRate;
            Speed = Mathf.MoveTowards(free, 0f, resistance / inertiaRate);
            float cap = SpeedLimit(absLong, gearSpeed);
            Speed = Mathf.Clamp(Speed, -cap, cap);
            Spin = drive * (Speed - vLong) > 0f ? Speed - vLong : 0f;
            Locked = service && brake > 0f && absLong > 0.75f && Mathf.Abs(Speed) < 0.02f;
            Slip = (Speed - vLong) / Mathf.Max(1f, Mathf.Max(absLong, Mathf.Abs(Speed)));
            return new Vector2(longitudinal, lateral);
        }
    }
}
