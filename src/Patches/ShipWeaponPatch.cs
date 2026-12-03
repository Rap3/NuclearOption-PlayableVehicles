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

    [OptionalPatch("prevent self-damage from own ship turrets")]
    [HarmonyPatch(typeof(UnitPart), nameof(UnitPart.TakeDamage))]
    internal static class UnitPart_TakeDamage_ShipSelfDamage
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("UnitPart.TakeDamage ship self-damage patch");

        private static bool Prefix(UnitPart __instance, PersistentID __5)
        {
            try
            {
                if (__instance == null || __5.Id == 0) return true;
                if (__instance.parentUnit is Ship ship
                    && __5.Id == ship.persistentID.Id
                    && (ControlRegistry.IsControlled(ship) || ShipDriver.WeaponsFor(ship) != null))
                {
                    return false;
                }
            }
            catch (System.Exception e)
            {
                Errors.Report(e);
            }
            return true;
        }
    }
}
