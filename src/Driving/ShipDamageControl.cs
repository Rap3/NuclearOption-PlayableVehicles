using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using Channel = Mirage.Channel;

namespace PlayableVehicles
{
    internal static class ShipDamageControl
    {
        public enum Mode : byte
        {
            Off = 0,
            Pump = 1,
            Repair = 2,
            Both = 3,
        }

        public struct View
        {
            public Mode ActiveMode;
            public byte PoolPercent;
            public ushort PumpSeconds;
            public ushort RepairSeconds;
            public bool HasFlood;
            public bool HasDamage;
            public byte HullPercent;
            public byte FloodPercent;
            public bool HasServerStats;
        }

        private sealed class State
        {
            public Ship Ship;
            public float MaxPool;
            public float Pool;
            public Mode ActiveMode;
            public ushort PumpSeconds;
            public ushort RepairSeconds;
            public bool HasFlood;
            public bool HasDamage;
            public byte HullPercent;
            public byte FloodPercent;
            public bool DepletedNotified;
            public float LastSyncTime;
            public Mode SyncedMode;
            public byte SyncedPoolPercent;
            public ushort SyncedPumpSeconds;
            public ushort SyncedRepairSeconds;
            public byte SyncedHullPercent;
            public byte SyncedFloodPercent;
        }

        private const float TickInterval = 0.25f;
        private const float SyncKeepAlive = 0.75f;
        private const float PoolFactor = 1.5f;
        private const float FallbackPool = 1000f;
        private const float BothSpeedMultiplier = 0.6f;
        private const float LeakSealFactor = 0.15f;
        private const float MinLeakSealRate = 8f;
        private const float PumpFractionPerSec = 0.14f;
        private const float RepairHpPerSec = 5.5f;
        private const float PumpPoolCost = 1.0f;
        private const float SealPoolCost = 0.2f;
        private const float RepairPoolCost = 0.8f;
        private const float SupplyRefillFractionPerSec = 0.15f;
        private const float ContainerRefillFraction = 0.10f;
        private const string NavalSupplyContainerKey = "NavalSupplyContainer1";

        private static readonly Dictionary<Ship, State> _states = new Dictionary<Ship, State>();
        private static readonly List<Ship> _prune = new List<Ship>();
        private static float _nextTick;

        private static uint _clientShipId;
        private static View _clientView;

        public static bool IsManaged(Ship ship)
        {
            return ship != null && (_states.ContainsKey(ship) || ControlRegistry.IsControlled(ship));
        }

        public static void Reset()
        {
            _states.Clear();
            _prune.Clear();
            _nextTick = 0f;
            _clientShipId = 0;
            _clientView = default;
        }

        public static View GetView(Ship ship)
        {
            if (ship == null) return default;
            if (!NetBridge.IsServer && ShipSession.IsClientDriver)
            {
                return _clientShipId == ship.persistentID.Id
                    ? _clientView
                    : new View { PoolPercent = 100 };
            }
            State state = EnsureState(ship);
            return new View
            {
                ActiveMode = state.ActiveMode,
                PoolPercent = PoolPercent(state),
                PumpSeconds = state.PumpSeconds,
                RepairSeconds = state.RepairSeconds,
                HasFlood = state.HasFlood,
                HasDamage = state.HasDamage,
                HullPercent = state.HullPercent,
                FloodPercent = state.FloodPercent,
                HasServerStats = true,
            };
        }

        public static string ModeLabel(Mode mode)
        {
            switch (mode)
            {
                case Mode.Pump: return "PUMP";
                case Mode.Repair: return "REPAIR";
                case Mode.Both: return "PUMP+REP";
                default: return "OFF";
            }
        }

        public static void CycleMode()
        {
            if (!ShipSession.IsActive || ShipSession.Ship == null || ShipSession.Ship.disabled) return;
            Ship ship = ShipSession.Ship;
            View current = GetView(ship);
            Mode next = (Mode)(((int)current.ActiveMode + 1) % 4);
            if (next != Mode.Off && current.PoolPercent == 0)
            {
                ModLog.Notify("Damage control depleted (resupply at Atlas Class or rearm from a naval supply container)");
                next = Mode.Off;
            }
            if (ShipSession.IsClientDriver)
            {
                _clientShipId = ship.persistentID.Id;
                _clientView.ActiveMode = next;
                NetBridge.SendToServer(new PvShipDamageControlCmd { ShipId = ship.persistentID.Id, Mode = (byte)next }, Channel.Reliable);
                NotifyMode(next);
                return;
            }
            SetMode(ship, next, true);
        }

