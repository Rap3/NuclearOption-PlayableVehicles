using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class PurchaseClient
    {
        private const float ReplyTimeout = 3f;
        private const float ReplyGiveUp = 15f;

        private static bool _pending;
        private static float _pendingSince;
        private struct Purchase
        {
            public PurchasePoint.PointKind Kind;
            public uint PointId;
            public bool Deploy;
            public bool IsShip;
        }

        private static readonly Dictionary<uint, Purchase> _requests = new Dictionary<uint, Purchase>();
        private static uint _latestId;
        private static bool _pendingDeploy;
        private static bool _late;
        private static readonly Dictionary<(PurchasePoint.PointKind, uint, VehicleShop.CooldownGroup), float> _cooldownUntil =
            new Dictionary<(PurchasePoint.PointKind, uint, VehicleShop.CooldownGroup), float>();
        private static readonly Dictionary<(PurchasePoint.PointKind, uint), float> _shipCooldownUntil =
            new Dictionary<(PurchasePoint.PointKind, uint), float>();
        private const float PossessTimeout = 5f;
        private static uint _possessId;
        private static bool _possessIsShip;
        private static float _possessUntil;
        private static bool _possessLate;

        public static bool Pending => _pending;
        public static float CooldownRemaining(PurchasePoint point, VehicleDefinition definition)
        {
            if (point == null || definition == null) return 0f;
            return _cooldownUntil.TryGetValue((point.Kind, point.Id, VehicleShop.Group(definition)), out float until)
                ? Mathf.Max(0f, until - Time.unscaledTime)
                : 0f;
        }
        public static float ShipCooldownRemaining(PurchasePoint point)
        {
            if (point == null) return 0f;
            return _shipCooldownUntil.TryGetValue((point.Kind, point.Id), out float until)
                ? Mathf.Max(0f, until - Time.unscaledTime)
                : 0f;
        }

        public static void Request(PurchasePoint point, VehicleDefinition definition, bool deploy = false)
        {
            if (_pending || point == null || definition == null) return;
            if (VehicleShop.IndexOf(definition) < 0) return;

            if (NetBridge.IsServer)
            {
                GameManager.GetLocalPlayer(out Player player);
                VehicleShop.Result result = PurchaseServer.TryPurchase(player, point, definition, deploy, out GroundVehicle vehicle, out float wait);
                OnResult(point.Kind, point.Id, result, definition, wait, vehicle != null ? vehicle.persistentID.Id : 0u, deploy, false);
                return;
            }

            if (!ClientLink.CanSendRequests())
            {
                if (deploy) DeployFailed();
                return;
            }

            if (!CanRequestByKey(definition, deploy)) return;
            uint id = BeginPurchase(point, deploy, false);
            NetBridge.SendToServer(new PvPurchaseRequest { RequestId = id, PointKind = point.Kind, PointId = point.Id, JsonKey = definition.jsonKey, Deploy = deploy }, Channel.Reliable);
        }

        private static uint? _saleId;
        private static float _saleDeadline;
        public static bool SalePending => _saleId.HasValue && Time.unscaledTime < _saleDeadline;
        public static void Sell(PurchasePoint point, Unit vehicle, float expectedRefund)
        {
            if (point == null || vehicle == null || SalePending) return;
            if (NetBridge.IsServer)
            {
                GameManager.GetLocalPlayer(out Player player);
                VehicleShop.Result result = PurchaseServer.TrySell(player, point, vehicle, expectedRefund, out float refund);
                OnSold(result, vehicle.definition, refund);
                return;
            }
            if (!ClientLink.CanSendRequests()) return;
            _saleId = vehicle.persistentID.Id;
            _saleDeadline = Time.unscaledTime + 6f;
            NetBridge.SendToServer(new PvSellRequest { ExpectedRefund = expectedRefund, VehicleId = vehicle.persistentID.Id, PointKind = point.Kind, PointId = point.Id }, Channel.Reliable);
        }

        public static void OnSellReply(INetworkPlayer _, PvSellReply message)
        {
            if (_saleId != message.VehicleId) return;
            _saleId = null;
            UnitDefinition definition = UnitRegistry.TryGetUnit(new PersistentID { Id = message.VehicleId }, out Unit unit) && unit != null ? unit.definition : null;
            OnSold(message.Result, definition, message.Refund);
        }

        private static void OnSold(VehicleShop.Result result, UnitDefinition definition, float refund)
        {
            SaleRoster.Reset();
            string text = result == VehicleShop.Result.Sold
                ? (definition != null ? definition.unitName : "Vehicle") + " sold: +" + UnitConverter.ValueReading(refund)
                : VehicleShop.Describe(result, definition as VehicleDefinition);
            ModLog.Notify(text);
            if (result != VehicleShop.Result.Sold) VehicleSelectionMenu.ShowNotice(text);
        }

        public static void OnReply(INetworkPlayer _, PvPurchaseReply message)
        {
            if (!FinishPurchase(message.RequestId, false, out Purchase purchase, out bool late)) return;
            VehicleDefinition definition = CapabilityCatalog.Resolve<VehicleDefinition>(message.JsonKey);
            OnResult(purchase.Kind, purchase.PointId, message.Result, definition, message.Wait, message.VehicleId, purchase.Deploy, late);
        }

        public static void RequestShip(PurchasePoint point, ShipDefinition definition, bool deploy = false)
        {
            if (_pending || point == null || !point.IsAirbase || definition == null) return;
            if (ShipShop.IndexOf(definition) < 0) return;

            if (NetBridge.IsServer)
            {
                GameManager.GetLocalPlayer(out Player player);
                VehicleShop.Result result = PurchaseServer.TryPurchaseShip(player, point, definition, out Ship ship, out float wait);
                OnShipResult(point.Kind, point.Id, result, definition, wait, ship != null ? ship.persistentID.Id : 0u, deploy, false);
                return;
            }

            if (!ClientLink.CanSendRequests())
            {
                if (deploy) DeployFailed();
                return;
            }

            if (!CanRequestByKey(definition, deploy)) return;
            uint id = BeginPurchase(point, deploy, true);
            NetBridge.SendToServer(new PvShipPurchaseRequest { RequestId = id, AirbaseId = point.Id, JsonKey = definition.jsonKey, Deploy = deploy }, Channel.Reliable);
        }

        public static void OnShipReply(INetworkPlayer _, PvShipPurchaseReply message)
        {
            if (!FinishPurchase(message.RequestId, true, out Purchase purchase, out bool late)) return;
            ShipDefinition definition = CapabilityCatalog.Resolve<ShipDefinition>(message.JsonKey);
            OnShipResult(purchase.Kind, purchase.PointId, message.Result, definition, message.Wait, message.ShipId, purchase.Deploy, late);
        }

        private static bool CanRequestByKey<T>(T definition, bool deploy) where T : UnitDefinition
        {
            if (CapabilityCatalog.Resolve<T>(definition.jsonKey) == definition) return true;
            ModLog.Notify("Cannot purchase this unit online: missing or ambiguous catalog key");
            if (deploy) DeployFailed();
            return false;
        }

        private static uint BeginPurchase(PurchasePoint point, bool deploy, bool isShip)
        {
            uint id = unchecked(++_latestId);
            _requests.Add(id, new Purchase { Kind = point.Kind, PointId = point.Id, Deploy = deploy, IsShip = isShip });
            _pending = true;
            _pendingSince = Time.unscaledTime;
            _pendingDeploy = deploy;
            _late = false;
            if (_possessLate) _possessId = 0;
            return id;
        }

        private static bool FinishPurchase(uint id, bool isShip, out Purchase purchase, out bool late)
        {
            late = id != _latestId || _late || !_pending;
            if (!_requests.TryGetValue(id, out purchase) || purchase.IsShip != isShip) return false;
            _requests.Remove(id);
            if (id == _latestId)
            {
                _pending = false;
                _pendingDeploy = false;
                _late = false;
            }
            else
            {
                purchase.Deploy = false;
            }
            return true;
        }

        public static void Tick()
        {
            if (_pending)
            {
                float waited = Time.unscaledTime - _pendingSince;
                if (!_late && waited > ReplyTimeout)
                {
                    _late = true;
                    ModLog.Notify("Host is slow to confirm the purchase, waiting...");
                    if (_pendingDeploy) DeployFailed();
                }
                else if (waited > ReplyGiveUp)
                {
                    _pending = false;
                    _late = true;
                    ModLog.Notify("Host did not confirm the purchase");
                }
            }

            if (_possessId != 0) TryPossess();
        }

        public static void Reset()
        {
            SaleRoster.Reset();
            _saleId = null;
            _requests.Clear();
            _pending = false;
            _pendingDeploy = false;
            _late = false;
            _cooldownUntil.Clear();
            _shipCooldownUntil.Clear();
            _possessId = 0;
            _possessIsShip = false;
            _possessLate = false;
        }

        private static void OnShipResult(PurchasePoint.PointKind kind, uint pointId, VehicleShop.Result result,
            ShipDefinition definition, float wait, uint shipId, bool deploy, bool late)
        {
            if (result == VehicleShop.Result.Purchased || result == VehicleShop.Result.Cooldown)
            {
                _shipCooldownUntil[(kind, pointId)] = Time.unscaledTime + wait;
            }
            if (result != VehicleShop.Result.Purchased)
            {
                string message = ShipShop.Describe(result, definition);
                ModLog.Notify(message);
                VehicleSelectionMenu.ShowNotice(message);
            }

            if (!deploy) return;
            if (result == VehicleShop.Result.Purchased && shipId != 0)
            {
                _possessId = shipId;
                _possessIsShip = true;
                _possessUntil = Time.unscaledTime + PossessTimeout;
                _possessLate = late;
                TryPossess();
            }
            else if (!late && !VehicleSelectionMenu.IsOpen)
            {
                DeployFailed();
            }
        }

        private static void OnResult(PurchasePoint.PointKind kind, uint pointId, VehicleShop.Result result,
            VehicleDefinition definition, float wait, uint vehicleId, bool deploy, bool late)
        {
            if ((result == VehicleShop.Result.Purchased || result == VehicleShop.Result.Cooldown) && definition != null)
            {
                _cooldownUntil[(kind, pointId, VehicleShop.Group(definition))] = Time.unscaledTime + wait;
            }
            if (result != VehicleShop.Result.Purchased)
            {
                string message = VehicleShop.Describe(result, definition);
                ModLog.Notify(message);
                VehicleSelectionMenu.ShowNotice(message);
            }

            if (!deploy) return;
            if (result == VehicleShop.Result.Purchased && vehicleId != 0)
            {
                _possessId = vehicleId;
                _possessIsShip = false;
                _possessUntil = Time.unscaledTime + PossessTimeout;
                _possessLate = late;
                TryPossess();
            }
            else if (!late && !VehicleSelectionMenu.IsOpen)
            {
                DeployFailed();
            }
        }

        private static void TryPossess()
        {
            if (_possessLate && !StillWaitingForDeploy())
            {
                _possessId = 0;
                ModLog.Notify("Purchased vehicle is waiting at the depot");
                return;
            }
            if (UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = _possessId }), out Unit unit) && unit != null && !unit.disabled)
            {
                if (_possessIsShip && unit is Ship ship)
                {
                    _possessId = 0;
                    _possessIsShip = false;
                    if (VehicleSelectionMenu.IsOpen) VehicleSelectionMenu.CloseForDeploy();
                    if (NetBridge.IsClientOnly) ShipClientLink.RequestEnter(ship);
                    else ShipSession.Enter(ship);
                }
                else if (!_possessIsShip && unit is GroundVehicle vehicle)
                {
                    _possessId = 0;
                    if (VehicleSelectionMenu.IsOpen) VehicleSelectionMenu.CloseForDeploy();
                    VehicleSession.EnterDeployed(vehicle);
                }
            }
            else if (Time.unscaledTime > _possessUntil)
            {
                _possessId = 0;
                ModLog.Notify("Purchased vehicle did not arrive");
                if (!_possessLate) DeployFailed();
            }
        }

        private static bool StillWaitingForDeploy()
        {
            if (VehicleSession.IsActive || ShipSession.IsActive || BuildingSession.IsActive || VehicleSelectionMenu.IsOpen) return false;
            if (!GameManager.GetLocalPlayer(out Player player) || player == null || player.AircraftSpawnPending) return false;
            return player.Aircraft == null || player.Aircraft.disabled;
        }

        private static void DeployFailed()
        {
            VehicleSelectionMenu.ReturnToPreviousView();
        }
    }
}
