using HarmonyLib;

namespace PlayableVehicles
{
    [OptionalPatch("AI missile targeting without weapon info")]
    [HarmonyPatch(typeof(CombatAI), nameof(CombatAI.LookForMissileTargets))]
    internal static class CombatAI_LookForMissileTargets_Patch
    {
        private static bool Prefix(Aircraft __0, Unit __1, WeaponStation __2)
        {
            return __0 != null && __0.NetworkHQ != null && __1 != null
                && __2 != null && __2.WeaponInfo != null;
        }
    }
}
