using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using Mirage;
using NuclearOption.Networking;

namespace PlayableVehicles
{
    internal static class VehicleAccess
    {
        public const string DeniedText = "Only your purchased vehicles can be driven";

        private static bool _rulesShown;
        private static bool _clientHasRules;
        private static bool _clientAllowSpectatorNeutral;
        private static bool _clientAllowStaticEmplacements;
        private static int _clientMaxVehicles = 6;
        private static string _clientBlacklistRaw = "";
        private static string _clientPricesRaw = "";
        private static float _clientMultiplier = 1f;
        private static bool _clientMultiplyCustom;

        private static string _parsedBlacklistRaw;
        private static readonly HashSet<string> _blacklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string _parsedPricesRaw;
        private static readonly Dictionary<string, float> _priceOverrides = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        private static int _exportedCount = -1;

        public static VehicleAccessMode Mode => ModConfig.VehicleAccess.Value;
        public static bool AllowSpectatorNeutral => !NetBridge.IsServer && _clientHasRules
            ? _clientAllowSpectatorNeutral
            : ModConfig.AllowSpectatorNeutralVehicles.Value;
        public static bool AllowStaticEmplacements => !NetBridge.IsServer && _clientHasRules
            ? _clientAllowStaticEmplacements
            : ModConfig.AllowStaticEmplacements.Value;
        public static int MaxVehiclesPerPlayer => !NetBridge.IsServer && _clientHasRules
            ? _clientMaxVehicles
            : ModConfig.MaxVehiclesPerPlayer.Value;

        public static bool CanDrive(Player player, GroundVehicle vehicle, bool localHost)
        {
            if (player == null || vehicle == null) return false;
            if (player.HQ == null) return AllowSpectatorNeutral && vehicle.NetworkHQ == null;
            if (Mode == VehicleAccessMode.Open) return true;
            if (localHost && !ModConfig.HostFollowsAccess.Value) return true;

            if (PurchaseServer.TryGetBuyer(vehicle, out Player buyer))
            {
                return buyer == null || PurchaseServer.IsBuyer(vehicle, player);
            }
            return vehicle.Networkowner == player;
        }

        public static bool CanDriveShip(Player player, Ship ship, bool localHost)
        {
            if (player == null || ship == null) return false;
            if (player.HQ == null) return AllowSpectatorNeutral && ship.NetworkHQ == null;
            if (Mode == VehicleAccessMode.Open) return true;
            if (localHost && !ModConfig.HostFollowsAccess.Value) return true;

            if (PurchaseServer.TryGetShipBuyer(ship, out Player buyer))
            {
                return buyer == null || PurchaseServer.IsShipBuyer(ship, player);
            }
            return false;
        }

        public static bool IsBlacklisted(UnitDefinition definition)
        {
            if (definition == null) return false;
            EnsureBlacklistParsed();
            if (_blacklist.Count == 0) return false;
            return (!string.IsNullOrEmpty(definition.jsonKey) && _blacklist.Contains(definition.jsonKey))
                || (!string.IsNullOrEmpty(definition.unitName) && _blacklist.Contains(definition.unitName));
        }

        public static bool TryGetPriceOverride(UnitDefinition definition, out float price)
        {
            EnsurePricesParsed();
            return TryGetRule(definition, _priceOverrides, out price);
        }

        public static bool TryGetRule<T>(UnitDefinition definition, Dictionary<string, T> rules, out T value)
        {
            value = default;
            if (definition == null) return false;
            return (!string.IsNullOrEmpty(definition.jsonKey) && rules.TryGetValue(definition.jsonKey, out value))
                || (!string.IsNullOrEmpty(definition.unitName) && rules.TryGetValue(definition.unitName, out value));
        }

        public static float Price(UnitDefinition definition, float original)
        {
            bool remote = NetBridge.IsClientOnly;
            bool custom = TryGetPriceOverride(definition, out float price);
            return CalculatePrice(custom ? price : original, custom,
                remote ? _clientMultiplier : ModConfig.VehiclePriceMultiplier.Value,
                remote ? _clientMultiplyCustom : ModConfig.ApplyMultiplierToCustomPrices.Value);
        }

        public static float CalculatePrice(float price, bool custom, float multiplier, bool multiplyCustom)
        {
            if (custom && !multiplyCustom) return price;
            if (float.IsNaN(multiplier) || multiplier < 0.1f || multiplier > 10f) multiplier = 1f;
            return (float)Math.Min((double)price * multiplier, float.MaxValue);
        }

