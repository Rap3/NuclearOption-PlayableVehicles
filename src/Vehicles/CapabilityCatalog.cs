using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class UnitCapabilities
    {
        public readonly UnitDefinition Definition;
        public readonly GameObject Prefab;
        public readonly string Key;
        public readonly string Name;
        public readonly string Category;
        public readonly string Drive;
        public readonly string Camera;
        public readonly float BasePrice;
        public readonly bool Supported;
        public readonly int Stations, Guns, Launchers, Turrets;
        public readonly bool Radar, Rearm, FlightDeck;
        public readonly string InspectionError;

        public UnitCapabilities(UnitDefinition definition, string inspectionError = null)
        {
            Definition = definition;
            Key = definition.jsonKey;
            Name = definition.unitName;
            Prefab = definition.unitPrefab;
            InspectionError = inspectionError;
            if (Prefab == null || inspectionError != null) return;
            Unit unit;
            if (definition is VehicleDefinition ground)
            {
                var vehicle = Prefab.GetComponent<GroundVehicle>();
                if (vehicle == null) return;
                unit = vehicle;
                bool stationary = VehicleDriver.IsStatic(vehicle);
                Category = stationary ? "Static emplacement" : "Ground / " + ground.vehicleType;
                Drive = stationary ? "stationary" : TankSpec.ByPrefab.ContainsKey(Prefab.name) ? "tracked (profile)"
                    : WheeledSpec.ByPrefab.ContainsKey(Prefab.name) ? "wheeled (profile)" : Prefab.GetComponent<PvVehicle>()?.DriveReport ?? "game drive";
                Camera = "ground";
                BasePrice = VehicleShop.BasePrice(ground);
            }
            else if (definition is ShipDefinition naval)
            {
                unit = Prefab.GetComponent<Ship>();
                if (unit == null) return;
                Category = "Naval / " + naval.shipType;
                Drive = "ship";
                Camera = ShipCameraProfiles.HasPreset(Key) ? "ship preset" : "automatic ship camera";
                BasePrice = ShipShop.BasePrice(naval);
                FlightDeck = Prefab.GetComponent<Airbase>() != null;
            }
            else return;

            Stations = unit.weaponStations?.Count ?? 0;
            Guns = Prefab.GetComponentsInChildren<Gun>(true).Length;
            Launchers = Prefab.GetComponentsInChildren<MissileLauncher>(true).Length;
            Turrets = Prefab.GetComponentsInChildren<Turret>(true).Length;
            Radar = Prefab.GetComponentInChildren<global::Radar>(true) != null;
            Rearm = Prefab.GetComponentInChildren<Rearmer>(true) != null;
            Supported = true;
        }
    }

    internal static class CapabilityCatalog
    {
        private static readonly List<UnitCapabilities> Profiles = new List<UnitCapabilities>();
        private static readonly Dictionary<(bool ship, string key), UnitCapabilities> ByKey =
            new Dictionary<(bool, string), UnitCapabilities>();
        private static bool _reportDirty = true;

        public static IReadOnlyList<UnitCapabilities> Refresh(Encyclopedia encyclopedia, bool force = false)
        {
            int index = 0;
            bool changed = force;
            if (encyclopedia != null)
            {
                Scan(encyclopedia.vehicles, force, ref index, ref changed);
                Scan(encyclopedia.ships, force, ref index, ref changed);
            }
            if (index < Profiles.Count)
            {
                Profiles.RemoveRange(index, Profiles.Count - index);
                changed = true;
            }
            if (!changed) return Profiles;
            ByKey.Clear();
            foreach (UnitCapabilities profile in Profiles)
            {
                if (string.IsNullOrWhiteSpace(profile.Key)) continue;
                var key = (profile.Definition is ShipDefinition, profile.Key);
                if (ByKey.TryGetValue(key, out UnitCapabilities previous) && previous?.Definition != profile.Definition)
                    ByKey[key] = null;
                else ByKey[key] = profile;
            }
            _reportDirty = true;
            return Profiles;
        }

        private static void Scan<T>(List<T> definitions, bool force, ref int index, ref bool changed) where T : UnitDefinition
        {
            if (definitions == null) return;
            foreach (T definition in definitions)
            {
                if (definition == null) continue;
                UnitCapabilities old = index < Profiles.Count ? Profiles[index] : null;
                if (force || old == null || old.Definition != definition || old.Prefab != definition.unitPrefab
                    || old.Key != definition.jsonKey || old.Name != definition.unitName)
                {
                    UnitCapabilities profile;
                    try
                    {
                        profile = new UnitCapabilities(definition);
                    }
                    catch (Exception e)
                    {
                        profile = new UnitCapabilities(definition, e.GetType().Name + ": " + e.Message);
                    }
                    if (old == null) Profiles.Add(profile);
                    else Profiles[index] = profile;
                    changed = true;
                }
                index++;
            }
        }

        public static T Resolve<T>(string key) where T : UnitDefinition
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            Refresh(Encyclopedia.i);
            return ByKey.TryGetValue((typeof(T) == typeof(ShipDefinition), key), out UnitCapabilities profile)
                && profile != null && profile.Supported ? profile.Definition as T : null;
        }

        public static void UpdateReport(Encyclopedia encyclopedia)
        {
            Refresh(encyclopedia);
            if (!_reportDirty || string.IsNullOrEmpty(Paths.ConfigPath)) return;
            try
            {
                var report = new StringBuilder();
                report.AppendLine("# PlayableVehicles - discovered unit capabilities");
                report.AppendLine("# Use ID in UnitBlacklist and VehiclePriceOverrides (e.g. MBT=15M). Prices are game defaults.");
                report.AppendLine("# Counts describe prefab components, including inactive children. Runtime-only equipment may not be visible here.");
                report.AppendLine("ID | Name | Category | Default price | Network purchase key | Detected capabilities");
                foreach (UnitCapabilities p in Profiles)
                {
                    string keyStatus = string.IsNullOrWhiteSpace(p.Key) ? "missing key"
                        : ByKey[(p.Definition is ShipDefinition, p.Key)] == null ? "duplicate key" : "unique";
                    string details = p.Supported
                        ? $"drive={p.Drive}, camera={p.Camera}, stations={p.Stations}, turrets={p.Turrets}, guns={p.Guns}, missile launchers={p.Launchers}, radar={p.Radar}, rearm={p.Rearm}, airbase={p.FlightDeck}"
                        : p.InspectionError ?? (p.Prefab == null ? "missing prefab" : "missing GroundVehicle/Ship component");
                    report.AppendLine($"{p.Key} | {p.Name} | {p.Category ?? "unsupported"} | {(p.Supported ? UnitConverter.ValueReading(p.BasePrice) : "-")} | {keyStatus} | {details}");
                }
                Directory.CreateDirectory(Paths.ConfigPath);
                File.WriteAllText(Path.Combine(Paths.ConfigPath, "PlayableVehicles_Units.txt"), report.ToString(), Encoding.UTF8);
                _reportDirty = false;
            }
            catch (Exception e)
            {
                ModLog.Warning("Failed to write PlayableVehicles_Units.txt: " + e.Message);
            }
        }
    }
}
