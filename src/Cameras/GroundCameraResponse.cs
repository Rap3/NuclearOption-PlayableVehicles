using UnityEngine;

namespace PlayableVehicles
{
    internal struct GroundCameraResponse
    {
        internal enum Pulse { None, Collision, Landing, Damage }

        private float _classWeight, _weight, _mass;
        private bool _ready, _supported;
        private float _speed, _airTime, _fallSpeed, _deceleration;
        private Vector3 _brakeTarget, _braking, _angle, _velocity;
        private float _window, _strongest;
        private Vector3 _pending;
        private float _pendingStrength;
        private Pulse _pendingType;
        public Pulse LastPulse { get; private set; }
        public int PulseCount { get; private set; }
        public float Deceleration => Mathf.Abs(_deceleration);

        public void Attach(VehicleType type, float mass)
        {
            this = default;
            _classWeight = type switch
            {
                VehicleType.LCV => 0.05f,
                VehicleType.UGV => 0.2f,
                VehicleType.TRUCK or VehicleType.RDR => 0.4f,
                VehicleType.AFV or VehicleType.IR_SAM or VehicleType.R_SAM => 0.55f,
                VehicleType.AAA => 0.6f,
                VehicleType.MBT => 1f,
                VehicleType.ART => 0.75f,
                _ => 0.5f
            };
            SetMass(mass);
        }

        private void SetMass(float mass)
        {
            if (!(mass > 0f)) mass = 15000f;
            if (mass == _mass) return;
            _mass = mass;
            float tonnes = mass * 0.001f;
            _weight = 0.65f * Mathf.InverseLerp(2f, 8f, Mathf.Sqrt(tonnes)) + 0.35f * _classWeight;
        }

        public void StopDrive()
        {
            _ready = _supported = false;
            _airTime = _fallSpeed = _deceleration = 0f;
            _brakeTarget = _braking = Vector3.zero;
        }

        public void ResetMotion()
        {
            StopDrive();
            _window = _strongest = _pendingStrength = 0f;
            _angle = _velocity = _pending = Vector3.zero;
        }

        public void Sample(float speed, float verticalSpeed, bool grounded, float brake,
            Vector3 forward, float mass, float dt)
        {
            if (dt <= 0f) return;
            SetMass(mass);
            float oldSpeed = _speed;
            _speed = speed;
            if (!_ready)
            {
                _ready = true;
                _supported = grounded;
                return;
            }

            if (!grounded)
            {
                _airTime += dt;
                _fallSpeed = Mathf.Max(0f, -verticalSpeed);
            }
            else
            {
                if (_supported && _airTime >= 0.08f)
                {
                    float fall = Mathf.Max(_fallSpeed, -verticalSpeed);
                    Push(Pulse.Landing, Vector3.down, 1.25f * Mathf.InverseLerp(1.6f, 7f, fall));
                }
                _supported = true;
                _airTime = _fallSpeed = 0f;
            }

            float dv = Mathf.Abs(oldSpeed) - Mathf.Abs(speed);
            float decel = grounded && brake > 0.4f && Mathf.Abs(oldSpeed) > 2f &&
                speed * oldSpeed >= 0f && dv < 18f * dt ? Mathf.Max(0f, dv / dt) : 0f;
            _deceleration += (Mathf.Sign(oldSpeed) * decel - _deceleration) * (1f - Mathf.Exp(-dt / 0.055f));
            float nod = Mathf.InverseLerp(3.2f, 8f, Deceleration) * Mathf.Lerp(0.65f, 0.4f, _weight);
            forward.y = 0f;
            _brakeTarget = nod > 0f ? forward.normalized * (Mathf.Sign(_deceleration) * nod) : Vector3.zero;
        }

        public void Collision(Vector3 normal, float normalSpeed, float impulse)
        {
            if (!_ready || _mass <= 0f) return;
            float severity = Mathf.Min(normalSpeed, impulse / _mass);
            Push(Pulse.Collision, -normal, 1.6f * Mathf.InverseLerp(0.75f, 9f, severity));
        }

        public void Damage(Vector3 towardPart, float lostHp)
        {
            towardPart.y = 0f;
            Vector3 direction = towardPart.sqrMagnitude > 0.01f ? towardPart.normalized : Vector3.down;
            Push(Pulse.Damage, direction, 0.95f * Mathf.Sqrt(Mathf.Clamp01(lostHp / 65f)));
        }

        private void Push(Pulse type, Vector3 direction, float strength)
        {
            if (!(strength > _pendingStrength)) return;
            _pendingType = type;
            _pending = direction;
            _pendingStrength = strength;
        }

        public Vector3 Step(float dt, Vector3 forward, Vector3 right, float scale, float maxDegrees)
        {
            if (scale <= 0f || maxDegrees <= 0f || dt > 0.2f)
            {
                ResetMotion();
                return Vector3.zero;
            }
            if (dt > 0f)
            {
                if (_pendingStrength == 0f && _window <= 0f && _angle.sqrMagnitude == 0f &&
                    _velocity.sqrMagnitude == 0f && _brakeTarget.sqrMagnitude == 0f && _braking.sqrMagnitude < 1e-10f)
                {
                    _braking = Vector3.zero;
                    return Vector3.zero;
                }
                _braking = Vector3.Lerp(_braking, _brakeTarget, 1f - Mathf.Exp(-dt / Mathf.Lerp(0.06f, 0.13f, _weight)));
                float rate = Mathf.Lerp(13f, 7f, _weight);
                if (_pendingStrength > _strongest)
                {
                    float gain = Mathf.Lerp(1.15f, 0.78f, _weight);
                    _velocity += _pending * ((_pendingStrength - _strongest) * gain * rate * 2.15f);
                    if (_window <= 0f)
                    {
                        _window = 0.12f;
                        PulseCount++;
                    }
                    LastPulse = _pendingType;
                    _strongest = _pendingStrength;
                }
                _pendingStrength = 0f;
                _window = Mathf.Max(0f, _window - dt);
                if (_window <= 0f) _strongest = 0f;
                if (_angle.sqrMagnitude > 0f || _velocity.sqrMagnitude > 0f)
                    Integrate(rate, dt);
            }
            Vector3 motion = _braking + _angle;
            float drop = -motion.y;
            motion.y = 0f;
            float pitch = drop + Vector3.Dot(motion, forward);
            float roll = -Vector3.Dot(motion, right);
            return Vector3.ClampMagnitude(new Vector3(pitch, 0f, roll) * scale, Mathf.Min(1.6f, maxDegrees));
        }

        private void Integrate(float rate, float dt)
        {
            float omega = 1.4f * rate;
            float decay = Mathf.Exp(-rate * dt);
            float a = decay * Mathf.Cos(omega * dt);
            float b = decay * Mathf.Sin(omega * dt) / omega;
            Vector3 next = _angle * a + (_velocity + _angle * rate) * b;
            _velocity = _velocity * a - (_angle * (rate * rate + omega * omega) + _velocity * rate) * b;
            _angle = next;
            if (_angle.sqrMagnitude < 1e-10f && _velocity.sqrMagnitude < 1e-8f)
                _angle = _velocity = Vector3.zero;
        }
    }
}
