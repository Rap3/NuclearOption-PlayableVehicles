using System;
using HarmonyLib;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class SelfDamage
    {
        public static bool Protects(Unit unit)
        {
            if (unit is Ship ship)
                return ControlRegistry.IsControlled(ship) || ShipDriver.WeaponsFor(ship) != null;
            return unit is GroundVehicle && ControlRegistry.IsControlled(unit);
        }

        public static bool IsOwnDamage(Unit target, PersistentID dealer)
        {
            return dealer.IsValid && target != null && target.persistentID == dealer && Protects(target);
        }
    }

    [OptionalPatch("ignore direct bullet hits on the firing player vehicle")]
    [HarmonyPatch(typeof(Unit), nameof(Unit.RegisterHit))]
    internal static class Unit_RegisterHit_SelfHit_Patch
    {
        private static bool Prefix(Unit __instance, Unit __0)
        {
            return !ReferenceEquals(__instance, __0) || !SelfDamage.Protects(__instance);
        }
    }

    [OptionalPatch("ignore direct self hits submitted by clients")]
    [HarmonyPatch(typeof(Unit), "HitOnPhysicsFrame")]
    internal static class Unit_HitOnPhysicsFrame_SelfHit_Patch
    {
        private static bool Prefix(Unit __instance, Unit __0)
        {
            return !ReferenceEquals(__instance, __0) || !SelfDamage.Protects(__instance);
        }
    }

    [OptionalPatch("prevent self-damage on controlled vehicles and ships")]
    [HarmonyPatch(typeof(UnitPart), nameof(UnitPart.TakeDamage))]
    internal static class UnitPart_TakeDamage_SelfDamage_Patch
    {
        private static bool Prefix(UnitPart __instance, PersistentID __5)
        {
            if (__instance == null) return true;
            return !SelfDamage.IsOwnDamage(__instance.parentUnit, __5);
        }
    }

    [OptionalPatch("hit markers for bullet hits")]
    [HarmonyPatch(typeof(Unit), nameof(Unit.RegisterHit))]
    internal static class Unit_RegisterHit_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("Unit.RegisterHit patch");

        private static void Postfix(Unit __instance, Unit __0, Vector3 __1, Vector3 __2, WeaponInfo __3, bool __runOriginal)
        {
            if (!__runOriginal) return;
            try
            {
                HitFeedback.OnBulletHit(__instance, __0, __1, __2, __3);
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }

    [OptionalPatch("hit markers for damage, kill messages of owned vehicles")]
    [HarmonyPatch(typeof(Unit), nameof(Unit.RecordDamage))]
    internal static class Unit_RecordDamage_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("Unit.RecordDamage patch");

        private static void Postfix(Unit __instance, PersistentID __0, float __1)
        {
            try
            {
                HitFeedback.OnDamage(__instance, __0, __1);
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
            try
            {
                OwnedUnitKills.OnDamage(__instance, __0, __1);
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
        }
    }
}
