using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class DeployParts
    {
        private static readonly Type PartType = typeof(GroundVehicle).GetNestedType("DeployablePart", BindingFlags.NonPublic);
        private static readonly FieldInfo AmountField =
            PartType?.GetField("deployedAmount", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly AccessTools.FieldRef<object, float> Amount =
            AmountField != null ? AccessTools.FieldRefAccess<object, float>(AmountField) : null;

        public static bool Available => Amount != null && GameAccess.GroundVehicleDeployableParts != null;

        private static readonly FieldInfo DeployingField =
            PartType?.GetField("deploying", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo StaysField =
            PartType?.GetField("staysDeployed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        public static bool AnyMoving(GroundVehicle vehicle)
        {
            if (vehicle == null) return false;
            if (LauncherArmPose.InProgress(vehicle) || HltTbmPose.Moving(vehicle)) return true;
            if (!Available) return false;
            Array parts = GameAccess.GroundVehicleDeployableParts(vehicle);
            if (parts == null || parts.Length == 0) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                object part = parts.GetValue(i);
                if (part == null) continue;
                float amount = Amount(part);
                if (amount > 0f && amount < 1f) return true;
            }
            return false;
        }

        public static bool NeedsStow(GroundVehicle vehicle)
        {
            if (vehicle == null || !Available) return false;
            Array parts = GameAccess.GroundVehicleDeployableParts(vehicle);
            if (parts == null || parts.Length == 0) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                object part = parts.GetValue(i);
                if (part == null) continue;
                if (StaysField != null && (bool)StaysField.GetValue(part)) continue;
                bool deploying = DeployingField != null && (bool)DeployingField.GetValue(part);
                if (deploying || Amount(part) > 0.01f) return true;
            }
            return false;
        }
    }
}
