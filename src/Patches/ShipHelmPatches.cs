using HarmonyLib;

namespace PlayableVehicles
{
    [OptionalPatch("Ship helm input ownership")]
    [HarmonyPatch(typeof(ShipAI), "ShipAI_DelayedUpdate")]
    internal static class ShipAiDelayedPatch
    {
        private static bool Prefix(Ship ___ship) => !ControlRegistry.IsControlled(___ship);
    }

    [OptionalPatch("Ship helm hold override")]
    [HarmonyPatch(typeof(ShipAI), nameof(ShipAI.HoldPosition))]
    internal static class ShipAiHoldPatch
    {
        private static bool Prefix(Ship ___ship) => !ControlRegistry.IsControlled(___ship);
    }
}
