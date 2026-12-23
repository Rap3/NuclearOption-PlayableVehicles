using System;
using HarmonyLib;
using UnityEngine;

namespace PlayableVehicles
{
    [OptionalPatch("suppress ground vehicle dust on snow")]
    [HarmonyPatch(typeof(GroundVehicle), nameof(GroundVehicle.ContactDustParticles))]
    internal static class ContactDustPatch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("GroundVehicle.ContactDustParticles");

        private static bool Prefix(GroundVehicle __instance, Vector3 __0)
        {
            try
            {
                if (!ModConfig.Enabled.Value || __instance.speed <= 2f) return true;
                CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
                if (camera == null || (camera.transform.position - __instance.transform.position).sqrMagnitude > 3000f * 3000f)
                    return true;
                return SurfaceMap.AllowsTerrainDust(__0);
            }
            catch (Exception e)
            {
                Errors.Report(e);
                return true;
            }
        }
    }
}