        public static void OnClientCmd(INetworkPlayer connection, PvShipDamageControlCmd message)
        {
            if (!NetBridge.IsServer || connection == null) return;
            for (int i = 0; i < ShipRemoteDriver.Sessions.Count; i++)
            {
                ShipRemoteDriver.Session s = ShipRemoteDriver.Sessions[i];
                if (s.Connection != connection || s.Ship == null || s.Ship.persistentID.Id != message.ShipId) continue;
                Mode mode = message.Mode <= (byte)Mode.Both ? (Mode)message.Mode : Mode.Off;
                SetMode(s.Ship, mode, false);
                SendStateToClient(s.Connection, EnsureState(s.Ship));
                return;
            }
        }

        public static void OnServerState(INetworkPlayer _, PvShipDamageControlState message)
        {
            if (!ShipSession.IsActive || ShipSession.Ship == null || ShipSession.Ship.persistentID.Id != message.ShipId) return;
            _clientShipId = message.ShipId;
            _clientView = new View
            {
                ActiveMode = message.Mode <= (byte)Mode.Both ? (Mode)message.Mode : Mode.Off,
                PoolPercent = message.PoolPercent,
                PumpSeconds = message.PumpSeconds,
                RepairSeconds = message.RepairSeconds,
                HasFlood = message.HasFlood,
                HasDamage = message.HasDamage,
                HullPercent = message.HullPercent,
                FloodPercent = message.FloodPercent,
                HasServerStats = true,
            };
        }

        public static void RefillFromSupply(Ship ship, float dt)
        {
            if (!NetBridge.IsServer || ship == null || ship.disabled) return;
            Refill(EnsureState(ship), SupplyRefillFractionPerSec * dt);
        }

        public static void RefillFromNavalContainer(Rearmer rearmer, Ship ship)
        {
            if (!NetBridge.IsServer || ship == null || ship.disabled || rearmer == null) return;
            Unit source = rearmer.attachedUnit;
            if (source == null || source.definition == null || source.definition.jsonKey != NavalSupplyContainerKey) return;

            if (IsManaged(ship))
            {
                Refill(EnsureState(ship), ContainerRefillFraction);
                return;
            }

            float maxPool = MaxPool(ship);
            if (ship.damageControlAvailable < maxPool)
                ship.damageControlAvailable = Mathf.Min(maxPool, Mathf.Max(0f, ship.damageControlAvailable) + maxPool * ContainerRefillFraction);
        }

        private static void Refill(State state, float fraction)
        {
            if (state.Pool >= state.MaxPool) return;
            state.Pool = Mathf.Min(state.MaxPool, state.Pool + state.MaxPool * fraction);
            state.DepletedNotified = false;
            state.Ship.damageControlAvailable = state.Pool;
        }

        public static void Tick()
        {
            if (!NetBridge.IsServer) return;
            float now = Time.time;
            if (now < _nextTick) return;
            float dt = _nextTick <= 0f ? TickInterval : Mathf.Clamp(now - _nextTick + TickInterval, 0.05f, 1f);
            _nextTick = now + TickInterval;

            if (ShipSession.IsActive && ShipSession.Ship != null && !ShipSession.Ship.disabled)
            {
                EnsureState(ShipSession.Ship);
            }
            for (int i = 0; i < ShipRemoteDriver.Sessions.Count; i++)
            {
                Ship s = ShipRemoteDriver.Sessions[i].Ship;
                if (s != null && !s.disabled) EnsureState(s);
            }

            _prune.Clear();
            foreach (KeyValuePair<Ship, State> pair in _states)
            {
                Ship ship = pair.Key;
                if (ship == null || ship.disabled)
                {
                    _prune.Add(ship);
                    continue;
                }
                StepState(pair.Value, dt);
            }
            for (int i = 0; i < _prune.Count; i++) _states.Remove(_prune[i]);

            for (int i = 0; i < ShipRemoteDriver.Sessions.Count; i++)
            {
                ShipRemoteDriver.Session session = ShipRemoteDriver.Sessions[i];
                if (session.Ship == null || session.Ship.disabled || session.Connection == null) continue;
                if (_states.TryGetValue(session.Ship, out State st))
                {
                    byte pct = PoolPercent(st);
                    bool changed = st.ActiveMode != st.SyncedMode || pct != st.SyncedPoolPercent
                        || st.PumpSeconds != st.SyncedPumpSeconds || st.RepairSeconds != st.SyncedRepairSeconds
                        || st.HullPercent != st.SyncedHullPercent || st.FloodPercent != st.SyncedFloodPercent;
                    if (changed || now - st.LastSyncTime >= SyncKeepAlive)
                    {
                        st.LastSyncTime = now;
                        st.SyncedMode = st.ActiveMode;
                        st.SyncedPoolPercent = pct;
                        st.SyncedPumpSeconds = st.PumpSeconds;
                        st.SyncedRepairSeconds = st.RepairSeconds;
                        st.SyncedHullPercent = st.HullPercent;
                        st.SyncedFloodPercent = st.FloodPercent;
                        SendStateToClient(session.Connection, st);
                    }
                }
            }
        }

