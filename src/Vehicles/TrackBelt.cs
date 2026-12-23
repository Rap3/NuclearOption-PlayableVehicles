using UnityEngine;

namespace PlayableVehicles
{
    internal struct TrackBelt
    {
        private const float InertiaShare = 0.075f;
        private const float MaxSpin = 4.5f;
        private bool _ready;
        private float _weightedSpeed, _capacity, _rolling;
        private float _inertiaRate, _drive, _resistance, _reaction, _cap;
        private float _slide;
        private float _pending, _lastStep;

        public float Load { get; private set; }
        public float Speed { get; private set; }
        public float GroundSpeed { get; private set; }
        public float Slip => Load > 0f ? Speed - GroundSpeed : 0f;
        public float Spin => _drive * (Speed - GroundSpeed) > 0f ? Speed - GroundSpeed : 0f;
        public float Slide => _slide;
        public float GripFactor => 1f - 0.10f * _slide;
        public float Request { get; private set; }
        public float ContactSpeed => Load > 0f ? _weightedSpeed / Load : 0f;
        public float ShaftSpeed => _ready ? Speed : ContactSpeed;
        public float Capacity => _capacity * GripFactor;
        public float TurnBrake => Mathf.Max(0f, 0.94f * Capacity - _rolling) * (1f - 0.45f * Slide);

        public void ClearContacts()
        {
            Load = _weightedSpeed = _capacity = _rolling = _reaction = 0f;
        }

        public void AddContact(float load, float relativeSpeed, float mu, float rolling)
        {
            Load += load;
            _weightedSpeed += load * relativeSpeed;
            _capacity += load * mu;
            _rolling += load * rolling;
        }

        public void Prepare(float dt, float sideMass, float hullSpeed, float gearSpeed,
            float drive, float brake, bool parked, bool pivot)
        {
            GroundSpeed = Load > 0f ? ContactSpeed : hullSpeed;
            if (!_ready)
            {
                Speed = GroundSpeed;
                _ready = true;
            }
            _drive = drive;
            _inertiaRate = sideMass * InertiaShare / dt;
            float v = Mathf.Abs(GroundSpeed);
            float target = parked || Load <= 0f ? 0f :
                Mathf.InverseLerp(0.25f, Mathf.Max(2f, v * 0.30f), Mathf.Abs(Slip));
            _slide += (target - _slide) * (1f - Mathf.Exp(-dt / (target > _slide ? 0.08f : 0.18f)));
            float extra = pivot ? (Load > 0f ? 0.45f : 1.35f) : MaxSpin;
            _cap = Mathf.Min(v + extra, Mathf.Max(v, 0.98f * gearSpeed));
            _resistance = Load > 0f
                ? brake * _capacity * GroundProbe.Tanh(v / 0.25f) + _rolling * GroundProbe.Tanh(v / 0.3f)
                : brake * sideMass * 6.8f;
            Request = Load > 0f && !parked
                ? drive + _inertiaRate * (Speed - GroundSpeed) - Mathf.Sign(GroundSpeed) * _resistance : 0f;
        }

        public Vector2 Contact(float load, float limit, float vLong, float vLat, float sideGrip,
            float lateralScale, float stopRate)
        {
            if (Load <= 0f || load <= 0f) return Vector2.zero;
            float share = _capacity > 0f ? limit / (_capacity * GripFactor) : 0f;
            float motor = _drive * share;
            float along = Request * share;
            if ((along - motor) * vLong < 0f)
            {
                float stop = stopRate * Mathf.Abs(vLong);
                along = motor + Mathf.Clamp(along - motor, -stop, stop);
            }
            float across = -sideGrip * limit * GroundProbe.Tanh(vLat / lateralScale);
            float stopLat = stopRate * Mathf.Abs(vLat);
            across = Mathf.Clamp(across, -stopLat, stopLat);
            float total = Mathf.Sqrt(along * along + across * across);
            if (total > limit)
            {
                float k = limit / total;
                along *= k;
                across *= k;
            }
            _reaction += along;
            return new Vector2(along, across);
        }

        public void ReactPivot(float thrust) => _reaction += thrust;

        public void Finish(float dt, bool parked)
        {
            if (parked)
            {
                Speed = 0f;
                _slide = 0f;
            }
            else
            {
                float free = Speed + (_drive - _reaction) / _inertiaRate;
                Speed = Mathf.Clamp(Mathf.MoveTowards(free, 0f, _resistance / _inertiaRate), -_cap, _cap);
                if (Speed * GroundSpeed < 0f && _drive * GroundSpeed < 0f)
                {
                    float reverse = Mathf.Max(0f, 1.5f - Mathf.Abs(GroundSpeed));
                    Speed = Mathf.Clamp(Speed, -reverse, reverse);
                }
            }
            _lastStep = Speed * dt;
            _pending += _lastStep;
        }

        public float ConsumeTravel(float alpha)
        {
            float remaining = _lastStep * (1f - Mathf.Clamp01(alpha));
            float travel = _pending - remaining;
            _pending = remaining;
            return travel;
        }

        public static float EngineSpin(float throttle, float left, float right)
        {
            float common = 0.5f * (left + right);
            return throttle * common > 0f ? Mathf.Min(MaxSpin, Mathf.Abs(common)) : 0f;
        }
    }
}
