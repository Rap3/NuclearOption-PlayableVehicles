using UnityEngine;

namespace PlayableVehicles
{
    internal readonly struct TrackTransmission
    {
        public readonly float Left, Right, BrakeLeft, BrakeRight;

        private TrackTransmission(float left, float right, float brakeLeft, float brakeRight)
        {
            Left = left;
            Right = right;
            BrakeLeft = brakeLeft;
            BrakeRight = brakeRight;
        }

        private static float Pull(in TrackBelt belt, float request, float steering)
        {
            if (belt.Load <= 0f) return request;
            float limit = belt.Capacity * (1.10f - 0.32f * belt.Slide);
            return Mathf.Lerp(request, Mathf.Min(request, limit), Mathf.Max(steering, belt.Slide));
        }

        public static TrackTransmission Split(float engine, float turn, float brake, float hullSpeed,
            TrackBelt left, TrackBelt right)
        {
            float rawLeft = engine * 0.5f + turn;
            float rawRight = engine * 0.5f - turn;
            float speed = left.Load > 0f && right.Load > 0f
                ? 0.5f * (left.ContactSpeed + right.ContactSpeed) : hullSpeed;
            float travel = Mathf.InverseLerp(1.5f, 3.5f, Mathf.Abs(speed));
            if (travel <= 0f || engine * speed < 0f || left.Load + right.Load <= 0f
                || (turn == 0f && engine == 0f))
                return new TrackTransmission(rawLeft, rawRight, brake, brake);

            float direction = Mathf.Sign(speed);
            bool outerLeft = turn * direction >= 0f;
            TrackBelt outer = outerLeft ? left : right;
            TrackBelt inner = outerLeft ? right : left;
            float effort = Mathf.Abs(turn);
            float steering = Mathf.Clamp01(2f * effort / Mathf.Max(1f, left.Capacity + right.Capacity));
            float outside, inside, brakeOut = brake, brakeIn = brake;
            if (brake > 0f)
            {
                outside = inside = 0f;
                brakeOut *= 1f - 0.85f * steering;
                brakeIn += (1f - brake) * steering;
                brakeIn *= 1f - 0.24f * steering * inner.Slide;
            }
            else
            {
                float half = 0.5f * Mathf.Abs(engine);
                outside = Pull(outer, half + effort, steering);
                inside = half >= effort ? Pull(inner, half - effort, steering)
                    : -Mathf.Min(effort - half, inner.TurnBrake);

                float vOut = direction * outer.ShaftSpeed;
                float vIn = direction * inner.ShaftSpeed;
                float power = Mathf.Abs(engine * speed);
                if (inside < 0f)
                    power += 0.85f * -inside * Mathf.Max(0f, Mathf.Min(vIn, direction * inner.ContactSpeed));
                float required = outside * Mathf.Max(0f, Mathf.Max(vOut, direction * outer.ContactSpeed))
                    + Mathf.Max(0f, inside) * Mathf.Max(0f, Mathf.Max(vIn, direction * inner.ContactSpeed));
                if (required > power)
                {
                    float scale = power / required;
                    outside *= scale;
                    if (inside > 0f) inside *= scale;
                }
            }

            return new TrackTransmission(
                Mathf.Lerp(rawLeft, direction * (outerLeft ? outside : inside), travel),
                Mathf.Lerp(rawRight, direction * (outerLeft ? inside : outside), travel),
                Mathf.Lerp(brake, outerLeft ? brakeOut : brakeIn, travel),
                Mathf.Lerp(brake, outerLeft ? brakeIn : brakeOut, travel));
        }
    }
}