        public static void OnServerRules(INetworkPlayer _, PvServerRules message)
        {
            _clientHasRules = true;
            _clientAllowSpectatorNeutral = message.AllowSpectatorNeutral;
            _clientAllowStaticEmplacements = message.AllowStaticEmplacements;
            _clientMaxVehicles = message.MaxVehiclesPerPlayer > 0 ? message.MaxVehiclesPerPlayer : 6;
            _clientBlacklistRaw = message.UnitBlacklist ?? "";
            _clientPricesRaw = message.VehiclePriceOverrides ?? "";
            _clientMultiplier = message.VehiclePriceMultiplier;
            _clientMultiplyCustom = message.ApplyMultiplierToCustomPrices;
            _parsedBlacklistRaw = null;
            _parsedPricesRaw = null;

            if (message.Access == VehicleAccessMode.OwnVehicles && !_rulesShown)
            {
                _rulesShown = true;
                ModLog.Notify("Server rules: " + DeniedText);
            }
        }

        public static void ClientReset()
        {
            _rulesShown = false;
            _clientHasRules = false;
            _clientAllowSpectatorNeutral = false;
            _clientAllowStaticEmplacements = false;
            _clientMaxVehicles = 6;
            _clientBlacklistRaw = "";
            _clientPricesRaw = "";
            _clientMultiplier = 1f;
            _clientMultiplyCustom = false;
            _parsedBlacklistRaw = null;
            _parsedPricesRaw = null;
        }

        public static void ExportUnitsList(Encyclopedia encyclopedia)
        {
            if (encyclopedia == null) return;
            int vCount = encyclopedia.vehicles != null ? encyclopedia.vehicles.Count : 0;
            int sCount = encyclopedia.ships != null ? encyclopedia.ships.Count : 0;
            int total = vCount * 1000 + sCount;
            if (total == _exportedCount) return;
            _exportedCount = total;

            try
            {
                string dir = Paths.ConfigPath;
                if (string.IsNullOrEmpty(dir)) return;
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "PlayableVehicles_Units.txt");

                var sb = new StringBuilder();
                sb.AppendLine("# ==============================================================================");
                sb.AppendLine("# PlayableVehicles - Discovered Controllable Units");
                sb.AppendLine("# ==============================================================================");
                sb.AppendLine("# Copy the ID (first column) into BepInEx\\config\\PlayableVehicles.cfg under [Server]:");
                sb.AppendLine("#");
                sb.AppendLine("#   Blacklist example:");
                sb.AppendLine("#     UnitBlacklist = MBT, Truck2-MLRS, HLT-MART");
                sb.AppendLine("#");
                sb.AppendLine("#   Custom price example (supports k / M / B suffixes):");
                sb.AppendLine("#     VehiclePriceOverrides = MBT=15M, HLT-MART=25M, LightTruck1_AA=500k");
                sb.AppendLine("#");
                sb.AppendLine("# (Display Name also works, e.g. Type-12 MBT, but ID is recommended.)");
                sb.AppendLine("# ==============================================================================");
                sb.AppendLine();

                int idW = 24;
                int nameW = 36;
                int typeW = 8;
                if (encyclopedia.vehicles != null)
                {
                    foreach (VehicleDefinition def in encyclopedia.vehicles)
                    {
                        if (def == null || def.unitPrefab == null || def.unitPrefab.GetComponent<GroundVehicle>() == null) continue;
                        if (!string.IsNullOrEmpty(def.jsonKey)) idW = Math.Max(idW, def.jsonKey.Length);
                        if (!string.IsNullOrEmpty(def.unitName)) nameW = Math.Max(nameW, def.unitName.Length);
                        typeW = Math.Max(typeW, def.vehicleType.ToString().Length);
                    }
                }
                if (encyclopedia.ships != null)
                {
                    foreach (ShipDefinition def in encyclopedia.ships)
                    {
                        if (def == null || def.unitPrefab == null || def.unitPrefab.GetComponent<Ship>() == null) continue;
                        if (!string.IsNullOrEmpty(def.jsonKey)) idW = Math.Max(idW, def.jsonKey.Length);
                        if (!string.IsNullOrEmpty(def.unitName)) nameW = Math.Max(nameW, def.unitName.Length);
                    }
                }

                string fmtGround = "{0,-" + idW + "} | {1,-" + nameW + "} | {2,-" + typeW + "} | {3}";
                string fmtSimple = "{0,-" + idW + "} | {1,-" + nameW + "} | {2}";
                string sepGround = new string('-', idW) + "-+-" + new string('-', nameW) + "-+-" + new string('-', typeW) + "-+-" + new string('-', 13);
                string sepSimple = new string('-', idW) + "-+-" + new string('-', nameW) + "-+-" + new string('-', 13);

                sb.AppendLine("[Ground Vehicles]");
                sb.AppendLine(string.Format(fmtGround, "ID", "Name", "Type", "Default Price"));
                sb.AppendLine(sepGround);
                if (encyclopedia.vehicles != null)
                {
                    foreach (VehicleDefinition def in encyclopedia.vehicles)
                    {
                        if (def == null || def.unitPrefab == null || def.unitPrefab.GetComponent<GroundVehicle>() == null) continue;
                        if (VehicleDriver.IsStaticDefinition(def)) continue;
                        sb.AppendLine(string.Format(fmtGround,
                            def.jsonKey ?? "", def.unitName ?? "", def.vehicleType, UnitConverter.ValueReading(VehicleShop.BasePrice(def))));
                    }
                    sb.AppendLine();
                    sb.AppendLine("[Static Emplacements]");
                    sb.AppendLine(string.Format(fmtSimple, "ID", "Name", "Default Price"));
                    sb.AppendLine(sepSimple);
                    foreach (VehicleDefinition def in encyclopedia.vehicles)
                    {
                        if (def == null || def.unitPrefab == null || def.unitPrefab.GetComponent<GroundVehicle>() == null) continue;
                        if (!VehicleDriver.IsStaticDefinition(def)) continue;
                        sb.AppendLine(string.Format(fmtSimple,
                            def.jsonKey ?? "", def.unitName ?? "", UnitConverter.ValueReading(VehicleShop.BasePrice(def))));
                    }
                }

                sb.AppendLine();
                sb.AppendLine("[Ships]");
                sb.AppendLine(string.Format(fmtSimple, "ID", "Name", "Default Price"));
                sb.AppendLine(sepSimple);
                if (encyclopedia.ships != null)
                {
                    foreach (ShipDefinition def in encyclopedia.ships)
                    {
                        if (def == null || def.unitPrefab == null || def.unitPrefab.GetComponent<Ship>() == null) continue;
                        sb.AppendLine(string.Format(fmtSimple,
                            def.jsonKey ?? "", def.unitName ?? "", UnitConverter.ValueReading(ShipShop.BasePrice(def))));
                    }
                }

                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception e)
            {
                ModLog.Warning("Failed to write PlayableVehicles_Units.txt: " + e.Message);
            }
        }

