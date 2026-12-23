using HarmonyLib;

namespace PlayableVehicles
{
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ResetGame))]
    internal static class GameManager_ResetGame_Patch
    {
        private static void Postfix()
        {
            ModState.ResetAll();
        }
    }
}