        private static void SetMode(Ship ship, Mode mode, bool notifyLocal)
        {
            State state = EnsureState(ship);
            if (mode != Mode.Off && state.Pool <= 0.01f) mode = Mode.Off;
            state.ActiveMode = mode;
            if (notifyLocal) NotifyMode(mode);
        }

        private static void NotifyMode(Mode mode)
        {
            switch (mode)
            {
                case Mode.Pump: ModLog.Notify("Damage control: Pumping & sealing leaks (100%)"); break;
                case Mode.Repair: ModLog.Notify("Damage control: Repairing hull & turrets (100%)"); break;
                case Mode.Both: ModLog.Notify("Damage control: Pump + Repair (60% speed)"); break;
                default: ModLog.Notify("Damage control: Off"); break;
            }
        }

        private static State EnsureState(Ship ship)
        {
            if (_states.TryGetValue(ship, out State existing)) return existing;
            float maxPool = MaxPool(ship);
            var created = new State
            {
                Ship = ship,
                MaxPool = maxPool,
                Pool = maxPool,
                ActiveMode = Mode.Off,
            };
            ship.damageControlAvailable = maxPool;
            _states[ship] = created;
            return created;
        }

        private static float MaxPool(Ship ship)
        {
            float totalDisp = 0f;
            if (ship.parts != null)
            {
                for (int i = 0; i < ship.parts.Count; i++)
                {
                    ShipPart part = ship.parts[i];
                    if (part != null && part.originalDisplacement > 0f) totalDisp += part.originalDisplacement;
                }
            }
            return totalDisp > 1f ? totalDisp * PoolFactor : FallbackPool;
        }

