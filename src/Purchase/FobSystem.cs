using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class FobSystem
    {
        private const string CoreKey = "ammoDump";
        private const string NetKey = "camoNet1";
        private const string WallKey = "hesco5";
        private const string UniquePrefix = "PV_FOB_";
        private const int MaxFobsSmallFaction = 3;
        private const int MaxFobsLargeFaction = 1;
        private const int LargeFactionPlayers = 3;
        private const float MaxDeploySpeed = 1.5f;
        private const float MinEnemyDistance = 250f;
        private const float MinStructureDistance = 18f;

        private sealed class FobEntry
        {
            public Building Core;
            public readonly List<Unit> Props = new List<Unit>(4);
            public string TruckKey;
            public ulong OwnerKey;
        }

        private static readonly HashSet<uint> _fobIds = new HashSet<uint>();
        private static readonly Dictionary<uint, FobEntry> _entries = new Dictionary<uint, FobEntry>();
        private static readonly Dictionary<ulong, List<Building>> _playerFobs = new Dictionary<ulong, List<Building>>();
        private static int _nextSeq = 1;

        public static bool IsFobTruck(GroundVehicle vehicle)
        {
            if (vehicle == null || vehicle.disabled || vehicle.definition == null) return false;
            string key = vehicle.definition.jsonKey;
            return key == "Truck2-M" || key == "HLT-M";
        }

        public static bool IsFob(Building building)
        {
            if (building == null || building.disabled) return false;
            if (_fobIds.Contains(building.persistentID.Id)) return true;
            return !string.IsNullOrEmpty(building.UniqueName) && building.UniqueName.StartsWith(UniquePrefix);
        }

        public static void Toggle(GroundVehicle truck, VehicleDriver driver)
        {
            if (truck == null || driver == null || !IsFobTruck(truck)) return;
            if (driver.BodyVelocity.magnitude > MaxDeploySpeed)
            {
                ModLog.Notify("Stop the truck to deploy FOB");
                return;
            }
            if (NetBridge.IsClientOnly)
            {
                NetBridge.SendToServer(new PvDeployFobRequest { VehicleId = truck.persistentID.Id }, Mirage.Channel.Reliable);
                return;
            }
            GameManager.GetLocalPlayer(out Player local);
            DeployServer(local, truck, null);
        }

        public static void PackUp(Building fob)
        {
            if (fob == null || !IsFob(fob)) return;
            if (NetBridge.IsClientOnly)
            {
                NetBridge.SendToServer(new PvPackFobRequest { BuildingId = fob.persistentID.Id }, Mirage.Channel.Reliable);
                return;
            }
            GameManager.GetLocalPlayer(out Player local);
            PackUpServer(local, fob, null);
        }

        public static void OnDeployRequest(Mirage.INetworkPlayer connection, PvDeployFobRequest message)
        {
            if (!NetBridge.IsServer) return;
            Player player = connection != null && connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            GroundVehicle truck = UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = message.VehicleId }), out Unit unit)
                ? unit as GroundVehicle : null;
            DeployServer(player, truck, connection);
        }

        public static void OnPackRequest(Mirage.INetworkPlayer connection, PvPackFobRequest message)
        {
            if (!NetBridge.IsServer) return;
            Player player = connection != null && connection.Identity != null ? connection.Identity.GetComponent<Player>() : null;
            Building fob = UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = message.BuildingId }), out Unit unit)
                ? unit as Building : null;
            PackUpServer(player, fob, connection);
        }

        private static void DeployServer(Player player, GroundVehicle truck, Mirage.INetworkPlayer replyTo)
        {
            if (!NetBridge.IsServer || truck == null || truck.disabled || !IsFobTruck(truck))
            {
                Notify(replyTo, "Cannot deploy FOB here");
                return;
            }
            if (player == null || player.HQ == null || truck.NetworkHQ != player.HQ)
            {
                Notify(replyTo, "No faction HQ");
                return;
            }
            if (truck.IsSlung())
            {
                Notify(replyTo, "Cannot deploy FOB while slung");
                return;
            }
            if (truck.rb != null && !truck.rb.isKinematic && truck.rb.linearVelocity.magnitude > MaxDeploySpeed)
            {
                Notify(replyTo, "Stop the truck to deploy FOB");
                return;
            }

            PruneDead();
            ulong pKey = PurchaseServer.PlayerKey(player);
            int maxFobs = MaxFobsFor(player.HQ);
            if (_playerFobs.TryGetValue(pKey, out List<Building> list) && list.Count >= maxFobs)
            {
                Notify(replyTo, "FOB limit reached (" + maxFobs + ")");
                return;
            }

            Vector3 pos = truck.transform.position;
            if (!Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 15f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)
                || hit.point.y < Datum.LocalSeaY + 0.5f || hit.normal.y < 0.85f)
            {
                Notify(replyTo, "Find flatter dry ground to deploy FOB");
                return;
            }

            if (TooCloseToStructureOrEnemy(hit.point, player.HQ))
            {
                Notify(replyTo, "Area blocked or enemies too close");
                return;
            }

            Spawner spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawner == null || Encyclopedia.Lookup == null)
            {
                Notify(replyTo, "Spawner unavailable");
                return;
            }

            string truckKey = truck.definition.jsonKey;
            float yaw = truck.transform.eulerAngles.y;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 center = hit.point;

            if (VehicleSession.IsActive && VehicleSession.Vehicle == truck) VehicleSession.Toggle();
            truck.NetworkunitState = Unit.UnitState.Returned;
            truck.Networkdisabled = true;
            Object.Destroy(truck.gameObject, 0.2f);

            string unique = UniquePrefix + (_nextSeq++);
            Building core = SpawnPart(spawner, CoreKey, center, rot, new Vector3(0f, 0f, -1.0f), 0f, player.HQ, unique) as Building;
            if (core == null)
            {
                Notify(replyTo, "Failed to build FOB");
                return;
            }
            core.unitName = "FOB";

            var entry = new FobEntry { Core = core, TruckKey = truckKey, OwnerKey = pKey };
            AddProp(entry, SpawnPart(spawner, NetKey, center, rot, Vector3.zero, 0f, player.HQ, null));
            AddProp(entry, SpawnPart(spawner, WallKey, center, rot, new Vector3(0f, 0f, -10.0f), 90f, player.HQ, null));
            AddProp(entry, SpawnPart(spawner, WallKey, center, rot, new Vector3(-9.0f, 0f, 0f), 0f, player.HQ, null));
            AddProp(entry, SpawnPart(spawner, WallKey, center, rot, new Vector3(9.0f, 0f, 0f), 0f, player.HQ, null));

            uint id = core.persistentID.Id;
            _fobIds.Add(id);
            _entries[id] = entry;
            if (list == null) _playerFobs[pKey] = list = new List<Building>(MaxFobsSmallFaction);
            list.Add(core);

            if (NetBridge.HasModClients)
            {
                NetBridge.SendToModClients(new PvFobState { BuildingId = id, Active = true }, Mirage.Channel.Reliable);
            }
            Notify(replyTo, "FOB deployed (" + list.Count + "/" + maxFobs + ")");
        }

        private static int MaxFobsFor(FactionHQ hq)
        {
            if (hq == null) return MaxFobsSmallFaction;
            List<Player> players = hq.GetPlayers(false);
            return players != null && players.Count > LargeFactionPlayers ? MaxFobsLargeFaction : MaxFobsSmallFaction;
        }

        private static void PackUpServer(Player player, Building fob, Mirage.INetworkPlayer replyTo)
        {
            if (!NetBridge.IsServer || fob == null || fob.disabled || !IsFob(fob))
            {
                Notify(replyTo, "FOB not found");
                return;
            }
            if (player == null || player.HQ == null || fob.NetworkHQ != player.HQ)
            {
                Notify(replyTo, "FOB belongs to another faction");
                return;
            }
            if (IsContested(fob))
            {
                Notify(replyTo, "Cannot pack up FOB: enemies nearby");
                return;
            }

            uint id = fob.persistentID.Id;
            Vector3 pos = fob.transform.position;
            Quaternion rot = fob.transform.rotation;
            FactionHQ hq = fob.NetworkHQ;
            string truckKey = "HLT-M";

            if (_entries.TryGetValue(id, out FobEntry entry))
            {
                if (!string.IsNullOrEmpty(entry.TruckKey)) truckKey = entry.TruckKey;
                for (int i = 0; i < entry.Props.Count; i++)
                {
                    Unit prop = entry.Props[i];
                    if (prop != null) Object.Destroy(prop.gameObject);
                }
                _entries.Remove(id);
                if (_playerFobs.TryGetValue(entry.OwnerKey, out List<Building> list)) list.Remove(fob);
            }

            _fobIds.Remove(id);
            fob.NetworkunitState = Unit.UnitState.Returned;
            fob.Networkdisabled = true;
            Object.Destroy(fob.gameObject, 0.1f);

            if (NetBridge.HasModClients)
            {
                NetBridge.SendToModClients(new PvFobState { BuildingId = id, Active = false }, Mirage.Channel.Reliable);
            }

            Spawner spawner = NetworkSceneSingleton<Spawner>.i;
            if (spawner != null && Encyclopedia.Lookup != null
                && Encyclopedia.Lookup.TryGetValue(truckKey, out UnitDefinition def) && def is VehicleDefinition vDef && vDef.unitPrefab != null)
            {
                Vector3 spawnPos = pos;
                if (Physics.Raycast(pos + Vector3.up * 10f, Vector3.down, out RaycastHit h, 30f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
                {
                    spawnPos = h.point;
                }
                spawner.SpawnVehicle(vDef.unitPrefab, spawnPos.ToGlobalPosition() + Vector3.up * vDef.spawnOffset.y,
                    rot, Vector3.zero, hq, null, 1f, true, player);
            }

            Notify(replyTo, "FOB packed up");
        }

        private static void AddProp(FobEntry entry, Unit prop)
        {
            if (prop != null) entry.Props.Add(prop);
        }

        private static Unit SpawnPart(Spawner spawner, string key, Vector3 center, Quaternion rot, Vector3 localOffset, float yawDeg, FactionHQ hq, string uniqueName)
        {
            if (!Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition def) || def == null || def.unitPrefab == null) return null;
            Vector3 wp = center + rot * localOffset;
            if (Physics.Raycast(wp + Vector3.up * 20f, Vector3.down, out RaycastHit h, 50f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore))
            {
                wp.y = h.point.y + (key == WallKey ? Mathf.Max(def.spawnOffset.y, 0.65f) : 0f);
            }
            Quaternion wr = rot * Quaternion.Euler(0f, yawDeg, 0f);
            if (def is BuildingDefinition) return spawner.SpawnBuilding(def.unitPrefab, wp.ToGlobalPosition(), wr, hq, null, uniqueName, false, null);
            return spawner.SpawnScenery(def.unitPrefab, wp.ToGlobalPosition(), wr, null);
        }

        private static bool TooCloseToStructureOrEnemy(Vector3 pos, FactionHQ ownHq)
        {
            List<Unit> all = UnitRegistry.allUnits;
            if (all == null) return false;
            float structSqr = MinStructureDistance * MinStructureDistance;
            float enemySqr = MinEnemyDistance * MinEnemyDistance;
            for (int i = 0; i < all.Count; i++)
            {
                Unit u = all[i];
                if (u == null || u.disabled) continue;
                float d2 = (u.transform.position - pos).sqrMagnitude;
                if ((u is Building || PurchasePoint.DepotFor(u) != null) && d2 < structSqr) return true;
                if (u.NetworkHQ != null && u.NetworkHQ != ownHq && d2 < enemySqr) return true;
            }
            return false;
        }

        public static bool IsContested(Building fob)
        {
            if (fob == null || fob.disabled) return true;
            List<Unit> all = UnitRegistry.allUnits;
            if (all == null) return false;
            Vector3 pos = fob.transform.position;
            float enemySqr = MinEnemyDistance * MinEnemyDistance;
            for (int i = 0; i < all.Count; i++)
            {
                Unit u = all[i];
                if (u == null || u.disabled || u.NetworkHQ == null || u.NetworkHQ == fob.NetworkHQ) continue;
                if ((u.transform.position - pos).sqrMagnitude < enemySqr) return true;
            }
            return false;
        }

        private static readonly float[] ExitForwardOffsets = { 16f, 20f, 24f, 13f };
        private static readonly float[] ExitLateralOffsets = { 0f, -5f, 5f, -9f, 9f };

        public static bool TryFindSpawnSpot(Building fob, VehicleDefinition definition, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (fob == null || definition == null) return false;

            Transform ft = fob.transform;
            Vector3 flatForward = new Vector3(ft.forward.x, 0f, ft.forward.z);
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            flatForward.Normalize();
            Vector3 flatRight = new Vector3(flatForward.z, 0f, -flatForward.x);

            float radius = Mathf.Max(definition.width, definition.length) * 0.55f + 1f;
            float seaY = Datum.LocalSeaY;
            Vector3 originBase = ft.position;

            for (int f = 0; f < ExitForwardOffsets.Length; f++)
            {
                for (int l = 0; l < ExitLateralOffsets.Length; l++)
                {
                    Vector3 probe = originBase + flatForward * ExitForwardOffsets[f] + flatRight * ExitLateralOffsets[l] + Vector3.up * 20f;
                    if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 50f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.point.y < seaY + 0.3f || hit.normal.y < 0.8f) continue;

                    Vector3 checkCenter = hit.point + Vector3.up * (radius * 0.6f + 0.5f);
                    if (Physics.CheckSphere(checkCenter, radius * 0.6f, ~(PhysicsLayers.StaticsMask | PhysicsLayers.WaterMask), QueryTriggerInteraction.Ignore)) continue;

                    position = hit.point;
                    rotation = Quaternion.LookRotation(flatForward, hit.normal);
                    return true;
                }
            }
            return false;
        }

        public static void OnFobState(Mirage.INetworkPlayer _, PvFobState message)
        {
            if (NetBridge.IsServer) return;
            if (message.Active) _fobIds.Add(message.BuildingId);
            else _fobIds.Remove(message.BuildingId);
        }

        public static void SendStateTo(Mirage.INetworkPlayer connection)
        {
            PruneDead();
            foreach (uint id in _fobIds)
            {
                connection.Send(new PvFobState { BuildingId = id, Active = true }, Mirage.Channel.Reliable);
            }
        }

        public static void Reset()
        {
            _fobIds.Clear();
            _entries.Clear();
            _playerFobs.Clear();
            _nextSeq = 1;
        }

        private static void PruneDead()
        {
            if (_playerFobs.Count == 0) return;
            foreach (KeyValuePair<ulong, List<Building>> pair in _playerFobs)
            {
                List<Building> list = pair.Value;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i] == null || list[i].disabled) list.RemoveAt(i);
                }
            }
        }

        private static void Notify(Mirage.INetworkPlayer replyTo, string text)
        {
            if (replyTo == null) ModLog.Notify(text);
        }
    }
}
