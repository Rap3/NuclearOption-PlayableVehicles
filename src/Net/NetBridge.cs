using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class NetBridge
    {
        private static NetworkManagerNuclearOption _hooked;

        private static readonly HashSet<INetworkPlayer> _modClients = new HashSet<INetworkPlayer>();

        private const float HelloTimeout = 20f;
        private const float KickReasonWait = 60f;
        private const float KickDisconnectDelay = 0.3f;
        private static readonly Dictionary<INetworkPlayer, float> _helloDeadline = new Dictionary<INetworkPlayer, float>();
        private static readonly Dictionary<INetworkPlayer, string> _kickReason = new Dictionary<INetworkPlayer, string>();
        private static readonly Dictionary<INetworkPlayer, float> _disconnectAt = new Dictionary<INetworkPlayer, float>();
        private static readonly Dictionary<INetworkPlayer, float> _waitingSince = new Dictionary<INetworkPlayer, float>();
        private static readonly List<INetworkPlayer> _due = new List<INetworkPlayer>();
        private static readonly HandlerSet ServerHandlers = new HandlerSet();
        private static readonly HandlerSet ClientHandlers = new HandlerSet();

        private sealed class HandlerSet
        {
            private MessageHandler _target;
            private readonly List<System.Action> _remove = new List<System.Action>();

            public bool Installed => _target != null;

            public void Install(MessageHandler target, System.Action<HandlerSet> register)
            {
                if (target == null || _target == target) return;
                Clear();
                _target = target;
                try { register(this); }
                catch
                {
                    Clear();
                    throw;
                }
            }

            public void RegisterHandler<T>(MessageDelegateWithPlayer<T> callback, bool allowUnauthenticated)
            {
                _target.RegisterHandler<T>(callback, allowUnauthenticated);
                _remove.Add(_target.UnregisterHandler<T>);
            }

            public void Clear()
            {
                foreach (var remove in _remove)
                {
                    try { remove(); }
                    catch (System.Exception e) { ModLog.Error("Mirage handler cleanup failed: " + e); }
                }
                _remove.Clear();
                _target = null;
            }
        }

        private static NetworkManagerNuclearOption Manager => NetworkManagerNuclearOption.i;

        public static bool IsServer
        {
            get
            {
                NetworkManagerNuclearOption manager = Manager;
                return manager != null && manager.Server != null && manager.Server.Active;
            }
        }

        public static bool IsClientOnly
        {
            get
            {
                NetworkManagerNuclearOption manager = Manager;
                return manager != null && manager.Client != null && manager.Client.Active && !IsServer;
            }
        }

        public static bool HasModClients => _modClients.Count > 0;
        public static bool HasObserver(INetworkPlayer driver)
            => _modClients.Count > 1 || (_modClients.Count == 1 && (driver == null || !_modClients.Contains(driver)));
        private static bool _serverRulesChanged;

        public static void MarkServerRulesChanged(System.Object sender, System.EventArgs args)
        {
            _serverRulesChanged = true;
        }

        public static void Tick()
        {
            NetworkManagerNuclearOption manager = Manager;
            if (manager != null && manager == _hooked)
            {
                if (manager.Server.Active && !ServerHandlers.Installed) RegisterServerHandlers();
                if (manager.Client.Active && !ClientHandlers.Installed) RegisterClientHandlers();
                TickRequireMod();
                if (_serverRulesChanged)
                {
                    _serverRulesChanged = false;
                    if (IsServer && HasModClients) SendToModClients(CurrentServerRules(), Channel.Reliable);
                }
                return;
            }
            if (!ReferenceEquals(_hooked, null)) Shutdown();
            if (manager == null || manager.Server == null || manager.Client == null) return;
            NetSerializers.Register();
            _hooked = manager;
            try { Subscribe(manager); }
            catch
            {
                Shutdown();
                throw;
            }
        }

        private static void Subscribe(NetworkManagerNuclearOption manager)
        {
            manager.Server.Started.AddListener(RegisterServerHandlers);
            manager.Server.Stopped.AddListener(OnServerStopped);
            manager.Server.Disconnected.AddListener(OnServerDisconnected);
            manager.Server.Authenticated.AddListener(OnServerAuthenticated);
            manager.Client.Started.AddListener(RegisterClientHandlers);
            manager.Client.Authenticated.AddListener(OnAuthenticated);
            manager.Client.Disconnected.AddListener(OnClientStopped);

            if (manager.Server.Active) RegisterServerHandlers();
            if (manager.Client.Active) RegisterClientHandlers();
        }

        private static void OnAuthenticated(INetworkPlayer _) => ClientLink.SendHello();
        private static void OnClientStopped(ClientStoppedReason _) => OnClientDisconnected();

        public static void Shutdown()
        {
            var manager = _hooked;
            _hooked = null;
            if (ReferenceEquals(manager, null)) return;
            ServerHandlers.Clear();
            ClientHandlers.Clear();
            if (manager != null && manager.Server != null)
            {
                manager.Server.Started.RemoveListener(RegisterServerHandlers);
                manager.Server.Stopped.RemoveListener(OnServerStopped);
                manager.Server.Disconnected.RemoveListener(OnServerDisconnected);
                manager.Server.Authenticated.RemoveListener(OnServerAuthenticated);
            }
            if (manager != null && manager.Client != null)
            {
                manager.Client.Started.RemoveListener(RegisterClientHandlers);
                manager.Client.Authenticated.RemoveListener(OnAuthenticated);
                manager.Client.Disconnected.RemoveListener(OnClientStopped);
            }
            try { OnServerStopped(); }
            finally { OnClientDisconnected(); }
        }

        public static void SendToServer<T>(T message, Channel channel)
        {
            INetworkPlayer server = Manager != null && Manager.Client != null ? Manager.Client.Player : null;
            server?.Send(message, channel);
        }

        public static int SendToModClients<T>(T message, Channel channel, INetworkPlayer exclude = null)
        {
            int sent = 0;
            foreach (INetworkPlayer connection in _modClients)
            {
                if (connection == exclude) continue;
                connection.Send(message, channel);
                sent++;
            }
            return sent;
        }

        public static T FindClientObject<T>(uint netId) where T : NetworkBehaviour
        {
            NetworkManagerNuclearOption manager = Manager;
            if (netId == 0 || manager == null || manager.Client == null || manager.Client.World == null) return null;
            return manager.Client.World.TryGetIdentity(netId, out NetworkIdentity identity) && identity != null
                ? identity.GetComponent<T>()
                : null;
        }

        private static void OnHello(INetworkPlayer connection, PvHello message)
        {
            if (_modClients.Contains(connection)) return;
            if (message.Version >= PvProtocol.FirstVersioned)
            {
                connection.Send(new PvVersion { Version = PvProtocol.Version }, Channel.Reliable);
            }
            _helloDeadline.Remove(connection);
            if (message.Version != PvProtocol.Version)
            {
                if (ModConfig.RequireMod.Value)
                {
                    ModLog.Warning("Multiplayer: " + connection + " has PlayableVehicles protocol " + message.Version + ", host has "
                        + PvProtocol.Version + " - disconnecting");
                    Kick(connection, "this server runs PlayableVehicles " + Plugin.Version + " (network version " + PvProtocol.Version
                        + "), you have network version " + message.Version + ". Install the same version of the mod");
                    return;
                }
                string text = "Multiplayer: " + connection + " has PlayableVehicles protocol " + message.Version + ", host has "
                    + PvProtocol.Version + " - vehicle control disabled for this player";
                ModLog.Warning(text);
                ModLog.Notify("A player has another PlayableVehicles version (protocol " + message.Version + ", host "
                    + PvProtocol.Version + "): vehicle control disabled for them");
                return;
            }

            _modClients.Add(connection);
            ModLog.Info("Multiplayer: " + connection + " has PlayableVehicles protocol " + message.Version);
            connection.Send(CurrentServerRules(), Channel.Reliable);
        }

        private static PvServerRules CurrentServerRules()
        {
            return new PvServerRules
            {
                Access = VehicleAccess.Mode,
                AllowSpectatorNeutral = ModConfig.AllowSpectatorNeutralVehicles.Value,
                AllowStaticEmplacements = ModConfig.AllowStaticEmplacements.Value,
                MaxVehiclesPerPlayer = ModConfig.MaxVehiclesPerPlayer.Value,
                UnitBlacklist = ModConfig.UnitBlacklist.Value ?? "",
                VehiclePriceOverrides = ModConfig.VehiclePriceOverrides.Value ?? "",
                VehiclePriceMultiplier = ModConfig.VehiclePriceMultiplier.Value,
                ApplyMultiplierToCustomPrices = ModConfig.ApplyMultiplierToCustomPrices.Value,
            };
        }

        private static void OnServerAuthenticated(INetworkPlayer connection)
        {
            if (connection == null || connection.IsHost || !ModConfig.RequireMod.Value) return;
            _helloDeadline[connection] = Time.realtimeSinceStartup + HelloTimeout;
        }

        private static void Kick(INetworkPlayer connection, string reason)
        {
            if (connection == null || _disconnectAt.ContainsKey(connection)) return;
            _kickReason[connection] = reason;
            _helloDeadline[connection] = Time.realtimeSinceStartup;
        }

        private static void TickRequireMod()
        {
            if ((_helloDeadline.Count == 0 && _disconnectAt.Count == 0) || !IsServer) return;
            float now = Time.realtimeSinceStartup;

            _due.Clear();
            foreach (KeyValuePair<INetworkPlayer, float> pair in _helloDeadline)
            {
                if (now >= pair.Value) _due.Add(pair.Key);
            }
            foreach (INetworkPlayer connection in _due)
            {
                if (!_kickReason.TryGetValue(connection, out string reason))
                {
                    reason = "this server runs the PlayableVehicles mod " + Plugin.Version + " (it replaces the game's vehicles). "
                        + "Install it to join";
                    _kickReason[connection] = reason;
                    ModLog.Warning("Multiplayer: " + connection + " has no PlayableVehicles - disconnecting");
                }
                if (connection.TryGetPlayer(out Player player) && player != null)
                {
                    player.KickReason(reason);
                    _helloDeadline.Remove(connection);
                    _disconnectAt[connection] = now + KickDisconnectDelay;
                    continue;
                }
                if (!_waitingSince.ContainsKey(connection)) _waitingSince[connection] = now;
                if (now - _waitingSince[connection] >= KickReasonWait)
                {
                    _helloDeadline.Remove(connection);
                    _disconnectAt[connection] = now;
                }
                else
                {
                    _helloDeadline[connection] = now + 1f;
                }
            }

            _due.Clear();
            foreach (KeyValuePair<INetworkPlayer, float> pair in _disconnectAt)
            {
                if (now >= pair.Value) _due.Add(pair.Key);
            }
            foreach (INetworkPlayer connection in _due)
            {
                _disconnectAt.Remove(connection);
                _kickReason.Remove(connection);
                _waitingSince.Remove(connection);
                connection.Disconnect();
            }
        }

        private static void ClearRequireMod(INetworkPlayer connection)
        {
            _helloDeadline.Remove(connection);
            _kickReason.Remove(connection);
            _disconnectAt.Remove(connection);
            _waitingSince.Remove(connection);
        }

        private static void OnStateRequest(INetworkPlayer connection, PvStateRequest _)
        {
            KillCredit.SendStateTo(connection);
            FobSystem.SendStateTo(connection);
            foreach (CargoMount mount in CargoMount.Active)
            {
                if (mount != null && mount.Container != null && !mount.Container.disabled)
                {
                    connection.Send(new PvCargoStow { VehicleId = mount.Container.persistentID.Id, Stow = true }, Channel.Reliable);
                }
            }
            foreach (TowHitch hitch in TowHitch.Active)
            {
                if (hitch != null && hitch.Trailer != null && !hitch.Trailer.disabled)
                {
                    connection.Send(new PvCargoStow { VehicleId = hitch.Trailer.persistentID.Id, Stow = true }, Channel.Reliable);
                }
            }
        }

        private static void RegisterServerHandlers()
        {
            ServerHandlers.Install(_hooked.Server.MessageHandler, BindServer);
        }

        private static void BindServer(HandlerSet handler)
        {
            handler.RegisterHandler<PvEnterRequest>(FromModClient<PvEnterRequest>(RemoteDrivers.OnEnter), false);
            handler.RegisterHandler<PvExitRequest>(FromModClient<PvExitRequest>(RemoteDrivers.OnExit), false);
            handler.RegisterHandler<PvInput>(FromModClient<PvInput>(RemoteDrivers.OnInput), false);
            handler.RegisterHandler<PvDeploy>(FromModClient<PvDeploy>(RemoteDrivers.OnDeploy), false);
            handler.RegisterHandler<PvLogisticsRequest>(FromModClient<PvLogisticsRequest>(LogisticsLink.OnRequest), false);
            handler.RegisterHandler<PvHello>(OnHello, false);
            handler.RegisterHandler<PvPurchaseRequest>(FromModClient<PvPurchaseRequest>(PurchaseServer.OnRequest), false);
            handler.RegisterHandler<PvShipPurchaseRequest>(FromModClient<PvShipPurchaseRequest>(PurchaseServer.OnShipRequest), false);
            handler.RegisterHandler<PvRosterRequest>(FromModClient<PvRosterRequest>(PurchaseServer.OnRosterRequest), false);
            handler.RegisterHandler<PvSellRequest>(FromModClient<PvSellRequest>(PurchaseServer.OnSellRequest), false);
            handler.RegisterHandler<PvStateRequest>(FromModClient<PvStateRequest>(OnStateRequest), false);
            handler.RegisterHandler<PvShipEnterRequest>(FromModClient<PvShipEnterRequest>(ShipRemoteDriver.OnEnter), false);
            handler.RegisterHandler<PvShipExitRequest>(FromModClient<PvShipExitRequest>(ShipRemoteDriver.OnExit), false);
            handler.RegisterHandler<PvShipInput>(FromModClient<PvShipInput>(ShipRemoteDriver.OnInput), false);
            handler.RegisterHandler<PvDeployFobRequest>(FromModClient<PvDeployFobRequest>(FobSystem.OnDeployRequest), false);
            handler.RegisterHandler<PvPackFobRequest>(FromModClient<PvPackFobRequest>(FobSystem.OnPackRequest), false);
            handler.RegisterHandler<PvBuildingEnterRequest>(FromModClient<PvBuildingEnterRequest>(BuildingRemoteDriver.OnEnter), false);
            handler.RegisterHandler<PvBuildingExitRequest>(FromModClient<PvBuildingExitRequest>(BuildingRemoteDriver.OnExit), false);
            handler.RegisterHandler<PvBuildingInput>(FromModClient<PvBuildingInput>(BuildingRemoteDriver.OnInput), false);
            handler.RegisterHandler<PvShipDamageControlCmd>(FromModClient<PvShipDamageControlCmd>(ShipDamageControl.OnClientCmd), false);
            ModLog.Info("Multiplayer: server handlers registered (protocol " + PvProtocol.Version + ")");
        }

        private static void RegisterClientHandlers()
        {
            ClientHandlers.Install(_hooked.Client.MessageHandler, BindClient);
        }

        private static void BindClient(HandlerSet handler)
        {
            handler.RegisterHandler<PvVersion>(ClientLink.OnVersion, false);
            handler.RegisterHandler<PvSessionReply>(FromCompatibleHost<PvSessionReply>(ClientLink.OnReply), false);
            handler.RegisterHandler<PvShipSessionReply>(FromCompatibleHost<PvShipSessionReply>(ShipClientLink.OnReply), false);
            handler.RegisterHandler<PvTurretAim>(FromCompatibleHost<PvTurretAim>(TurretSync.OnTurretAim), false);
            handler.RegisterHandler<PvShipTurretAim>(FromCompatibleHost<PvShipTurretAim>(ShipTurretSync.OnTurretAim), false);
            handler.RegisterHandler<PvHit>(FromCompatibleHost<PvHit>(HitFeedback.OnRemoteHit), false);
            handler.RegisterHandler<PvDriver>(FromCompatibleHost<PvDriver>(KillCredit.OnDriverMessage), false);
            handler.RegisterHandler<PvPurchaseReply>(FromCompatibleHost<PvPurchaseReply>(PurchaseClient.OnReply), false);
            handler.RegisterHandler<PvShipPurchaseReply>(FromCompatibleHost<PvShipPurchaseReply>(PurchaseClient.OnShipReply), false);
            handler.RegisterHandler<PvRoster>(FromCompatibleHost<PvRoster>(SaleRoster.OnReply), false);
            handler.RegisterHandler<PvSellReply>(FromCompatibleHost<PvSellReply>(PurchaseClient.OnSellReply), false);
            handler.RegisterHandler<PvNotice>(FromCompatibleHost<PvNotice>(ClientLink.OnNotice), false);
            handler.RegisterHandler<PvDamageDirection>(FromCompatibleHost<PvDamageDirection>(HitFeedback.OnDamageDirection), false);
            handler.RegisterHandler<PvLogistics>(FromCompatibleHost<PvLogistics>(LogisticsLink.OnLogistics), false);
            handler.RegisterHandler<PvCargoStow>(FromCompatibleHost<PvCargoStow>(Cargo.OnStow), false);
            handler.RegisterHandler<PvInputEcho>(FromCompatibleHost<PvInputEcho>(ClientLink.OnInputEcho), false);
            handler.RegisterHandler<PvIncomingHit>(FromCompatibleHost<PvIncomingHit>(HitFeedback.OnIncomingHit), false);
            handler.RegisterHandler<PvAmmoState>(FromCompatibleHost<PvAmmoState>(AmmoSync.OnAmmoState), false);
            handler.RegisterHandler<PvFobState>(FromCompatibleHost<PvFobState>(FobSystem.OnFobState), false);
            handler.RegisterHandler<PvBuildingSessionReply>(FromCompatibleHost<PvBuildingSessionReply>(BuildingClientLink.OnReply), false);
            handler.RegisterHandler<PvBuildingTurretAim>(FromCompatibleHost<PvBuildingTurretAim>(BuildingTurretSync.OnTurretAim), false);
            handler.RegisterHandler<PvShipDamageControlState>(FromCompatibleHost<PvShipDamageControlState>(ShipDamageControl.OnServerState), false);
            handler.RegisterHandler<PvServerRules>(OnServerRules, false);
        }

        private static MessageDelegateWithPlayer<T> FromModClient<T>(MessageDelegateWithPlayer<T> handler)
        {
            return (connection, message) =>
            {
                if (_modClients.Contains(connection)) handler(connection, message);
            };
        }

        private static MessageDelegateWithPlayer<T> FromCompatibleHost<T>(MessageDelegateWithPlayer<T> handler)
        {
            return (connection, message) =>
            {
                if (ClientLink.HostCompatible) handler(connection, message);
            };
        }

        private static void OnServerRules(INetworkPlayer connection, PvServerRules message)
        {
            if (ClientLink.AcceptServerRules()) VehicleAccess.OnServerRules(connection, message);
        }

        private static void OnServerStopped()
        {
            ServerHandlers.Clear();
            RemoteDrivers.EndAll();
            ShipRemoteDriver.EndAll();
            BuildingRemoteDriver.EndAll();
            TurretSync.ServerReset();
            ShipTurretSync.ServerReset();
            BuildingTurretSync.ServerReset();
            PurchaseServer.Reset();
            FobSystem.Reset();
            _modClients.Clear();
            _helloDeadline.Clear();
            _kickReason.Clear();
            _disconnectAt.Clear();
            _waitingSince.Clear();
            _due.Clear();
        }

        private static void OnServerDisconnected(INetworkPlayer connection)
        {
            RemoteDrivers.OnDisconnected(connection);
            ShipRemoteDriver.OnDisconnected(connection);
            BuildingRemoteDriver.OnDisconnected(connection);
            _modClients.Remove(connection);
            ClearRequireMod(connection);
        }

        private static void OnClientDisconnected()
        {
            ClientHandlers.Clear();
            ClientLink.OnDisconnected();
            ShipClientLink.OnDisconnected();
            BuildingClientLink.OnDisconnected();
            TurretSync.ClientReset();
            ShipTurretSync.ClientReset();
            BuildingTurretSync.ClientReset();
            AmmoSync.ClientReset();
            PurchaseClient.Reset();
            LogisticsLink.ClientReset();
            VehicleAccess.ClientReset();
            FobSystem.Reset();
            KillCredit.RestoreAll();
        }
    }
}
