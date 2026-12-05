using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipSupplyRepair
    {
        private const string SupplyShipKey = "Aryx_SupplyShip1";
        private const float TickInterval = 0.5f;
        private const float RepairRangeSqr = 300f * 300f;
        private const float HpPerSecond = 10f;
        private const float BuoyancyFractionPerSecond = 0.15f;

        private static float _nextTick;
        private static readonly List<Ship> _suppliers = new List<Ship>();
        private static readonly HashSet<int> _notified = new HashSet<int>();

        public static void Tick()
        {
            if (!NetBridge.IsServer) return;
            float now = Time.time;
            if (now < _nextTick) return;
            _nextTick = now + TickInterval;

            List<Unit> all = UnitRegistry.allUnits;
            if (all == null || all.Count == 0) return;

            _suppliers.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] is Ship ship && ship != null && !ship.disabled && IsAtlasSupplyShip(ship))
                {
                    _suppliers.Add(ship);
                }
            }
            if (_suppliers.Count == 0) return;

            for (int i = 0; i < all.Count; i++)
            {
                if (!(all[i] is Ship target) || target == null || target.disabled) continue;

                Ship supplier = FindNearestSupplier(target);
                if (supplier == null)
                {
                    _notified.Remove(target.GetInstanceID());
                    continue;
                }

                ShipDamageControl.RefillFromSupply(target, TickInterval);
                if (RepairShip(target, TickInterval))
                {
                    int id = target.GetInstanceID();
                    if (_notified.Add(id)) NotifyIfPlayerInvolved(supplier, target, "Repairing & restoring buoyancy: " + target.unitName);
                }
                else
                {
                    int id = target.GetInstanceID();
                    if (_notified.Remove(id)) NotifyIfPlayerInvolved(supplier, target, "Repair complete: " + target.unitName);
                }
            }
        }

        public static void Reset()
        {
            _nextTick = 0f;
            _suppliers.Clear();
            _notified.Clear();
        }

        private static bool IsAtlasSupplyShip(Ship ship)
        {
            return ship.definition != null && ship.definition.jsonKey == SupplyShipKey;
        }

        private static Ship FindNearestSupplier(Ship target)
        {
            Vector3 pos = target.transform.position;
            Ship best = null;
            float bestSqr = RepairRangeSqr;
            for (int i = 0; i < _suppliers.Count; i++)
            {
                Ship s = _suppliers[i];
                if (s == target || s.NetworkHQ != target.NetworkHQ) continue;
                float sqr = (s.transform.position - pos).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = s;
                }
            }
            return best;
        }

        private static bool RepairShip(Ship target, float dt)
        {
            if (target.parts == null || target.parts.Count == 0) return false;
            bool anyWork = false;
            for (int i = 0; i < target.parts.Count; i++)
            {
                ShipPart part = target.parts[i];
                if (part == null || part.IsDetached()) continue;

                if (part.hitPoints < 100f)
                {
                    part.hitPoints = Mathf.Min(100f, part.hitPoints + HpPerSecond * dt);
                    anyWork = true;
                }

                if (part.leakToDisplacement < part.originalDisplacement)
                {
                    part.leakToDisplacement = part.originalDisplacement;
                    anyWork = true;
                }

                if (GameAccess.ShipPartLeakRate != null)
                {
                    ref float leakRate = ref GameAccess.ShipPartLeakRate(part);
                    if (leakRate > 0f)
                    {
                        leakRate = 0f;
                        anyWork = true;
                    }
                }

                if (GameAccess.ShipPartDisplacement != null && part.originalDisplacement > 0f)
                {
                    ref float disp = ref GameAccess.ShipPartDisplacement(part);
                    if (disp < part.originalDisplacement)
                    {
                        disp = Mathf.Min(part.originalDisplacement, disp + part.originalDisplacement * BuoyancyFractionPerSecond * dt);
                        anyWork = true;
                    }
                    if (GameAccess.ShipPartSubmerged != null && disp >= part.originalDisplacement * 0.5f)
                    {
                        GameAccess.ShipPartSubmerged(part) = false;
                    }
                }
            }
            return anyWork;
        }

        private static void NotifyIfPlayerInvolved(Ship supplier, Ship target, string text)
        {
            if (ShipSession.IsActive && (ShipSession.Ship == supplier || ShipSession.Ship == target))
            {
                ModLog.Notify(text);
            }
        }
    }
}
