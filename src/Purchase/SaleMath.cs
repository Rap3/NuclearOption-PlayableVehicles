using System;

namespace PlayableVehicles
{
    internal static class SaleMath
    {
        public static float Refund(float paid, float value, float hull, float ammoValue, float ammoShare)
        {
            if (!(paid > 0f) || float.IsInfinity(paid)) return 0f;
            float weight = ammoValue > 0f ? ammoValue / (Math.Max(0f, value) + ammoValue) : 0f;
            float fraction = (1f - weight) * hull + weight * ammoShare;
            return fraction > 0f ? paid * Math.Min(1f, fraction) : 0f;
        }

        public static bool InRange(float x, float y, float z, float radius, bool naval)
            => x * x + z * z + (naval ? 0f : y * y) <= radius * radius;

        public static bool Moving(float vx, float vy, float vz, bool naval)
            => vx * vx + vz * vz + (naval ? 0f : vy * vy) > 1f;
    }
}