        private static void EnsureBlacklistParsed()
        {
            string raw = !NetBridge.IsServer && _clientHasRules ? _clientBlacklistRaw : (ModConfig.UnitBlacklist.Value ?? "");
            if (raw == _parsedBlacklistRaw) return;
            _parsedBlacklistRaw = raw;
            _blacklist.Clear();
            string[] parts = SplitRules(raw);
            for (int i = 0; i < parts.Length; i++)
            {
                string item = parts[i].Trim();
                if (item.Length > 0) _blacklist.Add(item);
            }
        }

        private static void EnsurePricesParsed()
        {
            string raw = !NetBridge.IsServer && _clientHasRules ? _clientPricesRaw : (ModConfig.VehiclePriceOverrides.Value ?? "");
            if (raw == _parsedPricesRaw) return;
            _parsedPricesRaw = raw;
            _priceOverrides.Clear();
            foreach (string entry in SplitRules(raw))
            {
                if (TrySplitPriceRule(entry, out string key, out string value) && TryParsePrice(value, out float price))
                    _priceOverrides[key] = price;
            }
        }

        public static string[] SplitRules(string raw)
        {
            return (raw ?? "").Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool TrySplitPriceRule(string entry, out string key, out string value)
        {
            int equals = entry.IndexOf('=');
            key = equals > 0 ? entry.Substring(0, equals).Trim() : "";
            value = equals >= 0 ? entry.Substring(equals + 1).Trim() : "";
            return key.Length > 0;
        }

        public static bool TryParsePrice(string text, out float price)
        {
            price = 0f;
            if (string.IsNullOrEmpty(text)) return false;
            float mult = 1f;
            char last = char.ToUpperInvariant(text[text.Length - 1]);
            if (last == 'M')
            {
                mult = 1f;
                text = text.Substring(0, text.Length - 1).Trim();
            }
            else if (last == 'K')
            {
                mult = 0.001f;
                text = text.Substring(0, text.Length - 1).Trim();
            }
            else if (last == 'B')
            {
                mult = 1000f;
                text = text.Substring(0, text.Length - 1).Trim();
            }
            text = text.Replace(',', '.');
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float num) || num < 0f) return false;
            price = num * mult;
            return !float.IsNaN(price) && !float.IsInfinity(price);
        }
    }
}
