using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipClientLink
    {
        private const float ReplyTimeout = 3f;
        private const float InputInterval = 0.05f;

        private static Ship _pending;
        private static float _pendingSince;
        private static float _nextInputTime;
        private static ushort _inputSeq;

        public static void RequestEnter(Ship ship)
        {
            if (_pending != null || !ClientLink.CanSendRequests()) return;
            _pending = ship;
            _pendingSince = Time.unscaledTime;
            NetBridge.SendToServer(new PvShipEnterRequest { ShipId = ship.persistentID.Id }, Channel.Reliable);
            ModLog.Info("Requesting ship " + ship.unitName + " from host...");
        }

        public static void SendExit(Ship ship)
        {
            if ((object)ship == null) return;
            SendExit(ship.persistentID.Id);
        }

        private static void SendExit(uint shipId)
        {
            NetBridge.SendToServer(new PvShipExitRequest { ShipId = shipId }, Channel.Reliable);
        }

        public static void OnReply(INetworkPlayer _, PvShipSessionReply message)
        {
            if (_pending != null && _pending.persistentID.Id == message.ShipId)
            {
                Ship ship = _pending;
                _pending = null;
                if (message.Reply == PvReply.Granted)
                {
                    ShipSession.EnterAsClient(ship);
                    if (!(ShipSession.IsActive && ReferenceEquals(ShipSession.Ship, ship))) SendExit(message.ShipId);
                }
                else ModLog.Notify(NetSerializers.Describe(message.Reply));
                return;
            }

            Ship current = ShipSession.Ship;

            if (message.Reply == PvReply.Granted)
            {
                bool alreadyDriving = ShipSession.IsActive && (object)current != null && current.persistentID.Id == message.ShipId;
                if (!alreadyDriving)
                {
                    ModLog.Info("Late host reply for ship " + message.ShipId + ", releasing it");
                    SendExit(message.ShipId);
                }
                return;
            }

            if (ShipSession.IsActive && (object)current != null
                && current.persistentID.Id == message.ShipId)
            {
                ShipSession.EndFromHost(NetSerializers.Describe(message.Reply));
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
            if (ShipSession.IsActive && ShipSession.IsClientDriver) ShipSession.EndFromHost("Disconnected from host");
        }

        public static void Tick()
        {
            if (_pending != null && Time.unscaledTime - _pendingSince > ReplyTimeout)
            {
                _pending = null;
                ModLog.Notify("Host did not answer in time, try again");
            }
        }

        public static void SendInput(Ship ship, ShipDriver driver)
        {
            float now = Time.unscaledTime;
            NetworkFireInput input = driver.Weapons.NetworkInput;
            if (InputGate.GameplayInputAllowed && InputGate.ActionDown(GameActions.Fire))
                input.RecordPress(driver.Weapons.Selected, now);
            if (now < _nextInputTime) return;
            _nextInputTime = Time.unscaledTime + InputInterval;

            ShipWeapons weapons = driver.Weapons;
            GlobalPosition aim = weapons.AimPoint.ToGlobalPosition();
            Unit locked = weapons.Target;
            NetBridge.SendToServer(new PvShipInput
            {
                ShipId = ship.persistentID.Id,
                Throttle = driver.Throttle.Value,
                Steer = driver.Steering,
                AimX = aim.x,
                AimY = aim.y,
                AimZ = aim.z,
                AimDirX = weapons.AimRayDir.x,
                AimDirY = weapons.AimRayDir.y,
                AimDirZ = weapons.AimRayDir.z,
                HasAimHit = false,
                Fire = InputGate.GameplayInputAllowed && InputGate.ActionHeld(GameActions.Fire),
                FirePresses = input.Presses,
                RecentPresses = input.RecentPresses(driver.Weapons.Selected, now),
                Station = weapons.Selected >= 0 ? (byte)Mathf.Clamp(weapons.Selected, 0, 255) : ShipRemoteDriver.NoStation,
                TurretMode = (byte)weapons.TurretMode,
                LockId = locked != null ? locked.persistentID.Id : 0u,
                Seq = _inputSeq++,
                ClientTime = Time.realtimeSinceStartup,
                RttMs = (ushort)Mathf.Clamp(Mathf.RoundToInt(ClientLink.Rtt * 1000f), 0, ushort.MaxValue),
            }, Channel.Unreliable);
        }
    }
}
