using UnityEngine;

namespace PlayableVehicles
{
    internal struct CameraZoom
    {
        private bool _sight, _binocular;
        private float _opticZoom, _binocularZoom;

        public float Current => _binocular ? _binocularZoom : _opticZoom;

        public bool Select(bool sight, bool binocular, float opticDefault, float binocularDefault)
        {
            bool changed = _sight != sight || _binocular != binocular;
            if (!_sight || !sight) _opticZoom = opticDefault;
            if (!_binocular || !binocular) _binocularZoom = binocularDefault;
            _sight = sight;
            _binocular = binocular;
            return changed;
        }

        public void Set(float value)
        {
            if (_binocular) _binocularZoom = value;
            else _opticZoom = value;
        }

        public void Scroll(float amount, float opticMin, float binocularMin, float max)
            => Set(Mathf.Clamp(Current * Mathf.Exp(amount), _binocular ? binocularMin : opticMin, max));

        public static float StepFov(float current, float target, float dt, float tau)
        {
            if (dt <= 0f) return current;
            if (Mathf.Abs(target - current) < 0.0001f || tau <= 0f) return target;
            const float halfRad = Mathf.Deg2Rad * 0.5f;
            float start = Mathf.Tan(Mathf.Clamp(current, 1f, 179f) * halfRad);
            float end = Mathf.Tan(Mathf.Clamp(target, 1f, 179f) * halfRad);
            float blend = 1f - Mathf.Exp(-dt / tau);
            return Mathf.Atan(start * Mathf.Pow(end / start, blend)) / halfRad;
        }
    }
}
