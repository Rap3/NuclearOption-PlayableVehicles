using System;
using HarmonyLib;

namespace PlayableVehicles
{
    [OptionalPatch("vehicle owner and purchase hint in map tooltips")]
    [HarmonyPatch(typeof(UnitMapIcon), nameof(UnitMapIcon.GetInfoText))]
    internal static class UnitMapIcon_GetInfoText_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("UnitMapIcon.GetInfoText patch");

        private static void Postfix(UnitMapIcon __instance, ref string __result)
        {
            try
            {
                if (__instance.unit is GroundVehicle vehicle && vehicle.Networkowner != null)
                {
                    __result += "\n" + KillCredit.DisplayName(vehicle.Networkowner);
                    return;
                }
                if (__instance.unit is Ship landingShip && VehicleShop.Enabled && PurchasePoint.IsLandingShip(landingShip)
                    && GameManager.GetLocalHQ(out FactionHQ shipHq) && landingShip.NetworkHQ == shipHq)
                {
                    __result += "\n[GRD]: deploy ground vehicles (+30s cooldown)";
                    return;
                }
                if (__instance.unit is Building fob && VehicleShop.Enabled && FobSystem.IsFob(fob)
                    && GameManager.GetLocalHQ(out FactionHQ fobHq) && fob.NetworkHQ == fobHq)
                {
                    __result += "\n[GRD]: deploy ground vehicles (+30s cooldown)";
                    return;
                }
                if (!VehicleShop.Enabled) return;
                VehicleDepot depot = PurchasePoint.DepotOf(__instance.unit);
                if (depot == null) return;
                if (!GameManager.GetLocalHQ(out FactionHQ hq) || !VehicleShop.IsOwnDepot(depot, hq) || hq.preventDonation) return;
                __result += "\nSelect + [" + ModConfig.ToggleKey.Value + "]: purchase vehicles";
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }

    [OptionalPatch("depot and own vehicle map markers")]
    [HarmonyPatch(typeof(UnitMapIcon), nameof(UnitMapIcon.UpdateIcon))]
    internal static class UnitMapIcon_UpdateIcon_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("UnitMapIcon.UpdateIcon patch");

        private static void Postfix(UnitMapIcon __instance, float __1)
        {
            try
            {
                VehicleDepot depot = PurchasePoint.DepotOf(__instance.unit);
                if (depot != null) DepotMarkers.Update(__instance, depot, __1);
                else if (__instance.unit is GroundVehicle vehicle) OwnVehicleMarkers.Update(__instance, vehicle);
                else if (__instance.unit is Ship ship) DepotMarkers.UpdateLandingShip(__instance, ship, __1);
                else if (__instance.unit is Building building) DepotMarkers.UpdateFob(__instance, building, __1);
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }

    [OptionalPatch("airbase selection for vehicle purchase on the spawn screen")]
    [HarmonyPatch(typeof(AirbaseMapIcon), nameof(AirbaseMapIcon.ClickIcon))]
    internal static class AirbaseMapIcon_ClickIcon_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("AirbaseMapIcon.ClickIcon patch");

        private static bool Prefix(AirbaseMapIcon __instance)
        {
            try
            {
                return !SpawnScreen.SelectAirbase(__instance.airbase);
            }
            catch (Exception e)
            {
                Errors.Report(e);
                return true;
            }
        }
    }

    [OptionalPatch("hide non-naval airbases in NAVAL spawn mode")]
    [HarmonyPatch(typeof(AirbaseMapIcon), nameof(AirbaseMapIcon.UpdateIcon))]
    internal static class AirbaseMapIcon_UpdateIcon_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("AirbaseMapIcon.UpdateIcon patch");

        private static void Postfix(AirbaseMapIcon __instance)
        {
            try
            {
                if (__instance.iconImage == null) return;
                if (!SpawnScreen.NavalMode || !SpawnScreen.Active)
                {
                    if (!__instance.iconImage.enabled) __instance.iconImage.enabled = true;
                    DepotMarkers.UpdateNavalBase(__instance);
                    return;
                }
                bool show = GameManager.GetLocalHQ(out FactionHQ hq) && ShipShop.IsNavalBase(__instance.airbase, hq);
                if (__instance.iconImage.enabled != show) __instance.iconImage.enabled = show;
                DepotMarkers.UpdateNavalBase(__instance);
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }

    [OptionalPatch("filter airbases on ShowAirbases in NAVAL spawn mode")]
    [HarmonyPatch(typeof(DynamicMap), nameof(DynamicMap.ShowAirbases))]
    internal static class DynamicMap_ShowAirbases_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("DynamicMap.ShowAirbases patch");

        private static void Postfix()
        {
            try
            {
                bool naval = SpawnScreen.NavalMode && SpawnScreen.Active;
                FactionHQ hq = null;
                if (naval && !GameManager.GetLocalHQ(out hq)) return;
                foreach (AirbaseMapIcon icon in UnityEngine.Object.FindObjectsOfType<AirbaseMapIcon>())
                {
                    if (icon == null || icon.iconImage == null) continue;
                    bool show = !naval || ShipShop.IsNavalBase(icon.airbase, hq);
                    if (icon.iconImage.enabled != show) icon.iconImage.enabled = show;
                }
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }
}
