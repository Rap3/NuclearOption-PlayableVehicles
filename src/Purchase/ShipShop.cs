using System;
using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipShop
    {
        private static readonly Dictionary<ShipDefinition, VehicleShop.Arsenal> _arsenals =
            new Dictionary<ShipDefinition, VehicleShop.Arsenal>();

        private static bool? _hasFixedBasesOnMap;
        private static MapSettings _map;
        private static readonly Dictionary<Airbase, bool> _coastalCache = new Dictionary<Airbase, bool>();

        private const int MinLargeHangars = 3;
        private const float MinLargeRunwayLength = 500f;

        public static void Reset()
        {
            _hasFixedBasesOnMap = null;
            _map = null;
            _coastalCache.Clear();
        }

        private static readonly string[] AllowedNavalBases =
        {
            "Vigil Cay Naval Airbase",
            "South Coast Enrichment Plant",
            "EnrichmentPlantSouth",
            "North Coast Enrichment Plant",
            "EnrichmentPlantNorth",
            "Maris Airport",
        };

        public static List<ShipDefinition> Catalog
        {
            get
            {
                Encyclopedia encyclopedia = Encyclopedia.i;
                return encyclopedia != null ? encyclopedia.ships : null;
            }
        }

        public static bool TryGet(int index, out ShipDefinition definition)
        {
            List<ShipDefinition> catalog = Catalog;
            definition = catalog != null && index >= 0 && index < catalog.Count ? catalog[index] : null;
            return definition != null && definition.unitPrefab != null && definition.unitPrefab.GetComponent<Ship>() != null;
        }

        public static int IndexOf(ShipDefinition definition)
        {
            List<ShipDefinition> catalog = Catalog;
            return catalog != null ? catalog.IndexOf(definition) : -1;
        }

        public static float BasePrice(ShipDefinition definition)
        {
            if (definition == null) return 0f;
            Unit unit = definition.unitPrefab != null ? definition.unitPrefab.GetComponent<Unit>() : null;
            return definition.value + VehicleShop.SafeAmmoValue(unit).Total;
        }

        public static float Price(ShipDefinition definition)
        {
            if (definition == null) return 0f;
            return VehicleAccess.Price(definition, BasePrice(definition));
        }

        public static bool IsNavalBase(Airbase airbase, FactionHQ hq)
        {
            if (airbase == null || airbase.disabled || airbase.AttachedAirbase) return false;
            if (hq != null && airbase.CurrentHQ != hq) return false;

            MapSettings map = NavalSpots.CurrentMap;
            if (map == null || FactionRegistry.airbaseLookup == null || FactionRegistry.airbaseLookup.Count == 0) return false;
            if (map != _map)
            {
                Reset();
                _map = map;
            }
            if (_coastalCache.TryGetValue(airbase, out bool cached)) return cached;
            bool eligible = HasFixedBasesOnMap() ? MatchesAllowedName(airbase) : HasLargeAirfield(airbase);
            if (!eligible) return false;

            ShipDefinition smallest = SmallestShip();
            if (smallest == null || map.MapSize.x <= 0f || map.MapSize.y <= 0f) return false;
            bool coastal = NavalSpots.HasDeepWater(map, airbase, smallest);
            _coastalCache[airbase] = coastal;
            return coastal;
        }

        private static bool MatchesAllowedName(Airbase airbase)
        {
            string display = airbase.SavedAirbase != null ? airbase.SavedAirbase.DisplayName : null;
            string unique = airbase.SavedAirbase != null ? airbase.SavedAirbase.UniqueName : null;
            string objName = airbase.name;

            for (int i = 0; i < AllowedNavalBases.Length; i++)
            {
                string target = AllowedNavalBases[i];
                if ((!string.IsNullOrEmpty(display) && string.Equals(display, target, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(unique) && string.Equals(unique, target, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(objName) && string.Equals(objName, target, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasFixedBasesOnMap()
        {
            if (_hasFixedBasesOnMap.HasValue) return _hasFixedBasesOnMap.Value;

            foreach (Airbase ab in FactionRegistry.airbaseLookup.Values)
            {
                if (ab != null && !ab.AttachedAirbase && MatchesAllowedName(ab))
                {
                    _hasFixedBasesOnMap = true;
                    return true;
                }
            }
            _hasFixedBasesOnMap = false;
            return false;
        }

        private static bool HasLargeAirfield(Airbase airbase)
        {
            if (airbase.hangars == null || airbase.hangars.Count < MinLargeHangars) return false;
            if (airbase.runways == null || airbase.runways.Length == 0) return false;
            for (int i = 0; i < airbase.runways.Length; i++)
            {
                Airbase.Runway runway = airbase.runways[i];
                if (runway != null && runway.Length >= MinLargeRunwayLength) return true;
            }
            return false;
        }

        private static ShipDefinition SmallestShip()
        {
            ShipDefinition smallest = null;
            List<ShipDefinition> catalog = Catalog;
            for (int i = 0; catalog != null && i < catalog.Count; i++)
            {
                if (!TryGet(i, out ShipDefinition candidate)) continue;
                if (smallest == null || candidate.length < smallest.length) smallest = candidate;
            }
            return smallest;
        }

        public static VehicleShop.Result Check(Player player, PurchasePoint point, ShipDefinition definition)
        {
            if (!VehicleShop.Enabled || !ModConfig.Enabled.Value || definition == null) return VehicleShop.Result.Unavailable;
            if (player == null || player.HQ == null) return VehicleShop.Result.NoFaction;
            if (point == null || !point.IsAirbase || !IsNavalBase(point.Airbase, player.HQ)) return VehicleShop.Result.DepotUnavailable;
            VehicleShop.Result restriction = Restriction(player, definition);
            if (restriction != VehicleShop.Result.Purchased) return restriction;
            if (player.Allocation < Price(definition)) return VehicleShop.Result.InsufficientFunds;
            return VehicleShop.Result.Purchased;
        }

        public static VehicleShop.Result Restriction(Player player, ShipDefinition definition)
        {
            if (VehicleAccess.IsBlacklisted(definition)) return VehicleShop.Result.Blacklisted;
            VehicleShop.Arsenal arsenal = GetArsenal(definition);
            MissionManager mission = NetworkSceneSingleton<MissionManager>.i;
            if (mission == null || (!arsenal.Nuclear && !arsenal.Ballistic)) return VehicleShop.Result.Purchased;

            if (!MissionManager.AllowTactical()) return VehicleShop.Result.Escalation;
            if (!arsenal.Nuclear) return VehicleShop.Result.Purchased;

            int rank = player != null ? player.PlayerRank : 0;
            if (rank < mission.tacticalMinRank) return VehicleShop.Result.Rank;
            if (arsenal.Strategic)
            {
                if (!MissionManager.AllowStrategic()) return VehicleShop.Result.Escalation;
                if (rank < mission.strategicMinRank) return VehicleShop.Result.Rank;
            }
            if (player == null || player.HQ == null || player.HQ.GetWarheadStockpile() < arsenal.Warheads) return VehicleShop.Result.Warheads;
            return VehicleShop.Result.Purchased;
        }

        public static VehicleShop.Arsenal GetArsenal(ShipDefinition definition)
        {
            if (_arsenals.TryGetValue(definition, out VehicleShop.Arsenal arsenal)) return arsenal;

            arsenal = new VehicleShop.Arsenal();
            if (definition != null && definition.unitPrefab != null)
            {
                foreach (Weapon weapon in definition.unitPrefab.GetComponentsInChildren<Weapon>(true))
                {
                    WeaponInfo info = weapon != null ? weapon.info : null;
                    if (info == null) continue;
                    if (info.nuclear)
                    {
                        arsenal.Nuclear = true;
                        arsenal.Strategic |= info.strategic;
                        arsenal.Warheads += Mathf.Max(1, weapon.ammo);
                    }
                    else if (info.missile && info.overHorizon)
                    {
                        arsenal.Ballistic = true;
                    }
                }
            }
            _arsenals[definition] = arsenal;
            return arsenal;
        }

        public static string RestrictionText(VehicleShop.Result restriction, ShipDefinition definition)
        {
            VehicleShop.Arsenal arsenal = GetArsenal(definition);
            MissionManager mission = NetworkSceneSingleton<MissionManager>.i;
            switch (restriction)
            {
                case VehicleShop.Result.Escalation:
                    return arsenal.Strategic && MissionManager.AllowTactical()
                        ? "Requires strategic nuclear escalation"
                        : "Requires tactical nuclear escalation";
                case VehicleShop.Result.Rank:
                    float rank = mission == null ? 0f : arsenal.Strategic && MissionManager.AllowTactical() ? mission.strategicMinRank : mission.tacticalMinRank;
                    return string.Format("Minimum rank {0:F0} required", rank);
                case VehicleShop.Result.Warheads:
                    return string.Format("Not enough warheads ({0} needed)", arsenal.Warheads);
                case VehicleShop.Result.Blacklisted:
                    return "Disabled by server blacklist";
                default:
                    return "Unavailable";
            }
        }

        public static void ConsumeWarheads(FactionHQ hq, ShipDefinition definition)
        {
            int needed = GetArsenal(definition).Warheads;
            if (needed <= 0 || hq == null) return;
            foreach (Airbase airbase in FactionRegistry.airbaseLookup.Values)
            {
                if (needed <= 0) break;
                if (airbase == null || airbase.CurrentHQ != hq || !airbase.HasStorage()) continue;
                int take = Mathf.Min(needed, airbase.GetWarheads());
                if (take <= 0) continue;
                airbase.RemoveWarheads(take);
                needed -= take;
            }
        }

        public static float Cooldown => ModConfig.NavalCooldown != null ? ModConfig.NavalCooldown.Value : 30f;

        public static List<PurchasePoint> AllOwnBases(FactionHQ hq)
        {
            var result = new List<PurchasePoint>();
            if (hq == null) return result;
            List<PurchasePoint> own = PurchasePoint.AllOwn(hq);
            for (int i = 0; i < own.Count; i++)
            {
                if (IsNavalBase(own[i].Airbase, hq)) result.Add(own[i]);
            }
            return result;
        }

        public static string Describe(VehicleShop.Result result, ShipDefinition definition)
        {
            switch (result)
            {
                case VehicleShop.Result.Purchased: return (definition != null ? definition.unitName : "Ship") + " launched";
                case VehicleShop.Result.NoFaction: return "Join a faction to purchase ships";
                case VehicleShop.Result.CatalogMismatch: return "Host could not resolve this ship's catalog key";
                case VehicleShop.Result.DepotUnavailable: return "Ships cannot be purchased at this base";
                case VehicleShop.Result.NoSpace: return "No clear deep water near this base";
                case VehicleShop.Result.Cooldown: return "Ship purchase is not available yet";
                case VehicleShop.Result.InsufficientFunds: return "Insufficient funds";
                case VehicleShop.Result.VehicleLimit: return "Vehicle limit reached (" + VehicleAccess.MaxVehiclesPerPlayer + ")";
                case VehicleShop.Result.Blacklisted:
                case VehicleShop.Result.Escalation:
                case VehicleShop.Result.Rank:
                case VehicleShop.Result.Warheads: return definition != null ? RestrictionText(result, definition) : "Not available yet";
                default: return "Ship purchase is not available";
            }
        }
    }
}
