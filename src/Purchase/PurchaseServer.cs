using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Mirage;
using Channel = Mirage.Channel;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class PurchaseServer
    {
        private const float GateClearDistance = 25f;
        private const float BusyTimeout = 30f;

        private sealed class GateLock
        {
            public GroundVehicle Vehicle;
            public float Time;
        }

        private static readonly Dictionary<(ulong, PurchasePoint.PointKind, uint, VehicleShop.CooldownGroup), float> _nextPurchaseTime =
            new Dictionary<(ulong, PurchasePoint.PointKind, uint, VehicleShop.CooldownGroup), float>();
        private static readonly Dictionary<(ulong, PurchasePoint.PointKind, uint), float> _nextShipPurchaseTime =
            new Dictionary<(ulong, PurchasePoint.PointKind, uint), float>();
        private static readonly Dictionary<VehicleDepot, GateLock> _gates = new Dictionary<VehicleDepot, GateLock>();
        private static readonly Dictionary<Unit, float> _paid = new Dictionary<Unit, float>();
        private static readonly Dictionary<(ulong, bool), float> _nextRoster = new Dictionary<(ulong, bool), float>();
        private static readonly Dictionary<GroundVehicle, Player> _buyers = new Dictionary<GroundVehicle, Player>();
        private static readonly Dictionary<GroundVehicle, ulong> _buyerKeys = new Dictionary<GroundVehicle, ulong>();
        private static readonly List<GroundVehicle> _deadBuyers = new List<GroundVehicle>();
        private static readonly Dictionary<Ship, Player> _shipBuyers = new Dictionary<Ship, Player>();
        private static readonly Dictionary<Ship, ulong> _shipBuyerKeys = new Dictionary<Ship, ulong>();
        private static readonly List<Ship> _deadShipBuyers = new List<Ship>();

        public static bool TryGetBuyer(GroundVehicle vehicle, out Player buyer)
        {
            return _buyers.TryGetValue(vehicle, out buyer);
        }

        public static bool TryGetShipBuyer(Ship ship, out Player buyer)
        {
            return _shipBuyers.TryGetValue(ship, out buyer);
        }

        public static bool IsShipBuyer(Ship ship, Player player)
        {
            if (_shipBuyers.TryGetValue(ship, out Player buyer) && buyer == player) return true;
            return _shipBuyerKeys.TryGetValue(ship, out ulong key) && key == PlayerKey(player);
        }

        public static int CountPlayerUnits(Player player)
        {
            if (player == null) return 0;
            PruneBuyers();
            PruneShipBuyers();
            ulong key = PlayerKey(player);
            int count = 0;
            foreach (KeyValuePair<GroundVehicle, ulong> pair in _buyerKeys)
            {
                if (pair.Key != null && !pair.Key.disabled && pair.Value == key) count++;
            }
            foreach (KeyValuePair<Ship, ulong> pair in _shipBuyerKeys)
            {
                if (pair.Key != null && !pair.Key.disabled && pair.Value == key) count++;
            }
            return count;
        }

        public static void OnRequest(INetworkPlayer connection, PvPurchaseRequest message)
        {
            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            PurchasePoint point = PurchasePoint.Resolve(message.PointKind, message.PointId);
            VehicleDefinition definition = CapabilityCatalog.Resolve<VehicleDefinition>(message.JsonKey);

            VehicleShop.Result result = TryPurchase(player, point, definition, message.Deploy, out GroundVehicle vehicle, out float wait);
            if (definition == null) result = VehicleShop.Result.CatalogMismatch;
            connection.Send(new PvPurchaseReply
            {
                RequestId = message.RequestId,
                Result = result,
                JsonKey = message.JsonKey,
                VehicleId = vehicle != null ? vehicle.persistentID.Id : 0u,
                Wait = wait,
            }, Channel.Reliable);
        }

        public static void OnShipRequest(INetworkPlayer connection, PvShipPurchaseRequest message)
        {
            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            PurchasePoint point = PurchasePoint.Resolve(PurchasePoint.PointKind.Airbase, message.AirbaseId);
            ShipDefinition definition = CapabilityCatalog.Resolve<ShipDefinition>(message.JsonKey);

            VehicleShop.Result result = TryPurchaseShip(player, point, definition, out Ship ship, out float wait);
            if (definition == null) result = VehicleShop.Result.CatalogMismatch;
            connection.Send(new PvShipPurchaseReply
            {
                RequestId = message.RequestId,
                Result = result,
                JsonKey = message.JsonKey,
                ShipId = ship != null ? ship.persistentID.Id : 0u,
                Wait = wait,
            }, Channel.Reliable);
        }

        public static VehicleShop.Result TryPurchaseShip(Player player, PurchasePoint point, ShipDefinition definition,
            out Ship ship, out float wait)
        {
            ship = null;
            wait = 0f;
            if (!NetBridge.IsServer) return VehicleShop.Result.Unavailable;

            VehicleShop.Result result = ShipShop.Check(player, point, definition);
            if (result != VehicleShop.Result.Purchased) return result;
            if (CountPlayerUnits(player) >= VehicleAccess.MaxVehiclesPerPlayer) return VehicleShop.Result.VehicleLimit;

            float now = Time.time;
            var key = (PlayerKey(player), point.Kind, point.Id);
            if (_nextShipPurchaseTime.TryGetValue(key, out float next) && now < next)
            {
                wait = next - now;
                return VehicleShop.Result.Cooldown;
            }

            Physics.SyncTransforms();
            if (!NavalSpots.TryFind(point.Airbase, definition, out Vector3 position, out Quaternion rotation))
            {
                return VehicleShop.Result.NoSpace;
            }

            ship = SpawnShipAt(position, rotation, point.Airbase.CurrentHQ, definition);
            if (ship == null) return VehicleShop.Result.Unavailable;

            float price = ShipShop.Price(definition);
            player.AddAllocation(-price);
            ShipShop.ConsumeWarheads(player.HQ, definition);
            float cooldown = ModConfig.NavalCooldown != null ? ModConfig.NavalCooldown.Value : 30f;
            _nextShipPurchaseTime[key] = now + cooldown;
            wait = cooldown;
            PruneShipBuyers();
            _shipBuyers[ship] = player;
            _shipBuyerKeys[ship] = PlayerKey(player);
            _paid[ship] = price;

            GameAccess.PlayerConvoyDonationMessage(player, definition.unitName);
            ModLog.Info("Ship purchase: " + player + " bought " + definition.unitName + " for " + UnitConverter.ValueReading(price) + " at " + point);
            return VehicleShop.Result.Purchased;
        }

        public static VehicleShop.Result TryPurchase(Player player, PurchasePoint point, VehicleDefinition definition, bool deploy,
            out GroundVehicle vehicle, out float wait)
        {
            vehicle = null;
            wait = 0f;
            if (!NetBridge.IsServer) return VehicleShop.Result.Unavailable;

            VehicleShop.Result result = VehicleShop.Check(player, point, definition);
            if (result != VehicleShop.Result.Purchased) return result;
            if (CountPlayerUnits(player) >= VehicleAccess.MaxVehiclesPerPlayer) return VehicleShop.Result.VehicleLimit;

            float now = Time.time;
            var cooldownKey = (PlayerKey(player), point.Kind, point.Id, VehicleShop.Group(definition));
            if (_nextPurchaseTime.TryGetValue(cooldownKey, out float next) && now < next)
            {
                wait = next - now;
                return VehicleShop.Result.Cooldown;
            }

            float price = VehicleShop.Price(definition);
            if (point.Depot != null)
            {
                VehicleDepot depot = point.Depot;
                if (IsGateBusy(depot, now)) return VehicleShop.Result.DepotBusy;
                vehicle = Spawn(depot, definition, player, !deploy || VehicleDriver.IsStaticDefinition(definition));
                if (vehicle == null) return VehicleShop.Result.Unavailable;
                _gates[depot] = new GateLock { Vehicle = vehicle, Time = now };
            }
            else if (point.Ship != null)
            {
                if (!TryFindShipLandingSpot(point.Ship, definition, out Vector3 position, out Quaternion rotation)) return VehicleShop.Result.NoSpace;
                vehicle = SpawnAt(position, rotation, point.Ship.NetworkHQ, definition, player);
                if (vehicle == null) return VehicleShop.Result.Unavailable;
            }
            else if (point.Fob != null)
            {
                if (FobSystem.IsContested(point.Fob)) return VehicleShop.Result.DepotBusy;
                if (!FobSystem.TryFindSpawnSpot(point.Fob, definition, out Vector3 position, out Quaternion rotation)) return VehicleShop.Result.NoSpace;
                vehicle = SpawnAt(position, rotation, point.Fob.NetworkHQ, definition, player);
                if (vehicle == null) return VehicleShop.Result.Unavailable;
            }
            else
            {
                if (!AirbaseSpots.TryFind(point.Airbase, point.Anchor, definition, out Vector3 position, out Quaternion rotation)) return VehicleShop.Result.NoSpace;
                vehicle = SpawnAt(position, rotation, point.Airbase.CurrentHQ, definition, player);
                if (vehicle == null) return VehicleShop.Result.Unavailable;
            }

            player.AddAllocation(-price);
            VehicleShop.ConsumeWarheads(player.HQ, definition);
            float cooldown = VehicleShop.Cooldown(definition) + (point.IsShip || point.IsFob ? 30f : 0f);
            _nextPurchaseTime[cooldownKey] = now + cooldown;
            wait = cooldown;
            PruneBuyers();
            _buyers[vehicle] = player;
            _buyerKeys[vehicle] = PlayerKey(player);
            _paid[vehicle] = price;

            GameAccess.PlayerConvoyDonationMessage(player, definition.unitName);
            ModLog.Info("Vehicle purchase: " + player + " bought " + definition.unitName + " for " + UnitConverter.ValueReading(price) + " at " + point);
            return VehicleShop.Result.Purchased;
        }

        public static void OnRosterRequest(INetworkPlayer connection, PvRosterRequest request)
        {
            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            if (player == null || player.HQ == null || !NetBridge.IsServer) return;
            var key = (PlayerKey(player), request.Details);
            float now = Time.unscaledTime;
            if (_nextRoster.TryGetValue(key, out float next) && now < next) return;
            _nextRoster[key] = now + 0.2f;
            connection.Send(Roster(player, request), Channel.Reliable);
        }

        public static PvRoster Roster(Player player, PvRosterRequest request)
        {
            var result = new PvRoster { RequestId = request.RequestId, Total = (byte)CountPlayerUnits(player),
                Quotes = System.Array.Empty<SaleQuote>() };
            if (!request.Details || result.Total == 0) return result;
            PurchasePoint point = PurchasePoint.Resolve(request.Kind, request.PointId);
            if (!VehicleShop.IsOwn(point, player.HQ)) return result;
            var quotes = new List<SaleQuote>();
            ulong key = PlayerKey(player);
            void Add(Unit unit)
            {
                if (unit == null || unit.disabled || unit.NetworkHQ != player.HQ || unit.definition == null) return;
                if (_paid.TryGetValue(unit, out float price))
                    quotes.Add(VehicleShop.Quote(unit, price, SaleStatus(player, point, unit)));
            }
            if (request.Naval)
            {
                foreach (var pair in _shipBuyerKeys)
                    if (pair.Value == key) Add(pair.Key);
            }
            else
            {
                foreach (var pair in _buyerKeys)
                    if (pair.Value == key) Add(pair.Key);
            }
            result.Quotes = quotes.ToArray();
            return result;
        }

        public static void OnSellRequest(INetworkPlayer connection, PvSellRequest message)
        {
            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            PurchasePoint point = PurchasePoint.Resolve(message.PointKind, message.PointId);
            UnitRegistry.TryGetUnit(new PersistentID { Id = message.VehicleId }, out Unit unit);
            VehicleShop.Result result = TrySell(player, point, unit, message.ExpectedRefund, out float refund);
            connection.Send(new PvSellReply { Result = result, VehicleId = message.VehicleId, Refund = refund }, Channel.Reliable);
        }

        private static VehicleShop.Result SaleStatus(Player player, PurchasePoint point, Unit unit)
        {
            if (!NetBridge.IsServer || !VehicleShop.Enabled || !ModConfig.Enabled.Value) return VehicleShop.Result.Unavailable;
            if (player == null || player.HQ == null) return VehicleShop.Result.NoFaction;
            if (!VehicleShop.IsOwn(point, player.HQ)) return VehicleShop.Result.DepotUnavailable;
            if (unit == null || unit.disabled || unit.definition == null) return VehicleShop.Result.Unavailable;
            bool naval = unit is Ship;
            if (unit.NetworkHQ != player.HQ || !(unit is Ship ship ? IsShipBuyer(ship, player)
                : unit is GroundVehicle ground && IsBuyer(ground, player))) return VehicleShop.Result.NotYours;
            if (naval && !ShipShop.IsNavalBase(point.Airbase, player.HQ)) return VehicleShop.Result.DepotUnavailable;
            if (ControlRegistry.IsControlled(unit) || KillCredit.TryGetActiveDriver(unit, out _)) return VehicleShop.Result.Occupied;
            if (unit is GroundVehicle vehicle && vehicle.IsSlung()) return VehicleShop.Result.Slung;
            if (!point.InSellRange(unit.transform.position, naval)) return VehicleShop.Result.TooFar;
            if (unit.rb != null && !unit.rb.isKinematic)
            {
                Vector3 v = unit.rb.linearVelocity;
                if (SaleMath.Moving(v.x, v.y, v.z, naval)) return VehicleShop.Result.Moving;
            }
            if (naval && DeckOccupied((Ship)unit)) return VehicleShop.Result.DeckBusy;
            return VehicleShop.Result.ReadyToSell;
        }

        private static bool DeckOccupied(Ship ship)
        {
            if (ship.GetAirbase() == null) return false;
            foreach (Aircraft aircraft in UnitRegistry.allAircraft)
            {
                if (aircraft == null || aircraft.disabled) continue;
                Vector3 p = ship.transform.InverseTransformPoint(aircraft.transform.position);
                if (Mathf.Abs(p.z) <= ship.definition.length * 0.5f + 10f &&
                    Mathf.Abs(p.x) <= ship.definition.width * 0.5f + 10f &&
                    Mathf.Abs(p.y) <= ship.definition.height + 10f) return true;
            }
            return false;
        }

        public static VehicleShop.Result TrySell(Player player, PurchasePoint point, Unit unit, float expected, out float refund)
        {
            refund = 0f;
            VehicleShop.Result status = SaleStatus(player, point, unit);
            if (status != VehicleShop.Result.ReadyToSell) return status;
            if (!_paid.TryGetValue(unit, out float paid)) return VehicleShop.Result.Unavailable;
            float amount = VehicleShop.Quote(unit, paid, status).Refund;
            if (expected != amount) return VehicleShop.Result.QuoteChanged;

            _paid.Remove(unit);
            if (unit is Ship ship)
            {
                _shipBuyers.Remove(ship);
                _shipBuyerKeys.Remove(ship);
            }
            else if (unit is GroundVehicle vehicle)
            {
                _buyers.Remove(vehicle);
                _buyerKeys.Remove(vehicle);
            }
            refund = amount;
            unit.NetworkunitState = Unit.UnitState.Returned;
            unit.Networkdisabled = true;
            UnityEngine.Object.Destroy(unit.gameObject, unit is Ship ? 0.25f : 3f);
            player.AddAllocation(refund);
            ModLog.Info("Vehicle sale: " + player + " sold " + unit.definition.unitName + " for " + UnitConverter.ValueReading(refund) + " at " + point);
            return VehicleShop.Result.Sold;
        }

        public static bool IsBuyer(GroundVehicle vehicle, Player player)
        {
            if (_buyers.TryGetValue(vehicle, out Player buyer) && buyer == player) return true;
            return _buyerKeys.TryGetValue(vehicle, out ulong key) && key == PlayerKey(player);
        }

        internal static ulong PlayerKey(Player player)
        {
            if (player.SteamID != 0UL) return player.SteamID;
            if (player.PlayerIndex > 0) return 0x8000000000000000UL | (uint)player.PlayerIndex;
            return 0x4000000000000000UL | player.NetId;
        }

        private static bool IsGateBusy(VehicleDepot depot, float now)
        {
            if (Time.timeSinceLevelLoad - GameAccess.VehicleDepotLastSpawnedTime(depot) < GameAccess.VehicleDepotSpawnCooldown(depot)) return true;
            if (!_gates.TryGetValue(depot, out GateLock gate)) return false;

            Transform spawn = GameAccess.VehicleDepotSpawnTransform(depot);
            bool stillThere = gate.Vehicle != null && !gate.Vehicle.disabled && spawn != null
                && (gate.Vehicle.transform.position - spawn.position).sqrMagnitude < GateClearDistance * GateClearDistance;
            if (stillThere && now - gate.Time < BusyTimeout) return true;

            _gates.Remove(depot);
            return false;
        }

        private static GroundVehicle Spawn(VehicleDepot depot, VehicleDefinition definition, Player owner, bool driveOut)
        {
            Transform spawn = GameAccess.VehicleDepotSpawnTransform(depot);
            Spawner spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawn == null || spawner == null) return null;

            GameAccess.VehicleDepotLastSpawnedTime(depot) = Time.timeSinceLevelLoad;
            GroundVehicle vehicle = spawner.SpawnVehicle(definition.unitPrefab, spawn.GlobalPosition() + Vector3.up * definition.spawnOffset.y,
                spawn.rotation, Vector3.zero, depot.attachedUnit.NetworkHQ, null, 1f, true, owner);
            if (vehicle == null) return null;

            if (driveOut)
            {
                GameAccess.VehicleDepotMoveVehicleFromDepot(depot, vehicle).Forget();
                vehicle.MoveFromDepot();
            }
            return vehicle;
        }

        private static GroundVehicle SpawnAt(Vector3 position, Quaternion rotation, FactionHQ hq, VehicleDefinition definition, Player owner)
        {
            Spawner spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawner == null || hq == null) return null;
            return spawner.SpawnVehicle(definition.unitPrefab, position.ToGlobalPosition() + Vector3.up * definition.spawnOffset.y,
                rotation, Vector3.zero, hq, null, 1f, true, owner);
        }

        private static readonly float[] LandingForwardOffsets = { 18f, 22f, 27f, 15f, -18f };
        private static readonly float[] LandingLateralOffsets = { 0f, -5f, 5f, -10f, 10f };

        internal static bool TryFindShipLandingSpot(Ship ship, VehicleDefinition definition, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (ship == null || definition == null) return false;

            Transform st = ship.transform;
            Vector3 flatForward = new Vector3(st.forward.x, 0f, st.forward.z);
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            flatForward.Normalize();
            Vector3 flatRight = new Vector3(flatForward.z, 0f, -flatForward.x);

            float radius = Mathf.Max(definition.width, definition.length) * 0.55f + 1f;
            float seaY = Datum.LocalSeaY;
            Vector3 originBase = st.position;

            for (int f = 0; f < LandingForwardOffsets.Length; f++)
            {
                float fwd = LandingForwardOffsets[f];
                for (int l = 0; l < LandingLateralOffsets.Length; l++)
                {
                    Vector3 probe = originBase + flatForward * fwd + flatRight * LandingLateralOffsets[l] + Vector3.up * 30f;
                    if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 60f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }
                    if (hit.point.y < seaY - 0.6f) continue;
                    if (hit.normal.y < 0.8f) continue;

                    Vector3 checkCenter = hit.point + Vector3.up * (radius * 0.6f + 0.5f);
                    if (Physics.CheckSphere(checkCenter, radius * 0.6f, ~(PhysicsLayers.StaticsMask | PhysicsLayers.WaterMask), QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    position = hit.point;
                    Vector3 dir = fwd >= 0f ? flatForward : -flatForward;
                    rotation = Quaternion.LookRotation(dir, hit.normal);
                    return true;
                }
            }
            return false;
        }

        private static Ship SpawnShipAt(Vector3 position, Quaternion rotation, FactionHQ hq, ShipDefinition definition)
        {
            Spawner spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawner == null || hq == null || definition == null || definition.unitPrefab == null) return null;
            Vector3 spawnPosition = position + Vector3.up * definition.spawnOffset.y;
            string uniqueName = definition.unitPrefab.TryGetComponent<Airbase>(out _)
                ? "PV-Ship-" + System.Guid.NewGuid().ToString("N")
                : null;
            return spawner.SpawnShip(definition.unitPrefab, spawnPosition.ToGlobalPosition(), rotation, hq, uniqueName, 1f, true);
        }

        private static void PruneBuyers()
        {
            _deadBuyers.Clear();
            foreach (GroundVehicle vehicle in _buyers.Keys)
            {
                if (vehicle == null || vehicle.disabled) _deadBuyers.Add(vehicle);
            }
            foreach (GroundVehicle vehicle in _deadBuyers)
            {
                _paid.Remove(vehicle);
                _buyers.Remove(vehicle);
                _buyerKeys.Remove(vehicle);
            }
        }

        private static void PruneShipBuyers()
        {
            _deadShipBuyers.Clear();
            foreach (Ship ship in _shipBuyers.Keys)
            {
                if (ship == null || ship.disabled) _deadShipBuyers.Add(ship);
            }
            foreach (Ship ship in _deadShipBuyers)
            {
                _paid.Remove(ship);
                _shipBuyers.Remove(ship);
                _shipBuyerKeys.Remove(ship);
            }
        }

        public static void Reset()
        {
            _nextPurchaseTime.Clear();
            _nextShipPurchaseTime.Clear();
            _gates.Clear();
            _buyers.Clear();
            _buyerKeys.Clear();
            _shipBuyers.Clear();
            _shipBuyerKeys.Clear();
            _deadBuyers.Clear();
            _deadShipBuyers.Clear();
            _paid.Clear();
            _nextRoster.Clear();
        }
    }
}