        private static void StepState(State state, float dt)
        {
            Ship ship = state.Ship;
            if (ship.parts == null || ship.parts.Count == 0) return;

            if (state.Pool <= 0.01f)
            {
                state.Pool = 0f;
                if (state.ActiveMode != Mode.Off)
                {
                    state.ActiveMode = Mode.Off;
                    if (!state.DepletedNotified)
                    {
                        state.DepletedNotified = true;
                        if (ShipSession.IsActive && ShipSession.Ship == ship)
                        {
                            ModLog.Notify("Damage control depleted");
                        }
                    }
                }
            }

            float speed = state.ActiveMode == Mode.Both ? BothSpeedMultiplier : 1f;
            bool doPump = (state.ActiveMode == Mode.Pump || state.ActiveMode == Mode.Both) && state.Pool > 0f;
            bool doRepair = (state.ActiveMode == Mode.Repair || state.ActiveMode == Mode.Both) && state.Pool > 0f;

            float maxPumpTime = 0f;
            float maxRepairTime = 0f;
            bool hasFlood = false;
            bool hasDamage = false;
            float hpSum = 0f;
            int partCount = 0;
            float maxFloodRatio = 0f;

            for (int i = 0; i < ship.parts.Count; i++)
            {
                ShipPart part = ship.parts[i];
                if (part == null) continue;
                hpSum += part.hitPoints;
                partCount++;
                float leakMaxVal = part.GetLeakMax();
                if (leakMaxVal > 0.01f) maxFloodRatio = Mathf.Max(maxFloodRatio, Mathf.Clamp01(part.GetLeak() / leakMaxVal));
                if (part.IsDetached()) continue;

                float origDisp = Mathf.Max(part.originalDisplacement, 1f);
                float leakMax = Mathf.Max(part.GetLeakMax(), MinLeakSealRate);

                float leak = GameAccess.ShipPartLeakRate != null ? GameAccess.ShipPartLeakRate(part) : 0f;
                float disp = GameAccess.ShipPartDisplacement != null ? GameAccess.ShipPartDisplacement(part) : origDisp;
                bool submerged = GameAccess.ShipPartSubmerged != null && GameAccess.ShipPartSubmerged(part);

                if (leak > 0.01f || disp < origDisp - 0.5f || submerged)
                {
                    hasFlood = true;
                    float sealTime = leak > 0.01f ? leak / (Mathf.Max(leakMax * LeakSealFactor, MinLeakSealRate) * speed) : 0f;
                    float pumpTime = disp < origDisp ? (origDisp - disp) / (origDisp * PumpFractionPerSec * speed) : 0f;
                    maxPumpTime = Mathf.Max(maxPumpTime, sealTime + pumpTime);
                }

                if (part.hitPoints < 99.5f)
                {
                    hasDamage = true;
                    float repTime = (100f - part.hitPoints) / (RepairHpPerSec * speed);
                    maxRepairTime = Mathf.Max(maxRepairTime, repTime);
                }

                if (doPump && state.Pool > 0f)
                {
                    if (part.leakToDisplacement < part.originalDisplacement)
                    {
                        part.leakToDisplacement = part.originalDisplacement;
                    }
                    if (GameAccess.ShipPartLeakRate != null)
                    {
                        ref float leakRef = ref GameAccess.ShipPartLeakRate(part);
                        if (leakRef > 0f)
                        {
                            float deltaLeak = Mathf.Min(leakRef, Mathf.Max(leakMax * LeakSealFactor, MinLeakSealRate) * speed * dt);
                            leakRef -= deltaLeak;
                            state.Pool -= (deltaLeak / leakMax) * SealPoolCost * origDisp;
                        }
                    }
                    if (GameAccess.ShipPartDisplacement != null && part.originalDisplacement > 0f && state.Pool > 0f)
                    {
                        ref float dispRef = ref GameAccess.ShipPartDisplacement(part);
                        if (dispRef < part.originalDisplacement)
                        {
                            float deltaDisp = Mathf.Min(part.originalDisplacement - dispRef, part.originalDisplacement * PumpFractionPerSec * speed * dt);
                            dispRef += deltaDisp;
                            state.Pool -= PumpPoolCost * deltaDisp;
                        }
                        if (GameAccess.ShipPartSubmerged != null && dispRef >= part.originalDisplacement * 0.5f)
                        {
                            GameAccess.ShipPartSubmerged(part) = false;
                        }
                    }
                }

                if (doRepair && state.Pool > 0f && part.hitPoints < 100f)
                {
                    float deltaHp = Mathf.Min(100f - part.hitPoints, RepairHpPerSec * speed * dt);
                    part.hitPoints += deltaHp;
                    state.Pool -= (deltaHp / 100f) * RepairPoolCost * origDisp;
                }
            }

            if (state.Pool < 0f) state.Pool = 0f;
            ship.damageControlAvailable = state.Pool;

            state.HasFlood = hasFlood;
            state.HasDamage = hasDamage;
            state.PumpSeconds = hasFlood ? (ushort)Mathf.Clamp(Mathf.CeilToInt(maxPumpTime), 1, 999) : (ushort)0;
            state.RepairSeconds = hasDamage ? (ushort)Mathf.Clamp(Mathf.CeilToInt(maxRepairTime), 1, 999) : (ushort)0;
            state.HullPercent = partCount > 0 ? (byte)Mathf.Clamp(Mathf.RoundToInt(hpSum / partCount), 0, 100) : (byte)100;
            state.FloodPercent = (byte)Mathf.Clamp(Mathf.RoundToInt(maxFloodRatio * 100f), 0, 100);

            if (state.ActiveMode == Mode.Pump && !hasFlood) state.ActiveMode = Mode.Off;
            else if (state.ActiveMode == Mode.Repair && !hasDamage) state.ActiveMode = Mode.Off;
            else if (state.ActiveMode == Mode.Both)
            {
                if (!hasFlood && !hasDamage) state.ActiveMode = Mode.Off;
                else if (!hasFlood) state.ActiveMode = Mode.Repair;
                else if (!hasDamage) state.ActiveMode = Mode.Pump;
            }
        }

        private static byte PoolPercent(State state)
        {
            if (state == null || state.MaxPool <= 1f) return 0;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(state.Pool / state.MaxPool * 100f), 0, 100);
        }

        private static void SendStateToClient(INetworkPlayer connection, State state)
        {
            if (connection == null || state == null || state.Ship == null) return;
            connection.Send(new PvShipDamageControlState
            {
                ShipId = state.Ship.persistentID.Id,
                Mode = (byte)state.ActiveMode,
                PoolPercent = PoolPercent(state),
                PumpSeconds = state.PumpSeconds,
                RepairSeconds = state.RepairSeconds,
                HasFlood = state.HasFlood,
                HasDamage = state.HasDamage,
                HullPercent = state.HullPercent,
                FloodPercent = state.FloodPercent,
            }, Channel.Unreliable);
        }
    }

    [OptionalPatch("manual ship damage control")]
    [HarmonyPatch(typeof(ShipPart), "DamageControl")]
    internal static class ShipPart_DamageControl_Patch
    {
        private static readonly ErrorThrottle Errors = new ErrorThrottle("ShipPart.DamageControl patch");

        private static bool Prefix(ShipPart __instance)
        {
            try
            {
                if (__instance != null && __instance.parentUnit is Ship ship && ShipDamageControl.IsManaged(ship))
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                Errors.Report(e);
            }
            return true;
        }
    }
}
