using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class Powertrain
    {
        private const float DriveRadius = 0.35f;
        private const float DriveEfficiency = 0.85f;
        private const float ShiftTime = 0.25f;
        private const float ShiftTorque = 0.5f;
        private const float UpshiftRpm = 0.95f;
        private const float LightUpshiftRpm = 0.6f;
        private const float DownshiftRpm = 0.45f;
        private const float KickdownDemand = 0.6f;
        private const float KickdownForceGain = 1.15f;
        private const float KickdownMaxRpm = 0.92f;
        private const float UpshiftForceShare = 0.95f;
        private const float MinGearTime = 1.2f;
        private const float RpmRiseRate = 1.5f;
        private const float RpmFallRate = 1.2f;
        private const float StallRpm = 0.65f;
        private const float ConverterMultiplication = 1.8f;
        private const float PowerFactor = 1.815f;

        private DriveSpec _spec;
        private float _finalDrive;
        private float _reverseRatio;
        private float _peakTorque;
        private float _shiftUntil;
        private float _shaftRpm;
        private float _gearSince;
        private float _roadForce;
        private bool _firstGrade;
        private float _driveScale = 1f;
        public float Grade { get; private set; }
        public bool GradeHold { get; private set; }
        public float ShiftScale { get; private set; } = 1f;
        public float DescentForce { get; private set; }

        public float Rpm { get; private set; }
        public float Load { get; private set; }
        public int Gear { get; private set; } = 1;
        public float IdleRpm => _spec.IdleRpm;
        public float MaxRpm => _spec.MaxRpm;
        public float TopSpeed => _spec.TopKmh / 3.6f;
        public float GearSpeed => _spec.MaxRpm / RpmAt(1f, Gear);

        public static float ReverseScale(float chassisSpeed, float gearSpeed)
            => Mathf.Clamp01((gearSpeed + chassisSpeed) / 0.65f);

        public void Init(DriveSpec spec)
        {
            _spec = spec;
            float omegaMax = spec.MaxRpm * Mathf.PI / 30f;
            float topGear = spec.Gears[spec.Gears.Length - 1];
            _finalDrive = omegaMax * DriveRadius / (spec.TopKmh / 3.6f * topGear);
            _reverseRatio = spec.ReverseKmh > 0f
                ? omegaMax * DriveRadius / (spec.ReverseKmh / 3.6f * _finalDrive)
                : 1f;
            _peakTorque = spec.PowerKw * 1000f / (0.85f * omegaMax);
            Gear = StartGear();
            _shiftUntil = 0f;
            _gearSince = 0f;
            _roadForce = Grade = DescentForce = 0f;
            _firstGrade = true;
            GradeHold = false;
            ShiftScale = _driveScale = 1f;
            Rpm = spec.IdleRpm;
            Load = 0f;
        }

        public void Update(float throttle, bool pivot, float demand, float speed, float spinSpeed = 0f)
            => UpdateAt(Time.time, Time.fixedDeltaTime, throttle, pivot, demand, speed, spinSpeed);

        public void UpdateAt(float now, float dt, float throttle, bool pivot, float demand, float speed, float spinSpeed)
            => Step(now, dt, throttle, pivot, demand, speed, spinSpeed, false);

        public void UpdateTrackedAt(float now, float dt, float throttle, bool pivot, float demand,
            float speed, float spinSpeed, float grade, float rollingForce, float weight)
        {
            if (weight > 0f)
            {
                float blend = _firstGrade ? 1f : 1f - Mathf.Exp(-dt / 0.18f);
                _firstGrade = false;
                Grade += (grade - Grade) * blend;
                _roadForce += (weight * grade + rollingForce - _roadForce) * blend;
            }
            else Grade = _roadForce = 0f;
            Step(now, dt, throttle, pivot, demand, speed, spinSpeed, true);
        }

        public float DescentBrake(float capacity)
            => capacity > 0f ? Mathf.Min(0.35f, DescentForce / capacity) : 0f;

        private void Step(float now, float dt, float throttle, bool pivot, float demand, float speed,
            float spinSpeed, bool tracked)
        {
            GradeHold = false;
            _driveScale = 1f;
            DescentForce = 0f;
            bool climbing = tracked && speed > 0f && throttle > 0.05f && Grade > 0.04f;
            bool descending = tracked && speed > 1.5f && Mathf.Abs(throttle) < 0.05f && Grade < -0.06f;
            if (pivot)
            {
                if (Gear != StartGear() && Mathf.Abs(speed) < 0.5f) Shift(StartGear(), now);
            }
            else if (throttle < -0.1f && speed < 0.5f)
            {
                if (Gear != -1) Shift(-1, now);
            }
            else if (throttle > 0.1f && speed > -0.5f && Gear < 1)
            {
                Shift(StartGear(), now);
            }

            float hullSpeed = Mathf.Abs(speed);
            float roadRpm = RpmAt(hullSpeed, Gear);
            _shaftRpm = ShaftRpm(roadRpm, hullSpeed, spinSpeed);
            float stall = _spec.MaxRpm * StallRpm;
            float target = Mathf.Max(_spec.IdleRpm, demand > 0.05f ? Mathf.Max(_shaftRpm, stall * demand) : _shaftRpm);
            float rate = _spec.MaxRpm * (target > Rpm ? RpmRiseRate : RpmFallRate);
            Rpm = Mathf.MoveTowards(Rpm, Mathf.Min(target, _spec.MaxRpm), rate * dt);

            int previousGear = Gear;
            if (Gear >= 1 && now >= _shiftUntil)
            {
                float upshift = _spec.MaxRpm * Mathf.Lerp(LightUpshiftRpm, UpshiftRpm, demand);
                bool settled = now >= _gearSince + MinGearTime;
                bool coasting = demand < 0.05f || descending;
                bool loaded = demand > KickdownDemand && !descending;
                float force = loaded ? ForceAt(Gear, hullSpeed) : 0f;
                float next = loaded || climbing ? ForceAt(Gear + 1, hullSpeed) : 0f;
                bool upAllowed = !loaded || next >= force * UpshiftForceShare;
                bool kickdown = loaded && Gear > 1 && RpmAt(hullSpeed, Gear - 1) < _spec.MaxRpm * KickdownMaxRpm
                    && ForceAt(Gear - 1, hullSpeed) > force * KickdownForceGain;
                GradeHold = climbing && Gear < _spec.Gears.Length && roadRpm >= Mathf.Min(upshift, 0.90f * _spec.MaxRpm)
                    && roadRpm <= _spec.MaxRpm
                    && next * ForceUnit * throttle < 1.04f * _roadForce;
                bool lowerForDescent = descending && Gear > 1 && RpmAt(hullSpeed, Gear - 1) < 0.84f * _spec.MaxRpm;
                bool shiftUp = roadRpm > _spec.MaxRpm * 0.98f || settled && !coasting && upAllowed && roadRpm > upshift;
                bool lowRpm = Gear > 1 && roadRpm < _spec.MaxRpm * DownshiftRpm
                    && RpmAt(hullSpeed, Gear - 1) < upshift * 0.9f;
                if (Gear < _spec.Gears.Length && !GradeHold && shiftUp) Shift(Gear + 1, now);
                else if (Gear > 1 && settled && (kickdown || lowerForDescent || lowRpm)) Shift(Gear - 1, now);
            }
            if (Gear > StartGear() && hullSpeed < 0.5f && now >= _shiftUntil) Shift(StartGear(), now);

            Load = now < _shiftUntil ? demand * 0.3f : demand;
            ShiftScale = now < _shiftUntil ? ShiftTorque : 1f;
            if (!tracked || Gear < 1) return;
            if (Gear != previousGear) _shaftRpm = ShaftRpm(RpmAt(hullSpeed, Gear), hullSpeed, spinSpeed);
            if (now < _shiftUntil)
            {
                float phase = 1f - (_shiftUntil - now) / ShiftTime;
                ShiftScale = Mathf.SmoothStep(ShiftTorque, 1f, phase);
                Load = demand * Mathf.SmoothStep(0.3f, 1f, phase);
            }
            if (GradeHold) _driveScale = Mathf.InverseLerp(1f, 0.94f, roadRpm / _spec.MaxRpm);
            if (descending)
            {
                float coupling = Mathf.InverseLerp(1.5f, 4f, speed);
                float rpm = Mathf.Clamp01(RpmAt(speed, Gear) / _spec.MaxRpm);
                DescentForce = ForceUnit * Ratio(Gear) * 0.38f * rpm * coupling * ShiftScale
                    * Mathf.InverseLerp(0.06f, 0.24f, -Grade);
            }
        }

        private float ShaftRpm(float roadRpm, float speed, float spinSpeed)
            => spinSpeed > 0f ? Mathf.Max(roadRpm, Mathf.Min(0.98f * _spec.MaxRpm,
                RpmAt(speed + spinSpeed, Gear))) : roadRpm;

        private float ForceUnit => _peakTorque * PowerFactor * _finalDrive * DriveEfficiency / DriveRadius;

        public float Force(float demand) => ForceAtTime(Time.time, demand);

        public float ForceAtTime(float now, float demand)
        {
            if (demand <= 0f) return 0f;
            if (now < _shiftUntil) demand *= ShiftScale;
            demand *= _driveScale;
            float rpm = Rpm;
            if (rpm >= _spec.MaxRpm) return 0f;
            float torque = _peakTorque * PowerFactor * TorqueShape(rpm / _spec.MaxRpm) * demand * Converter(_shaftRpm);
            return torque * Ratio(Gear) * _finalDrive * DriveEfficiency / DriveRadius;
        }

        private int StartGear() => _spec.Gears.Length > 4 ? 2 : 1;

        private void Shift(int gear, float now)
        {
            Gear = gear;
            _shiftUntil = now + ShiftTime;
            _gearSince = now;
        }

        private float Ratio(int gear) => gear < 0 ? _reverseRatio : _spec.Gears[Mathf.Clamp(gear, 1, _spec.Gears.Length) - 1];

        private float RpmAt(float speed, int gear)
        {
            return speed / DriveRadius * Ratio(gear) * _finalDrive * 30f / Mathf.PI;
        }

        private float TorqueShape(float x)
        {
            return x < 0.6f ? Mathf.Lerp(0.75f, 1f, Mathf.InverseLerp(_spec.IdleRpm / _spec.MaxRpm, 0.6f, x)) : Mathf.Lerp(1f, 0.85f, (x - 0.6f) / 0.4f);
        }

        private float Converter(float shaftRpm)
        {
            return Mathf.Max(1f, Mathf.Lerp(ConverterMultiplication, 1f, shaftRpm / (_spec.MaxRpm * StallRpm)));
        }

        private float ForceAt(int gear, float hullSpeed)
        {
            if (gear < 1 || gear > _spec.Gears.Length) return 0f;
            float shaft = RpmAt(hullSpeed, gear);
            if (shaft >= _spec.MaxRpm * 0.98f) return 0f;
            float rpm = Mathf.Max(shaft, _spec.MaxRpm * StallRpm);
            return TorqueShape(rpm / _spec.MaxRpm) * Converter(shaft) * Ratio(gear);
        }
    }
}
