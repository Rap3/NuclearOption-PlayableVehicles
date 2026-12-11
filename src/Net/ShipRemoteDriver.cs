using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipRemoteDriver
    {
        internal sealed class Session
        {
            public INetworkPlayer Connection;
            public Ship Ship;
            public ShipDriver Driver;
            public ShipAI AI;
            public bool AiWasEnabled;
            public float LastInputTime;
            public bool HasInputSeq;
            public ushort LastInputSeq;
            public float NextInputAt;
            public float NextEchoTime;
            public PvStationAmmo[] AmmoSent;
            public PvStationAmmo[] AmmoBuild;
            public int AmmoSentCount;
            public bool AmmoSentRearm;
            public float NextAmmoTime;
            public float AmmoKeepAliveTime;
        }

        private const float MinInputInterval = 0.03f;
        private const float MinEnterInterval = 0.4f;
        private static readonly Dictionary<INetworkPlayer, float> _nextEnterAt = new Dictionary<INetworkPlayer, float>();
        private const float InputTimeout = 10f;
        private const float EchoInterval = 0.2f;
        internal const byte NoStation = 255;

        private static readonly List<Session> _sessions = new List<Session>();

        public static IReadOnlyList<Session> Sessions => _sessions;

        public static void OnEnter(INetworkPlayer connection, PvShipEnterRequest message)
        {
            Session existing = Find(connection);
            if (existing != null && existing.Ship != null && !existing.Ship.disabled && existing.Driver != null
                && existing.Ship.persistentID.Id == message.ShipId)
            {
                existing.LastInputTime = Time.unscaledTime;
                Reply(connection, message.ShipId, PvReply.Granted);
                return;
            }

            float now = Time.unscaledTime;
            if (_nextEnterAt.TryGetValue(connection, out float nextEnter) && now < nextEnter)
            {
                Reply(connection, message.ShipId, PvReply.Busy);
                return;
            }
            _nextEnterAt[connection] = now + MinEnterInterval;

            Player player = connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            PvReply reply = Validate(message.ShipId, player, out Ship ship);
            if (reply != PvReply.Granted)
            {
                Reply(connection, message.ShipId, reply);
                return;
            }

            Session previous = Find(connection);
            if (previous != null) End(previous, false);

            ShipDriver driver = ship.gameObject.GetComponent<ShipDriver>() ?? ship.gameObject.AddComponent<ShipDriver>();
            driver.enabled = true;
            ShipAI ai = ship.GetComponent<ShipAI>();
            bool aiWasEnabled = ai != null && ai.enabled;
            if (ai != null) ai.enabled = false;
            try
            {
                driver.Init(ship, ShipDriver.DriveMode.ServerForClient);
            }
            catch (Exception e)
            {
                ModLog.Warning("Multiplayer: ship driver init failed on " + ship.unitName + ": " + e);
                try { driver.Weapons.Release(); } catch { }
                driver.enabled = false;
                if (ai != null) ai.enabled = aiWasEnabled;
                Reply(connection, message.ShipId, PvReply.Destroyed);
                return;
            }
            driver.Weapons.SetRemote(true);
            KillCredit.Begin(ship, player);

            _sessions.Add(new Session { Connection = connection, Ship = ship, Driver = driver, AI = ai, AiWasEnabled = aiWasEnabled, LastInputTime = Time.unscaledTime });
            Reply(connection, message.ShipId, PvReply.Granted);
            ModLog.Info("Multiplayer: " + player + " drives ship " + ship.unitName);
        }

        public static void OnExit(INetworkPlayer connection, PvShipExitRequest message)
        {
            Session session = Find(connection);
            if (session != null && session.Ship != null && session.Ship.persistentID.Id == message.ShipId)
            {
                End(session, false);
            }
        }

        public static void OnInput(INetworkPlayer connection, PvShipInput message)
        {
            Session session = Find(connection);
            if (session == null || session.Ship == null || session.Ship.persistentID.Id != message.ShipId) return;
            session.LastInputTime = Time.unscaledTime;
            if (Time.unscaledTime < session.NextInputAt) return;
            session.NextInputAt = Time.unscaledTime + MinInputInterval;
            if (session.HasInputSeq)
            {
                int delta = unchecked((short)(message.Seq - session.LastInputSeq));
                if (delta <= 0) return;
            }
            session.HasInputSeq = true;
            session.LastInputSeq = message.Seq;
            session.Driver.ApplyRemoteInput(message);

            if (Time.unscaledTime >= session.NextEchoTime)
            {
                session.NextEchoTime = Time.unscaledTime + EchoInterval;
                connection.Send(new PvInputEcho { ClientTime = message.ClientTime }, Channel.Unreliable);
            }
        }

        public static void OnDisconnected(INetworkPlayer connection)
        {
            Session session = Find(connection);
            if (session != null) End(session, false);
            _nextEnterAt.Remove(connection);
        }

        public static void Tick()
        {
            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                Session session = _sessions[i];
                if (session.Ship == null || session.Ship.disabled || session.Driver == null) End(session, true);
                else if (Time.unscaledTime - session.LastInputTime > InputTimeout)
                {
                    ModLog.Warning("Multiplayer: no input from the driver of " + session.Ship.unitName + " for " + InputTimeout + " s, session ended");
                    End(session, true);
                }
                else
                {
                    AmmoSync.ServerTickShip(session);
                }
            }
        }

        public static void EndAll()
        {
            for (int i = _sessions.Count - 1; i >= 0; i--)
            {
                End(_sessions[i], false);
            }
            _nextEnterAt.Clear();
        }

        private static PvReply Validate(uint shipId, Player player, out Ship ship)
        {
            ship = null;
            if (!ModConfig.Enabled.Value) return PvReply.Disabled;
            if (!UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = shipId }), out Unit unit)) return PvReply.NotFound;
            ship = unit as Ship;
            if (ship == null) return PvReply.NotFound;
            if (ship.disabled) return PvReply.Destroyed;
            if (player == null) return PvReply.WrongFaction;
            if (player.HQ == null)
            {
                if (!ModConfig.AllowSpectatorNeutralVehicles.Value || ship.NetworkHQ != null) return PvReply.WrongFaction;
            }
            else if (ship.NetworkHQ == null || ship.NetworkHQ != player.HQ)
            {
                return PvReply.WrongFaction;
            }
            if (ControlRegistry.IsControlled(ship) || KillCredit.TryGetActiveDriver(ship, out _)) return PvReply.Busy;
            if (!VehicleAccess.CanDriveShip(player, ship, false)) return PvReply.NotOwned;
            return PvReply.Granted;
        }

        private static void End(Session session, bool notifyClient)
        {
            _sessions.Remove(session);
            Ship ship = session.Ship;
            try
            {
                if (session.Driver != null)
                {
                    session.Driver.Weapons.Release();
                    session.Driver.Throttle.Reset();
                    UnityEngine.Object.Destroy(session.Driver);
                }
            }
            catch (Exception e)
            {
                ModLog.Error("Multiplayer: ship driver release failed: " + e);
            }
            if ((object)ship != null)
            {
                ControlRegistry.Remove(ship);
                KillCredit.End(ship);
                ShipInputs inputs = ship.GetInputs();
                if (inputs != null)
                {
                    inputs.throttle = 0f;
                    inputs.steering = 0f;
                }
                if (session.AI != null && session.AiWasEnabled) session.AI.enabled = true;
            }

            if (notifyClient && session.Connection != null && (object)ship != null)
            {
                Reply(session.Connection, ship.persistentID.Id, PvReply.Ended);
            }
        }

        internal static Session Find(INetworkPlayer connection)
        {
            foreach (Session session in _sessions)
            {
                if (session.Connection == connection) return session;
            }
            return null;
        }

        private static void Reply(INetworkPlayer connection, uint shipId, PvReply reply)
        {
            connection.Send(new PvShipSessionReply { ShipId = shipId, Reply = reply }, Channel.Reliable);
        }
    }
}
