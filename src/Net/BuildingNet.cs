using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class BuildingClientLink
    {
        private const float InputInterval = 0.05f;
        private const float ReplyTimeout = 5f;

        private static uint? _pending;
        private static float _pendingSince;
        private static float _nextInputTime;
        private static ushort _inputSeq;

        public static void RequestEnter(Building building)
        {
            if (building == null || !ClientLink.CanSendRequests()) return;
            _pending = building.persistentID.Id;
            _pendingSince = Time.unscaledTime;
            NetBridge.SendToServer(new PvBuildingEnterRequest { BuildingId = _pending.Value }, Channel.Reliable);
        }

        public static void SendExit(uint buildingId)
        {
            if (_pending == buildingId) _pending = null;
            if (!NetBridge.IsClientOnly) return;
            NetBridge.SendToServer(new PvBuildingExitRequest { BuildingId = buildingId }, Channel.Reliable);
        }

        public static void OnReply(INetworkPlayer _, PvBuildingSessionReply message)
        {
            bool matchesPending = _pending.HasValue && _pending.Value == message.BuildingId;
            if (matchesPending) _pending = null;
            Building current = BuildingSession.Building;

            if (message.Reply == PvReply.Granted)
            {
                bool alreadyActive = BuildingSession.IsActive && (object)current != null && current.persistentID.Id == message.BuildingId;
                if (alreadyActive) return;
                if (!matchesPending)
                {
                    SendExit(message.BuildingId);
                    return;
                }
                if (UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = message.BuildingId }), out Unit unit)
                    && unit is Building b && BuildingSession.CanControl(b))
                {
                    if (!BuildingSession.Enter(b, BuildingDriver.DriveMode.ClientDriver)) SendExit(message.BuildingId);
                }
                else
                {
                    SendExit(message.BuildingId);
                    ModLog.Notify("Emplacement disappeared before entering");
                }
                return;
            }

            if (matchesPending)
            {
                ModLog.Notify(NetSerializers.Describe(message.Reply));
                return;
            }
            if (BuildingSession.IsActive && (object)current != null && current.persistentID.Id == message.BuildingId)
            {
                BuildingSession.EndFromHost(NetSerializers.Describe(message.Reply));
            }
        }

        public static void ResetMission()
        {
            _pending = null;
            _nextInputTime = 0f;
        }

        public static void OnDisconnected()
        {
            ResetMission();
            if (BuildingSession.IsActive && BuildingSession.IsClientDriver) BuildingSession.EndFromHost("Disconnected from host");
        }

        public static void Tick()
        {
            if (_pending != null && Time.unscaledTime - _pendingSince > ReplyTimeout)
            {
                _pending = null;
                ModLog.Notify("Host did not answer in time, try again");
            }
        }

        public static void SendInput(Building building, BuildingDriver driver)
        {
            float now = Time.unscaledTime;
            NetworkFireInput input = driver.Weapons.NetworkInput;
            if (InputGate.GameplayInputAllowed && InputGate.ActionDown(GameActions.Fire))
                input.RecordPress(driver.Weapons.Selected, now);
            if (now < _nextInputTime) return;
            _nextInputTime = Time.unscaledTime + InputInterval;

            BuildingWeapons w = driver.Weapons;
            GlobalPosition aim = w.AimPoint.ToGlobalPosition();
            Unit locked = w.Target;
            NetBridge.SendToServer(new PvBuildingInput
            {
                BuildingId = building.persistentID.Id,
                AimX = aim.x,
                AimY = aim.y,
                AimZ = aim.z,
                AimDirX = w.AimRayDir.x,
                AimDirY = w.AimRayDir.y,
                AimDirZ = w.AimRayDir.z,
                Fire = InputGate.GameplayInputAllowed && InputGate.ActionHeld(GameActions.Fire),
                FirePresses = input.Presses,
                RecentPresses = input.RecentPresses(driver.Weapons.Selected, now),
                Station = w.Selected >= 0 ? (byte)Mathf.Clamp(w.Selected, 0, 255) : (byte)255,
                TurretMode = (byte)w.TurretMode,
                LockId = locked != null ? locked.persistentID.Id : 0u,
                Seq = _inputSeq++,
                ClientTime = Time.realtimeSinceStartup,
            }, Channel.Unreliable);
        }
    }

    internal static class BuildingRemoteDriver
    {
        public sealed class Session
        {
            public INetworkPlayer Connection;
            public Player Player;
            public Building Building;
            public BuildingDriver Driver;
            public float LastInputTime;
            public float NextEchoTime;
            public RemoteInput Input;
            public PvStationAmmo[] AmmoSent;
            public PvStationAmmo[] AmmoBuild;
            public int AmmoSentCount;
            public bool AmmoSentRearm;
            public float NextAmmoTime;
            public float AmmoKeepAliveTime;
        }

        private const float InputTimeout = 5f;
        private const float MinEnterInterval = 0.4f;
        private const float EchoInterval = 0.2f;

        private static readonly List<Session> _sessions = new List<Session>();
        private static readonly Dictionary<INetworkPlayer, float> _nextEnterAt = new Dictionary<INetworkPlayer, float>();

        public static IReadOnlyList<Session> Sessions => _sessions;

        public static Session Find(INetworkPlayer connection)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (_sessions[i].Connection == connection) return _sessions[i];
            }
            return null;
        }

        public static void OnEnter(INetworkPlayer connection, PvBuildingEnterRequest message)
        {
            if (connection == null || connection.IsHost) return;
            Session existing = Find(connection);
            if (existing != null && existing.Building != null && !existing.Building.disabled
                && existing.Driver != null && existing.Building.persistentID.Id == message.BuildingId)
            {
                Reply(connection, message.BuildingId, PvReply.Granted);
                return;
            }
            float now = Time.unscaledTime;
            if (_nextEnterAt.TryGetValue(connection, out float readyAt) && now < readyAt)
            {
                Reply(connection, message.BuildingId, PvReply.Busy);
                return;
            }
            _nextEnterAt[connection] = now + MinEnterInterval;

            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            PvReply reply = Validate(message.BuildingId, player, out Building building);
            if (reply != PvReply.Granted)
            {
                Reply(connection, message.BuildingId, reply);
                return;
            }

            if (existing != null) End(existing, false);

            var session = new Session
            {
                Connection = connection,
                Player = player,
                Building = building,
                LastInputTime = now,
            };
            try
            {
                session.Driver = building.gameObject.AddComponent<BuildingDriver>();
                session.Driver.Init(building, BuildingDriver.DriveMode.ServerForClient);
                BuildingSession.ActiveDrivers.Add(session.Driver);
                ControlRegistry.Add(building);
                KillCredit.Begin(building, player);
                _sessions.Add(session);
            }
            catch (Exception e)
            {
                ModLog.Error("Remote emplacement init failed: " + e);
                End(session, false);
                Reply(connection, message.BuildingId, PvReply.Destroyed);
                return;
            }
            Reply(connection, message.BuildingId, PvReply.Granted);
        }

        public static void OnExit(INetworkPlayer connection, PvBuildingExitRequest message)
        {
            Session s = Find(connection);
            if (s != null && s.Building != null && s.Building.persistentID.Id == message.BuildingId) End(s, false);
        }

        public static void OnInput(INetworkPlayer connection, PvBuildingInput message)
        {
            Session s = Find(connection);
            if (s == null || s.Building == null || s.Building.persistentID.Id != message.BuildingId) return;
            if (!RemoteInput.Valid(message) || !s.Input.Accept(message.Seq, Time.unscaledTime, out _)) return;
            s.LastInputTime = Time.unscaledTime;
            s.Driver.ApplyRemoteInput(message);

            if (Time.unscaledTime >= s.NextEchoTime)
            {
                s.NextEchoTime = Time.unscaledTime + EchoInterval;
                connection.Send(new PvInputEcho { ClientTime = message.ClientTime }, Channel.Unreliable);
            }
        }

        public static void OnDisconnected(INetworkPlayer connection)
        {
            Session s = Find(connection);
            if (s != null) End(s, false);
            _nextEnterAt.Remove(connection);
        }

        public static void Tick()
        {
            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                Session s = _sessions[i];
                if (s.Building == null || s.Building.disabled || s.Driver == null) End(s, true);
                else if (Time.unscaledTime - s.LastInputTime > InputTimeout) End(s, true);
                else AmmoSync.ServerTickBuilding(s);
            }
        }

        public static void EndAll()
        {
            for (int i = _sessions.Count - 1; i >= 0; i--) End(_sessions[i], false);
            _nextEnterAt.Clear();
        }

        private static PvReply Validate(uint buildingId, Player player, out Building building)
        {
            building = null;
            if (!ModConfig.Enabled.Value) return PvReply.Disabled;
            if (!UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = buildingId }), out Unit unit)) return PvReply.NotFound;
            building = unit as Building;
            if (building == null || !BuildingSession.CanControl(building)) return PvReply.NotFound;
            if (building.disabled) return PvReply.Destroyed;
            if (player == null || building.NetworkHQ == null || building.NetworkHQ != player.HQ) return PvReply.WrongFaction;
            if (ControlRegistry.IsControlled(building) || KillCredit.TryGetActiveDriver(building, out _)) return PvReply.Busy;
            return PvReply.Granted;
        }

        private static void End(Session s, bool notifyClient)
        {
            _sessions.Remove(s);
            Building b = s.Building;
            if (s.Driver != null)
            {
                BuildingSession.ActiveDrivers.Remove(s.Driver);
                s.Driver.enabled = false;
                Plugin.Cleanup("Remote emplacement weapons", s.Driver.Weapons.Release);
                UnityEngine.Object.Destroy(s.Driver);
            }
            ControlRegistry.Remove(b);
            Plugin.Cleanup("Remote emplacement credit", () => KillCredit.End(b));
            if (notifyClient && s.Connection != null && (object)b != null) Reply(s.Connection, b.persistentID.Id, PvReply.Ended);
        }

        private static void Reply(INetworkPlayer connection, uint buildingId, PvReply reply)
        {
            connection.Send(new PvBuildingSessionReply { BuildingId = buildingId, Reply = reply }, Channel.Reliable);
        }
    }

    internal static class BuildingTurretSync
    {
        private const float SendInterval = 1f / 15f;
        private const float KeepAliveInterval = 0.4f;
        private const float StaleTimeout = 1f;

        private sealed class SentAim
        {
            public byte Station;
            public GlobalPosition Aim;
            public float KeepAliveAt;
        }

        private sealed class RemoteAim
        {
            public Building Building;
            public Turret[] Turrets;
            public int Station;
            public GlobalPosition Aim;
            public float LastTime;
        }

        private static float _nextSendTime;
        private static readonly Dictionary<uint, SentAim> _sent = new Dictionary<uint, SentAim>();
        private static readonly Dictionary<uint, RemoteAim> _remote = new Dictionary<uint, RemoteAim>();
        private static readonly HashSet<Turret> _manualTurrets = new HashSet<Turret>();
        private static readonly List<uint> _toRemove = new List<uint>();

        public static void ServerTick()
        {
            if (!NetBridge.HasModClients || !NetBridge.IsServer) return;
            if (Time.unscaledTime < _nextSendTime) return;
            _nextSendTime = Time.unscaledTime + SendInterval;

            if (BuildingSession.IsActive && BuildingSession.Building != null && BuildingSession.Weapons != null)
            {
                Broadcast(BuildingSession.Building, BuildingSession.Weapons, null);
            }
            foreach (BuildingRemoteDriver.Session s in BuildingRemoteDriver.Sessions)
            {
                Broadcast(s.Building, s.Driver != null ? s.Driver.Weapons : null, s.Connection);
            }
        }

        private static void Broadcast(Building b, BuildingWeapons w, INetworkPlayer exclude)
        {
            if (!NetBridge.HasObserver(exclude) || b == null || b.disabled || w == null || w.Selected < 0) return;
            uint id = b.persistentID.Id;
            byte station = (byte)Mathf.Clamp(w.Selected, 0, 255);
            GlobalPosition aim = w.AimPoint.ToGlobalPosition();
            float now = Time.unscaledTime;
            if (_sent.TryGetValue(id, out SentAim prev)
                && prev.Station == station
                && now < prev.KeepAliveAt
                && AimReplication.Unchanged((aim - prev.Aim).sqrMagnitude, (w.AimPoint - b.transform.position).sqrMagnitude))
            {
                return;
            }
            if (prev == null)
            {
                prev = new SentAim();
                _sent[id] = prev;
            }
            prev.Station = station;
            prev.Aim = aim;
            prev.KeepAliveAt = now + KeepAliveInterval;

            NetBridge.SendToModClients(new PvBuildingTurretAim
            {
                BuildingId = id,
                Station = station,
                AimX = aim.x,
                AimY = aim.y,
                AimZ = aim.z,
            }, Channel.Unreliable, exclude);
        }

        public static void ServerReset()
        {
            _sent.Clear();
            _nextSendTime = 0f;
        }

        public static void OnTurretAim(INetworkPlayer _, PvBuildingTurretAim message)
        {
            if (!_remote.TryGetValue(message.BuildingId, out RemoteAim aim))
            {
                if (!UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = message.BuildingId }), out Unit unit)) return;
                if (!(unit is Building b) || b.disabled || (BuildingSession.IsActive && BuildingSession.Building == b)) return;
                aim = new RemoteAim { Building = b };
                _remote.Add(message.BuildingId, aim);
                ControlRegistry.AddRemoteAimed(b);
            }
            if (aim.Turrets == null || aim.Station != message.Station)
            {
                RemoveManualTurrets(aim.Turrets);
                aim.Station = message.Station;
                aim.Turrets = TurretsOf(aim.Building, message.Station);
                AddManualTurrets(aim.Turrets);
            }
            aim.Aim = new GlobalPosition(message.AimX, message.AimY, message.AimZ);
            aim.LastTime = Time.time;
        }

        public static bool IsRemoteManual(Turret turret)
        {
            return turret != null && _manualTurrets.Count > 0 && _manualTurrets.Contains(turret);
        }

        public static void ClientFixedTick()
        {
            if (_remote.Count == 0) return;
            _toRemove.Clear();
            foreach (KeyValuePair<uint, RemoteAim> pair in _remote)
            {
                RemoteAim aim = pair.Value;
                if (aim.Building == null || aim.Building.disabled
                    || (BuildingSession.IsActive && BuildingSession.Building == aim.Building)
                    || Time.time - aim.LastTime > StaleTimeout)
                {
                    _toRemove.Add(pair.Key);
                }
                else if (aim.Turrets != null)
                {
                    Vector3 pos = aim.Aim.ToLocalPosition();
                    for (int i = 0; i < aim.Turrets.Length; i++)
                    {
                        Turret t = aim.Turrets[i];
                        if (t == null || !t.gameObject.activeInHierarchy) continue;
                        Vector3 dir = pos - t.transform.position;
                        if (dir.sqrMagnitude > 0.01f) GameAccess.TurretAimTurret?.Invoke(t, dir);
                    }
                }
            }
            for (int i = 0; i < _toRemove.Count; i++)
            {
                uint id = _toRemove[i];
                if (_remote.TryGetValue(id, out RemoteAim aim))
                {
                    RemoveManualTurrets(aim.Turrets);
                    if ((object)aim.Building != null) ControlRegistry.RemoveRemoteAimed(aim.Building);
                }
                _remote.Remove(id);
            }
        }

        public static void ClientReset()
        {
            foreach (RemoteAim aim in _remote.Values)
            {
                if ((object)aim.Building != null) ControlRegistry.RemoveRemoteAimed(aim.Building);
            }
            _remote.Clear();
            _manualTurrets.Clear();
            _toRemove.Clear();
        }

        private static Turret[] TurretsOf(Building b, int station)
        {
            if (b == null || b.weaponStations == null || station < 0 || station >= b.weaponStations.Count) return Array.Empty<Turret>();
            WeaponStation st = b.weaponStations[station];
            return st != null && st.Turrets != null ? st.Turrets.ToArray() : Array.Empty<Turret>();
        }

        private static void AddManualTurrets(Turret[] turrets)
        {
            if (turrets == null) return;
            for (int i = 0; i < turrets.Length; i++)
            {
                if (turrets[i] != null) _manualTurrets.Add(turrets[i]);
            }
        }

        private static void RemoveManualTurrets(Turret[] turrets)
        {
            if (turrets == null) return;
            for (int i = 0; i < turrets.Length; i++)
            {
                if (turrets[i] != null) _manualTurrets.Remove(turrets[i]);
            }
        }
    }
}
