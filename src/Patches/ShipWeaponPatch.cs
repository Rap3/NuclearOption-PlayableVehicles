using HarmonyLib;

namespace PlayableVehicles
{
    [HarmonyPatch(typeof(WeaponStation), "Fire")]
    internal static class WeaponStation_Fire_ShipMode
    {
        private static bool Prefix(WeaponStation __instance)
        {
            ShipWeapons weapons = ShipDriver.WeaponsForStation(__instance);
            if (weapons != null && !weapons.AllowsStation(__instance)) return false;
            return BuildingSession.AllowsStation(__instance);
        }
    }

    [HarmonyPatch(typeof(WeaponStation), "LaunchMount")]
    internal static class WeaponStation_LaunchMount_ShipMode
    {
        private static bool Prefix(WeaponStation __instance)
        {
            ShipWeapons weapons = ShipDriver.WeaponsForStation(__instance);
            if (weapons != null && !weapons.AllowsStation(__instance)) return false;
            return BuildingSession.AllowsStation(__instance);
        }
    }
}
