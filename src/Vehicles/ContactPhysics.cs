using UnityEngine;

namespace PlayableVehicles
{
    internal readonly struct Grip
    {
        public readonly float Mu;
        public readonly float Rolling;
        public readonly float Scrub;
        private readonly float _roughRolling;
        private readonly float _loadRolling;

        public Grip(float mu, float rolling, bool rough = false, float loadRolling = 0f)
            : this(mu, rolling, rough ? rolling : 0f, loadRolling, 1f) { }

        public Grip(float mu, float rolling, float scrub)
            : this(mu, rolling, 0f, 0f, scrub) { }

        private Grip(float mu, float rolling, float roughRolling, float loadRolling, float scrub)
        {
            Mu = mu;
            Rolling = rolling;
            Scrub = scrub;
            _roughRolling = roughRolling;
            _loadRolling = loadRolling;
        }

        public static float BlendFactor(float dt) => 1f - Mathf.Exp(-dt / 0.09f);

        public Grip Approach(Grip target, float factor)
        {
            return new Grip(Mu + (target.Mu - Mu) * factor,
                Rolling + (target.Rolling - Rolling) * factor,
                _roughRolling + (target._roughRolling - _roughRolling) * factor,
                _loadRolling + (target._loadRolling - _loadRolling) * factor,
                Scrub + (target.Scrub - Scrub) * factor);
        }

        public float ScrubAt(float lateral, float rotation)
        {
            if (lateral * rotation <= 0f) return 1f;
            float turn = Mathf.Abs(rotation);
            return Mathf.Lerp(1f, Scrub, turn / (turn + Mathf.Abs(lateral - rotation)));
        }

        public float TyreMu(float loadRatio, bool parked)
            => parked ? Mu : Mu * (1f + 0.18f * (1f - loadRatio) / (1f + loadRatio));

        public float RollingAt(float speed, float roughSpeed, float loadRatio = 1f)
            => Rolling + _roughRolling * (speed * speed / (roughSpeed * roughSpeed))
                + _loadRolling * Mathf.Clamp01(loadRatio - 1f);
    }

    internal struct PivotTraction
    {
        private float _left, _right, _weightedSlip;

        public static bool ShouldHold(bool active, float throttle, float steer, float speed)
            => Mathf.Abs(throttle) < 0.05f && Mathf.Abs(steer) > 0.1f
                && speed <= (active ? 1.5f : 0.35f);

        public static Vector3 HoldPerNewton(Vector3 gravity, Vector3 velocity, float dampingRate, float mass, float load)
            => -(mass / load) * (gravity + dampingRate * velocity);

        public float Add(int side, float limit, float hold, float slip)
        {
            float spare = Mathf.Max(0f, limit - hold);
            if (side == 0) _left += spare;
            else _right += spare;
            _weightedSlip += spare * slip;
            return spare;
        }

        public void Resolve(int side, float demand, float spare, float slip, out float drive, out float drag)
        {
            drive = drag = 0f;
            if (spare <= 0f) return;
            float cap = 0.9f * Mathf.Min(_left, _right);
            float thrust = Mathf.Clamp(demand, -cap, cap);
            drive = spare * (side == 0 ? thrust / _left : -thrust / _right);
            float mean = _weightedSlip / (_left + _right);
            drag = -0.42f * spare * (slip - mean) / (1f + Mathf.Abs(mean));
        }
    }

    internal static class Suspension
    {
        public const float StaticCompression = 0.15f;
        private const float BumpZone = 0.08f;
        private const float BumpGain = 4f;
        internal const float MaxRate = 6f;
        private const float FastBumpGain = 0.4f;
        private const float ReboundKnee = 0.15f;
        private const float ReboundRelief = 0.4f;

        public static float Rate(float previous, float compression, float dt, bool sameSupport)
            => sameSupport && previous > 0f && dt > 0f
                ? Mathf.Clamp((compression - previous) / dt, -MaxRate, MaxRate) : 0f;

        public static float SpringLoad(float compression, float travel, float preload, float rate,
            float spring, float bump, float rebound, float maxLoad)
        {
            float load = spring * (Mathf.Min(compression, travel) - preload);
            float x = compression - (travel - BumpZone);
            if (x > 0f)
            {
                load = Mathf.Min(maxLoad, load + spring * BumpGain * x * x / BumpZone);
            }
            if (rate > 1f && compression > travel * 0.5f)
            {
                float depth = Mathf.InverseLerp(travel * 0.5f, travel - BumpZone, compression);
                bump *= 1f + FastBumpGain * depth * Mathf.Clamp01((rate - 1f) * 0.5f);
            }
            if (rate < -ReboundKnee && compression < StaticCompression)
            {
                float droop = Mathf.Clamp01((StaticCompression - compression) / 0.05f);
                rate += ReboundRelief * droop * (-rate - ReboundKnee);
            }
            load += rate > 0f ? bump * rate : rebound * rate;
            return Mathf.Clamp(load, 0f, maxLoad);
        }

        public static float Transfer(float request, float left, float right, float leftMax, float rightMax)
        {
            float available = request > 0f ? Mathf.Min(right, leftMax - left) : Mathf.Min(left, rightMax - right);
            if (available <= 0f) return 0f;
            float knee = 0.5f * available;
            float excess = Mathf.Abs(request) - knee;
            if (excess <= 0f) return request;
            return Mathf.Sign(request) * (knee + knee * (excess / (knee + excess)));
        }
    }
}
