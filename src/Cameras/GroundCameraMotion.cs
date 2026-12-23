using UnityEngine;

namespace PlayableVehicles
{
    internal struct GroundCameraMotion
    {
        private Vector3 _previous, _velocity, _lag;
        private float _heightError, _heightRate, _meanError, _slopeOffset;
        private bool _ready;
        public Vector3 Offset { get; private set; }

        public void ShiftOrigin(Vector3 shift) => _previous += shift;

        public float StepOptic(Vector3 sight, float dt, float animTau, float aimTau)
        {
            float error = Step(sight, Vector3.zero, dt, animTau, animTau, aimTau).y;
            return Mathf.Clamp(error, -0.08f, 0.08f);
        }

        public Vector3 Step(Vector3 center, Vector3 velocity, float dt, float tau, float animTau, float aimTau)
        {
            if (dt <= 0f) return Offset;
            Vector3 travel = center - _previous;
            _previous = center;
            if (!_ready || dt > 0.2f || travel.sqrMagnitude > 64f)
            {
                _ready = true;
                _velocity = velocity;
                _lag = Vector3.zero;
                _heightRate = velocity.y;
                _heightError = _meanError = _slopeOffset = 0f;
                return Offset = Vector3.zero;
            }

            float decay = Mathf.Exp(-dt / tau);
            Vector3 difference = _velocity - velocity;
            difference.y = 0f;
            _lag = Vector3.ClampMagnitude((_lag + difference * dt) * decay, 0.18f);
            _velocity = velocity + difference * decay;

            float rise = travel.y / dt;
            float omega = 1.6f / animTau;
            float verticalDecay = Mathf.Exp(-omega * dt);
            float steady = -2f * rise / omega;
            float displacement = _heightError - steady;
            float delta = (_heightRate - rise + omega * displacement) * dt;
            _heightError = (displacement + delta) * verticalDecay + steady;
            _heightRate = rise + (_heightRate - rise - omega * delta) * verticalDecay;

            float blend = 1f - Mathf.Exp(-dt / (2f * aimTau));
            _meanError += (_heightError - _meanError) * blend;
            _slopeOffset += (_meanError - _slopeOffset) * blend;
            float correction = _slopeOffset * Mathf.InverseLerp(0.03f, 0.11f, Mathf.Abs(_slopeOffset));
            float error = Mathf.Abs(_heightError);
            float bound = error + Mathf.Min(0.03f, 0.2f * error);
            correction = _heightError >= 0f ? Mathf.Clamp(correction, 0f, bound)
                : Mathf.Clamp(correction, -bound, 0f);
            float height = Mathf.Clamp(_heightError - correction, -0.45f, 0.45f);
            return Offset = new Vector3(_lag.x, height, _lag.z);
        }
    }
}
