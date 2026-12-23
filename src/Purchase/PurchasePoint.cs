using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class PurchasePoint
    {
        public enum PointKind : byte
        {
            Depot,
            Airbase,
            Ship,
            Fob,
        }

        private const float DepotSellRadius = 200f;
        private const float AirbaseSellRadius = 800f;
        private const string LandingCraftKey = "LandingCraft1";

        private static readonly Dictionary<Object, PurchasePoint> _cache = new Dictionary<Object, PurchasePoint>();

        public readonly VehicleDepot Depot;
        public readonly Airbase Airbase;
        public readonly Ship Ship;
        public readonly Building Fob;

        private PurchasePoint(VehicleDepot depot, Airbase airbase, Ship ship, Building fob)
        {
            Depot = depot;
            Airbase = airbase;
            Ship = ship;
            Fob = fob;
        }

        public static VehicleDepot DepotFor(Unit unit)
        {
            if (unit == null || !unit.TryGetComponent(out VehicleDepot depot)) return null;
            return depot.attachedUnit == unit ? depot : null;
        }

        public static PurchasePoint Of(VehicleDepot depot)
        {
            if (depot == null || depot.attachedUnit == null) return null;
            if (!_cache.TryGetValue(depot, out PurchasePoint point)) _cache[depot] = point = new PurchasePoint(depot, null, null, null);
            return point;
        }

        public static PurchasePoint Of(Airbase airbase)
        {
            if (airbase == null) return null;
            if (!_cache.TryGetValue(airbase, out PurchasePoint point)) _cache[airbase] = point = new PurchasePoint(null, airbase, null, null);
            return point;
        }

        public static PurchasePoint Of(Ship ship)
        {
            if (!IsLandingShip(ship)) return null;
            if (!_cache.TryGetValue(ship, out PurchasePoint point)) _cache[ship] = point = new PurchasePoint(null, null, ship, null);
            return point;
        }

        public static PurchasePoint Of(Building fob)
        {
            if (!FobSystem.IsFob(fob)) return null;
            if (!_cache.TryGetValue(fob, out PurchasePoint point)) _cache[fob] = point = new PurchasePoint(null, null, null, fob);
            return point;
        }

        public static bool IsLandingShip(Ship ship)
        {
            return ship != null && !ship.disabled && ship.definition != null && ship.definition.jsonKey == LandingCraftKey;
        }

        public static void Reset()
        {
            _cache.Clear();
        }

        public PointKind Kind => Depot != null ? PointKind.Depot : Airbase != null ? PointKind.Airbase : Ship != null ? PointKind.Ship : PointKind.Fob;
        public bool IsAirbase => Airbase != null;
        public bool IsShip => Ship != null;
        public bool IsFob => Fob != null;

        public uint Id => Depot != null ? Depot.attachedUnit.persistentID.Id : Airbase != null ? Airbase.NetId : Ship != null ? Ship.persistentID.Id : Fob != null ? Fob.persistentID.Id : 0u;

        public static PurchasePoint Resolve(PointKind kind, uint id)
        {
            if (kind == PointKind.Depot)
            {
                return UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = id }), out Unit unit) ? Of(DepotFor(unit)) : null;
            }
            if (kind == PointKind.Ship)
            {
                return UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = id }), out Unit unit) ? Of(unit as Ship) : null;
            }
            if (kind == PointKind.Fob)
            {
                return UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = id }), out Unit unit) ? Of(unit as Building) : null;
            }
            foreach (Airbase airbase in FactionRegistry.airbaseLookup.Values)
            {
                if (airbase != null && airbase.NetId == id) return Of(airbase);
            }
            return null;
        }

        public bool Alive => Depot != null ? Depot.attachedUnit != null && !Depot.Disabled : Airbase != null ? !Airbase.disabled : Ship != null ? !Ship.disabled : Fob != null && !Fob.disabled;

        public string Name
        {
            get
            {
                if (Depot != null) return Depot.attachedUnit.unitName;
                if (Ship != null) return Ship.unitName;
                if (Fob != null) return "FOB";
                if (Airbase != null && Airbase.SavedAirbase != null && !string.IsNullOrEmpty(Airbase.SavedAirbase.DisplayName)) return Airbase.SavedAirbase.DisplayName;
                return Airbase != null ? Airbase.name : "";
            }
        }

        public string SortKey => Depot != null ? "1" + Depot.attachedUnit.UniqueName
            : Ship != null ? "2" + Ship.unitName
            : Fob != null ? "3" + Fob.persistentID.Id
            : Airbase != null && Airbase.SavedAirbase != null ? "0" + Airbase.SavedAirbase.UniqueName : "";

        public Transform Anchor
        {
            get
            {
                if (Depot != null) return Depot.transform;
                if (Ship != null) return Ship.transform;
                if (Fob != null) return Fob.transform;
                if (Airbase == null) return null;
                if (IsValidLandTransform(Airbase.MapTower != null ? Airbase.MapTower.transform : null)) return Airbase.MapTower.transform;
                if (IsValidLandTransform(Airbase.center)) return Airbase.center;
                if (Airbase.hangars != null)
                {
                    for (int i = 0; i < Airbase.hangars.Count; i++)
                    {
                        Hangar h = Airbase.hangars[i];
                        if (h != null && IsValidLandTransform(h.transform)) return h.transform;
                    }
                }
                if (Airbase.runways != null)
                {
                    for (int i = 0; i < Airbase.runways.Length; i++)
                    {
                        Airbase.Runway r = Airbase.runways[i];
                        if (r != null && IsValidLandTransform(r.Start)) return r.Start;
                    }
                }
                return Airbase.center != null ? Airbase.center : Airbase.transform;
            }
        }

        private static bool IsValidLandTransform(Transform t)
        {
            return t != null && t.gameObject.scene.IsValid() && t.position.y > Datum.LocalSeaY;
        }

        public float SellRadius => IsAirbase ? AirbaseSellRadius : DepotSellRadius;

        public bool IsOwn(FactionHQ hq)
        {
            if (hq == null || !Alive) return false;
            if (Depot != null) return Depot.attachedUnit.NetworkHQ == hq;
            if (Ship != null) return Ship.NetworkHQ == hq && IsLandingShip(Ship);
            if (Fob != null) return Fob.NetworkHQ == hq && FobSystem.IsFob(Fob);
            return !Airbase.AttachedAirbase && Airbase.CurrentHQ == hq;
        }

        public Transform SaleAnchor(bool naval) => naval && Airbase != null
            ? (Airbase.center != null ? Airbase.center : Airbase.transform) : Anchor;

        public float SaleRadius(bool naval) => naval ? NavalSpots.MaxRadius : SellRadius;

        public bool InSellRange(Vector3 position, bool naval)
        {
            Transform anchor = SaleAnchor(naval);
            if (anchor == null) return false;
            Vector3 delta = position - anchor.position;
            return SaleMath.InRange(delta.x, delta.y, delta.z, SaleRadius(naval), naval);
        }

        public static List<PurchasePoint> AllOwn(FactionHQ hq)
        {
            var points = new List<PurchasePoint>();
            if (hq == null) return points;
            foreach (Airbase airbase in FactionRegistry.airbaseLookup.Values)
            {
                PurchasePoint point = Of(airbase);
                if (point != null && point.IsOwn(hq)) points.Add(point);
            }
            foreach (VehicleDepot depot in Object.FindObjectsByType<VehicleDepot>(UnityEngine.FindObjectsSortMode.InstanceID))
            {
                PurchasePoint point = Of(depot);
                if (point != null && point.IsOwn(hq)) points.Add(point);
            }
            foreach (Ship ship in Object.FindObjectsByType<Ship>(UnityEngine.FindObjectsSortMode.InstanceID))
            {
                PurchasePoint point = Of(ship);
                if (point != null && point.IsOwn(hq)) points.Add(point);
            }
            foreach (Building building in Object.FindObjectsByType<Building>(UnityEngine.FindObjectsSortMode.InstanceID))
            {
                PurchasePoint point = Of(building);
                if (point != null && point.IsOwn(hq)) points.Add(point);
            }
            points.Sort((a, b) => string.CompareOrdinal(a.SortKey, b.SortKey));
            return points;
        }

        public override string ToString()
        {
            return (IsAirbase ? "airbase " : IsShip ? "landing ship " : IsFob ? "FOB " : "depot ") + Name;
        }
    }
}
