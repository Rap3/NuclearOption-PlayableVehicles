using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class CameraShake
    {
        private const float PositionPerDegree = 0.012f;
        private const float MaxPositionOffset = 0.3f;

        private Unit _vehicle;
        private float _trauma;
        private float _time;
        private CameraRecoil _recoil;
        private int[] _ammo = new int[0];

        public float Trauma => _trauma;
        public float RecoilDegrees => Mathf.Abs(_recoil.Angle) * Mathf.Rad2Deg;

        public void Attach(Unit vehicle)
        {
            _vehicle = vehicle;
            _trauma = 0f;
            _time = 0f;
            _recoil = default;
            RememberAmmo();
        }

        public void Detach()
        {
            _vehicle = null;
            _trauma = 0f;
            _recoil = default;
            _ammo = new int[0];
        }

        public void Add(float lowFreqShake, float highFreqShake)
        {
            float add = Mathf.Max(lowFreqShake, highFreqShake) * ModConfig.ShakeScale.Value;
            if (add <= 0f) return;
            _trauma = Mathf.Clamp01(_trauma + add);
        }

        public void Watch(Unit vehicle)
        {
            if (vehicle == null) return;
            var stations = vehicle.weaponStations;
            if (stations == null) return;
            if (_ammo.Length != stations.Count) RememberAmmo();
            for (int i = 0; i < stations.Count; i++)
            {
                WeaponStation station = stations[i];
                int ammo = station != null ? station.Ammo : 0;
                if (ammo < _ammo[i] && station != null) ShakeForShot(station.WeaponInfo, _ammo[i] - ammo);
                _ammo[i] = ammo;
            }
        }

        private void RememberAmmo()
        {
            var stations = _vehicle != null ? _vehicle.weaponStations : null;
            _ammo = new int[stations != null ? stations.Count : 0];
            for (int i = 0; i < _ammo.Length; i++) _ammo[i] = stations[i] != null ? stations[i].Ammo : 0;
        }

        private void ShakeForShot(WeaponInfo info, int shots)
        {
            if (info == null) return;
            float strength;
            if (info.missile || info.bomb) strength = 0.12f;
            else
            {
                float energy = 0.5f * Mathf.Max(info.massPerRound, 0f) * info.muzzleVelocity * info.muzzleVelocity;
                strength = Mathf.Clamp(energy / 6e6f, 0.02f, 0.8f) * Mathf.Clamp01(info.fireInterval / 0.25f);
            }
            strength *= 1f + 0.35f * (Mathf.Min(shots, 6) - 1);
            strength *= ModConfig.ShakeScale.Value;
            if (strength <= 0f) return;
            float omega = Mathf.Sqrt(Mathf.Max(ModConfig.RecoilStiffness.Value, 1f));
            float peakRad = strength * ModConfig.RecoilImpulse.Value * Mathf.Deg2Rad;
            _recoil.Kick(-peakRad * omega);
        }

        public void Tick(float dt, float fovRatio, out Quaternion rotation, out Vector3 position)
        {
            float shake = _trauma * _trauma;
            float shakeDeg = ModConfig.ShakeMaxDegrees.Value;
            Vector3 angles = Vector3.zero;
            Vector3 offset = Vector3.zero;
            if (shake > 0.0001f)
            {
                float t = _time;
                float nx = Mathf.PerlinNoise1D(t) - 0.5f;
                float ny = Mathf.PerlinNoise1D(t + 1000f) - 0.5f;
                float nz = Mathf.PerlinNoise1D(t + 2000f) - 0.5f;
                angles = new Vector3(2f * shakeDeg * shake * nx, 2f * shakeDeg * shake * ny, shakeDeg * shake * nz);
                float meters = Mathf.Min(shakeDeg * PositionPerDegree, MaxPositionOffset) * shake;
                offset = new Vector3(2f * meters * nx, 2f * meters * ny, 0f);
            }

            angles.x += _recoil.Step(dt, ModConfig.RecoilStiffness.Value, ModConfig.RecoilViscosity.Value) * Mathf.Rad2Deg;
            float scale = Mathf.Sqrt(Mathf.Clamp(fovRatio, 0.01f, 1f));
            rotation = Quaternion.Euler(angles * scale);
            position = offset * scale;

            _trauma = Mathf.Clamp01(_trauma - ModConfig.ShakeFadeout.Value * dt);
            _time += ModConfig.ShakeSpeed.Value * dt;
            if (_time > 1e5f) _time = 0f;
        }
    }

    internal struct CameraRecoil
    {
        private float _velocity;
        public float Angle { get; private set; }

        public void Kick(float impulse) => _velocity += impulse;

        public float Step(float dt, float stiffness, float damping)
        {
            if (dt <= 0f || (Angle == 0f && _velocity == 0f)) return Angle;
            float half = damping * 0.5f;
            float discriminant = half * half - stiffness;
            float a, b;
            if (discriminant > 0.0001f)
            {
                float root = Mathf.Sqrt(discriminant);
                float slow = Mathf.Exp((-half + root) * dt);
                float fast = Mathf.Exp((-half - root) * dt);
                a = (slow + fast) * 0.5f;
                b = (slow - fast) / (2f * root);
            }
            else if (discriminant < -0.0001f)
            {
                float omega = Mathf.Sqrt(-discriminant);
                float decay = Mathf.Exp(-half * dt);
                a = decay * Mathf.Cos(omega * dt);
                b = decay * Mathf.Sin(omega * dt) / omega;
            }
            else
            {
                a = Mathf.Exp(-half * dt);
                b = a * dt;
            }
            float next = a * Angle + b * (_velocity + half * Angle);
            _velocity = a * _velocity - b * (stiffness * Angle + half * _velocity);
            const float limit = 15f * Mathf.Deg2Rad;
            Angle = Mathf.Clamp(next, -limit, limit);
            if (Angle != next) _velocity = 0f;
            if (Mathf.Abs(Angle) < 1e-7f && Mathf.Abs(_velocity) < 1e-6f)
            {
                Angle = _velocity = 0f;
            }
            return Angle;
        }
    }
}
