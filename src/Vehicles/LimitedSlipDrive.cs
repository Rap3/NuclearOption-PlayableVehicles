using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class LimitedSlipDrive
    {
        private struct Axle
        {
            public float StaticLoad;
            public float Weight;
            public float LeftShare;
        }

        private struct Wheel
        {
            public float Capacity;
            public float Spin;
            public float Loss;
            public float Share;
        }

        private readonly Axle[] _axles;
        private readonly Wheel[] _wheels;
        private readonly float _total;
        private float _drive;

        public LimitedSlipDrive(float[] axleLoads)
        {
            _axles = new Axle[axleLoads.Length];
            _wheels = new Wheel[2 * axleLoads.Length];
            for (int a = 0; a < _axles.Length; a++)
            {
                _axles[a].StaticLoad = axleLoads[a];
                _total += axleLoads[a];
            }
        }

        public void SetWheel(int i, float capacity, float spin)
        {
            _wheels[i].Capacity = capacity;
            _wheels[i].Spin = spin;
        }

        public float Share(int i) => _wheels[i].Share;
        public float Force(int i) => _drive * _wheels[i].Share;

        private float Support(int i, float demand, float engage, float release)
        {
            if (demand <= 0f) return 0f;
            ref Wheel wheel = ref _wheels[i];
            float spin = Mathf.Clamp01(wheel.Spin * Mathf.Sign(_drive) / 2f);
            float usable = Mathf.Clamp01(wheel.Capacity / demand) * (1f - 0.35f * spin);
            float loss = 1f - usable;
            wheel.Loss += (loss - wheel.Loss) * (loss > wheel.Loss ? engage : release);
            return 1f - wheel.Loss;
        }

        public void Split(float drive, float speed, float dt)
        {
            if (_drive != 0f && (drive == 0f || drive * _drive < 0f))
            {
                for (int i = 0; i < _wheels.Length; i++)
                {
                    _wheels[i].Loss = 0f;
                    _wheels[i].Share = 0f;
                }
            }
            _drive = drive;
            if (drive == 0f || _total <= 0f) return;
            float engage = 1f - Mathf.Exp(-dt / 0.06f);
            float release = 1f - Mathf.Exp(-dt / 0.14f);
            float fast = Mathf.InverseLerp(4f, 16f, Mathf.Abs(speed));
            float sideBias = Mathf.Lerp(2f, 0.5f, fast);
            float centreBias = Mathf.Lerp(1.5f, 0.75f, fast);
            float demandRatio = Mathf.Max(0.10f, Mathf.Abs(drive) / _total);
            float totalWeight = 0f;
            for (int a = 0; a < _axles.Length; a++)
            {
                ref Axle axle = ref _axles[a];
                float demand = 0.5f * axle.StaticLoad * demandRatio;
                float left = Support(2 * a, demand, engage, release);
                float right = Support(2 * a + 1, demand, engage, release);
                float mean = (left + right) * 0.5f;
                axle.Weight = axle.StaticLoad * (1f + centreBias * mean);
                axle.LeftShare = (1f + sideBias * left) / (2f + sideBias * (left + right));
                totalWeight += axle.Weight;
            }
            for (int a = 0; a < _axles.Length; a++)
            {
                ref Axle axle = ref _axles[a];
                float share = axle.Weight / totalWeight;
                _wheels[2 * a].Share = share * axle.LeftShare;
                _wheels[2 * a + 1].Share = share * (1f - axle.LeftShare);
            }
        }
    }
}
