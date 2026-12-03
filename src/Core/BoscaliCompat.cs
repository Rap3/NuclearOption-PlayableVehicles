using System;
using System.Reflection;
using HarmonyLib;

namespace PlayableVehicles
{
    internal static class BoscaliCompat
    {
        private static bool _applied;

        public static bool IsDrivingAny =>
            VehicleSession.IsActive || ShipSession.IsActive || BuildingSession.IsActive;

        public static void Apply(Harmony harmony)
        {
            if (_applied || harmony == null) return;
            _applied = true;

            Assembly asm = FindBoscaliAssembly();
            if (asm == null) return;

            int count = 0;
            count += TrySkipWhileDriving(harmony, asm,
                "BoscaliSummer.Features.Hud.Patches.WingviewCameraPatch", "Postfix");
            count += TrySkipWhileDriving(harmony, asm,
                "BoscaliSummer.Features.Hud.Presentation.HudBoard", "TickWingview");
            count += TrySkipWhileDriving(harmony, asm,
                "BoscaliSummer.Features.CockpitControls.Patches.RadialMenuLifecyclePatches", "Update_Prefix",
                returnTrueWhenSkipped: true);
            count += TrySkipWhileDriving(harmony, asm,
                "BoscaliSummer.Features.Command.Presentation.MapUi.MfdMapInteractions", "HandleUnitClick",
                returnFalseBoolWhenSkipped: true);

            if (count > 0) ModLog.Info("BoscaliCompat: applied " + count + " coexistence guard(s) for Boscali-Summer");
        }

        private static Assembly FindBoscaliAssembly()
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = asm.GetName().Name;
                if (name != null && name.IndexOf("BoscaliSummer", StringComparison.OrdinalIgnoreCase) >= 0) return asm;
            }
            return null;
        }

        private static int TrySkipWhileDriving(Harmony harmony, Assembly asm, string typeName, string methodName,
            bool returnTrueWhenSkipped = false, bool returnFalseBoolWhenSkipped = false)
        {
            try
            {
                Type type = asm.GetType(typeName, false);
                if (type == null) return 0;
                MethodInfo target = AccessTools.DeclaredMethod(type, methodName);
                if (target == null) return 0;

                string prefixName = returnTrueWhenSkipped
                    ? nameof(SkipReturnTrue)
                    : returnFalseBoolWhenSkipped
                        ? nameof(SkipReturnFalse)
                        : nameof(SkipVoid);
                MethodInfo prefix = typeof(BoscaliCompat).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic);
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                return 1;
            }
            catch (Exception e)
            {
                ModLog.Warning("BoscaliCompat: failed to guard " + typeName + "." + methodName + ": " + e.Message);
                return 0;
            }
        }

        private static bool SkipVoid()
        {
            return !IsDrivingAny;
        }

        private static bool SkipReturnTrue(ref bool __result)
        {
            if (!IsDrivingAny) return true;
            __result = true;
            return false;
        }

        private static bool SkipReturnFalse(ref bool __result)
        {
            if (!IsDrivingAny) return true;
            __result = false;
            return false;
        }
    }
}
