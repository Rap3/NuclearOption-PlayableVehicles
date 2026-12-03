using System;
using HarmonyLib;

namespace PlayableVehicles
{
    [HarmonyPatch(typeof(Turret), "FixedUpdate")]
    internal static class Turret_FixedUpdate_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("Turret.FixedUpdate patch");

        private static bool Prefix(Turret __instance)
        {
            try
            {
                Unit attached = GameAccess.TurretAttachedUnit(__instance);
                if (!ControlRegistry.TurretsOverridden(attached)) return true;

                if (attached is Ship)
                {
                    ShipWeapons weapons = ShipDriver.WeaponsFor(attached);
                    if (weapons != null) return !weapons.IsManual(__instance);
                    return !ShipTurretSync.IsRemoteManual(__instance);
                }
                if (attached is Building)
                {
                    BuildingWeapons bw = BuildingSession.WeaponsFor(attached);
                    if (bw != null) return !bw.IsManual(__instance);
                    return !BuildingTurretSync.IsRemoteManual(__instance);
                }

                return PointDefence.RunsVanilla(__instance);
            }
            catch (Exception e)
            {
                Errors.Report(e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Turret), "ChooseTarget")]
    internal static class Turret_ChooseTarget_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("Turret.ChooseTarget patch");

        private static bool Prefix(Turret __instance)
        {
            try
            {
                return GameAccess.TurretFireControl == null || GameAccess.TurretFireControl(__instance) == null;
            }
            catch (Exception e)
            {
                Errors.Report(e);
                return true;
            }
        }
    }
}
