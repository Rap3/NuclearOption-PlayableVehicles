using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal readonly struct TrackTuning
    {
        public readonly float StiffnessDelta, EndDamping, ImpactDamping, AntiRoll;

        private TrackTuning(float stiffnessDelta, float endDamping, float impactDamping, float antiRoll)
        {
            StiffnessDelta = stiffnessDelta;
            EndDamping = endDamping;
            ImpactDamping = impactDamping;
            AntiRoll = antiRoll;
        }

        public static readonly TrackTuning Tank = new TrackTuning(0.06f, 0.26f, 0.32f, 0.18f);
        public static readonly TrackTuning Carrier = new TrackTuning(-0.04f, 0.16f, 0.28f, 0.15f);
        public static readonly TrackTuning AirDefense = new TrackTuning(0.10f, 0.34f, 0.36f, 0.22f);
        public static readonly TrackTuning Engineer = new TrackTuning(0.14f, 0.30f, 0.40f, 0.13f);
        public static readonly TrackTuning Light = new TrackTuning(-0.06f, 0.12f, 0.25f, 0.14f);
        public static readonly TrackTuning Standard = new TrackTuning(0f, 0.15f, 0.28f, 0.16f);
    }

    internal struct TrackRoll
    {
        public const float MinAlignment = 0.98f;
        private float _weight, _stroke, _rate;

        public static float Blend(float previous, bool connected, float dt)
            => connected ? Mathf.Min(1f, previous + dt / 0.10f) : 0f;

        public float Add(float share, float left, float right, float speed, float alignment, float blend)
        {
            float w = share * blend * Mathf.InverseLerp(MinAlignment, 1f, alignment)
                * Mathf.Clamp01(Mathf.Min(left, right) / 0.06f);
            _weight += w;
            _stroke += w * (left - right);
            _rate += w * speed;
            return w;
        }

        public float Coverage(int count) => count > 0 ? _weight / count : 0f;

        public float Request(int count, float spring, float damping, float antiRoll)
        {
            if (_weight <= 0f) return 0f;
            float speed = _rate / _weight;
            float rate = speed / (1f + Mathf.Abs(speed) * 0.75f);
            float coverage = Mathf.Clamp01(Coverage(count) / 0.65f);
            return coverage * antiRoll * (spring * (_stroke / _weight) + damping * rate);
        }

        public static float Transfer(float request, float weight, float left, float right, float limit)
        {
            if (weight <= 0f || left <= 0f || right <= 0f) return 0f;
            return Suspension.Transfer(request * weight, left, right, limit, limit);
        }
    }

    internal struct TrackStation
    {
        public const float MinUp = 0.45f;
        public float Z, Rise, Share, Damping;
        public bool Span;
        private float _stiffnessDelta, _endDamping, _impactDamping;

        private TrackStation(float z, float rise, float share, bool span = false)
        {
            Z = z;
            Rise = rise;
            Share = share;
            Damping = 1f;
            Span = span;
            _stiffnessDelta = _endDamping = _impactDamping = 0f;
        }

        public static float Approach(Vector3 relative, Vector3 up, Vector3 normal)
            => Mathf.Max(0f, Mathf.Min(-Vector3.Dot(relative, up), -Vector3.Dot(relative, normal)));

        public static int Index(int i, int side, int axes, int perSide)
            => i < axes ? side * axes + i : axes + i + side * (perSide - axes);

        public float Load(float compression, float previous, bool sameSupport, float dt,
            float travel, float spring, float damping, float maxLoad, float approach)
        {
            if (compression <= 0f) return 0f;
            float rate = Suspension.Rate(previous, compression, dt, sameSupport);
            if (_impactDamping == 0f)
                return Share * Suspension.SpringLoad(compression, travel, 0f, rate, spring,
                    damping * 0.5f, damping * 1.5f, maxLoad);

            if (previous <= 0f && approach > 1f && dt > 0f)
                rate = Mathf.Min(Suspension.MaxRate, Mathf.Min(approach, compression / dt)) * Mathf.InverseLerp(1f, 2.5f, approach);

            const float rest = Suspension.StaticCompression;
            float scale = 1f + _stiffnessDelta * Mathf.Clamp01(compression / rest);
            float preload = rest * (1f - 1f / scale);

            float slow = _endDamping / (1f + 3f * Mathf.Abs(rate));
            float impact = _impactDamping * Mathf.InverseLerp(1.5f, 4f, Mathf.Min(rate, approach));
            return Share * Suspension.SpringLoad(compression, travel, preload, rate, spring * scale,
                damping * (Damping * 0.5f + slow + impact), damping * (Damping * 1.5f + slow), maxLoad);
        }

        public static TrackStation[] Layout(TankSpec spec, int count, bool ai)
        {
            float half = spec.TrackLength * 0.5f - spec.WheelRadius;
            float front = spec.TrackZ + half;
            float rear = spec.TrackZ - half;
            float first = float.IsNaN(spec.RoadFrontZ) ? front - spec.RoadInset : spec.RoadFrontZ;
            float last = float.IsNaN(spec.RoadRearZ) ? rear + spec.RoadInset : spec.RoadRearZ;
            float backRise = float.IsNaN(spec.SprocketRaise) ? spec.EndWheelRaise : spec.SprocketRaise;
            var points = new List<TrackStation>(3 * (count + 1) + 1);
            points.Add(new TrackStation(front, spec.EndWheelRaise, 1f));
            for (int i = 0; i < count; i++)
                points.Add(new TrackStation(Mathf.Lerp(first, last, i / (float)Mathf.Max(1, count - 1)), 0f, 1f));
            points.Add(new TrackStation(rear, backRise, 1f));
            if (ai) return points.ToArray();

            for (int i = 0; i <= count; i++)
            {
                TrackStation a = points[i], b = points[i + 1];
                int parts = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(a.Z - b.Z) / (1.65f * spec.WheelRadius)), 1, 3);
                if (parts == 1) continue;
                bool end = i == 0 || i == count;
                float fraction = 1f / parts;
                if (end)
                {
                    if (Mathf.Max(a.Rise, b.Rise) <= Suspension.StaticCompression) continue;
                    if (i == 0) a.Share = fraction;
                    else b.Share = fraction;
                }
                else
                {
                    float taken = 0.5f * (1f - fraction);
                    a.Share -= taken;
                    b.Share -= taken;
                }
                points[i] = a;
                points[i + 1] = b;
                for (int j = 1; j < parts; j++)
                {
                    float t = j * fraction;
                    float rise = end ? Mathf.Lerp(Mathf.Max(a.Rise, Suspension.StaticCompression),
                        Mathf.Max(b.Rise, Suspension.StaticCompression), t) : 0f;
                    points.Add(new TrackStation(Mathf.Lerp(a.Z, b.Z, t), rise, fraction, true));
                }
            }

            float middle = 0.5f * (first + last);
            float extent = Mathf.Max(0.01f, 0.5f * (first - last));
            float mean = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                TrackStation p = points[i];
                float arm = Mathf.Clamp((p.Z - middle) / extent, -1f, 1f);
                p.Damping = arm * arm;
                if (p.Rise == 0f) mean += p.Share * p.Damping / count;
                points[i] = p;
            }
            float bias = Mathf.Clamp(1.7f * middle / Mathf.Max(0.01f, extent * mean), -0.9f, 0.9f);
            for (int i = 0; i < points.Count; i++)
            {
                TrackStation p = points[i];
                p._stiffnessDelta = p.Rise == 0f ? spec.Tuning.StiffnessDelta : 0f;
                p._endDamping = p.Damping * spec.Tuning.EndDamping;
                float arm = Mathf.Clamp((p.Z - middle) / extent, -1f, 1f);
                p._impactDamping = spec.Tuning.ImpactDamping * (1f - bias * arm);
                p.Damping = 1f + 0.35f * (p.Damping - mean);
                points[i] = p;
            }
            return points.ToArray();
        }
    }
}
