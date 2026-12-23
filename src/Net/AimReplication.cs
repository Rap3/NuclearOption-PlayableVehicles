namespace PlayableVehicles
{
    internal static class AimReplication
    {
        public static bool Unchanged(float deltaSqr, float rangeSqr)
        {
            float threshold = rangeSqr * 4e-8f;
            return deltaSqr < (threshold < 0.01f ? 0.01f : threshold > 1f ? 1f : threshold);
        }
    }
}
