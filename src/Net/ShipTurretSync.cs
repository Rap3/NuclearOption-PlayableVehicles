using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipTurretSync
    {
        private const float SendInterval = 1f / 15f;
        private const float KeepAliveInterval = 0.4f;
        private const float StaleTimeout = 1f;

        private sealed class SentAim
        {
            public int Station;
            public GlobalPosition Aim;
            public float KeepAliveAt;
        }

        private sealed class RemoteAim
        {
            public Ship Ship;
            public Turret[] Turrets;
            public int Station;
            public GlobalPosition StationAim;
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

            if (ShipSession.IsActive && ShipSession.Ship != null && ShipSession.Weapons != null)
            {
                Broadcast(ShipSession.Ship, ShipSession.Weapons, null);
            }
            foreach (ShipRemoteDriver.Session session in ShipRemoteDriver.Sessions)
            {
                Broadcast(session.Ship, session.Driver != null ? session.Driver.Weapons : null, session.Connection);
            }
        }

        private static void Broadcast(Ship ship, ShipWeapons weapons, INetworkPlayer exclude)
        {
            if (!NetBridge.HasObserver(exclude) || ship == null || ship.disabled || weapons == null || weapons.Selected < 0) return;
            uint id = ship.persistentID.Id;
            int station = Mathf.Clamp(weapons.Selected, 0, 255);
            GlobalPosition aim = weapons.AimPoint.ToGlobalPosition();
            float now = Time.unscaledTime;
            if (_sent.TryGetValue(id, out SentAim prev)
                && prev.Station == station
                && now < prev.KeepAliveAt
                && AimReplication.Unchanged((aim - prev.Aim).sqrMagnitude, (weapons.AimPoint - ship.transform.position).sqrMagnitude))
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

            NetBridge.SendToModClients(new PvShipTurretAim
            {
                ShipId = id,
                Station = (byte)station,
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

        public static void OnTurretAim(INetworkPlayer _, PvShipTurretAim message)
        {
            if (!_remote.TryGetValue(message.ShipId, out RemoteAim aim))
            {
                if (!UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = message.ShipId }), out Unit unit)) return;
                Ship ship = unit as Ship;
                if (ship == null || ship.disabled || IsOwnShip(ship)) return;
                aim = new RemoteAim { Ship = ship };
                _remote.Add(message.ShipId, aim);
                ControlRegistry.AddRemoteAimed(ship);
            }
            if (aim.Turrets == null || aim.Station != message.Station)
            {
                RemoveManualTurrets(aim.Turrets);
                aim.Station = message.Station;
                aim.Turrets = TurretsOf(aim.Ship, message.Station);
                AddManualTurrets(aim.Turrets);
            }
            aim.StationAim = new GlobalPosition(message.AimX, message.AimY, message.AimZ);
            aim.LastTime = Time.time;
        }

        private static Turret[] TurretsOf(Ship ship, int station)
        {
            return ShipWeapons.CollectGroupTurrets(ship, station);
        }

        private static bool IsOwnShip(Ship ship)
        {
            return ShipSession.IsActive && ShipSession.Ship == ship;
        }

        public static bool IsRemoteManual(Turret turret)
        {
            return turret != null && _manualTurrets.Count > 0 && _manualTurrets.Contains(turret);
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

        public static void ClientFixedTick()
        {
            if (_remote.Count == 0) return;
            _toRemove.Clear();
            foreach (KeyValuePair<uint, RemoteAim> pair in _remote)
            {
                RemoteAim aim = pair.Value;
                if (aim.Ship == null || aim.Ship.disabled || IsOwnShip(aim.Ship) || Time.time - aim.LastTime > StaleTimeout)
                {
                    _toRemove.Add(pair.Key);
                }
                else
                {
                    Aim(aim);
                }
            }
            for (int i = 0; i < _toRemove.Count; i++)
            {
                uint id = _toRemove[i];
                if (_remote.TryGetValue(id, out RemoteAim aim))
                {
                    RemoveManualTurrets(aim.Turrets);
                    if ((object)aim.Ship != null) ControlRegistry.RemoveRemoteAimed(aim.Ship);
                }
                _remote.Remove(id);
            }
        }

        private static void Aim(RemoteAim aim)
        {
            if (aim.Turrets == null) return;
            Vector3 stationAim = aim.StationAim.ToLocalPosition();
            for (int i = 0; i < aim.Turrets.Length; i++)
            {
                Turret turret = aim.Turrets[i];
                if (turret == null || !turret.gameObject.activeInHierarchy) continue;
                Vector3 aimVector = stationAim - turret.transform.position;
                if (aimVector.sqrMagnitude <= 0.01f) continue;
                GameAccess.TurretAimTurret?.Invoke(turret, aimVector);
            }
        }

        public static void ClientReset()
        {
            foreach (RemoteAim aim in _remote.Values)
            {
                if ((object)aim.Ship != null) ControlRegistry.RemoveRemoteAimed(aim.Ship);
            }
            _remote.Clear();
            _manualTurrets.Clear();
            _toRemove.Clear();
        }
    }
}
