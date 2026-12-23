using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal readonly struct ShipCameraProfile
    {
        public readonly float DeckHeight;
        public readonly float TopHeight;
        public readonly float MinDist;
        public readonly float MaxDist;
        public readonly Vector3 BridgeLocal;

        public ShipCameraProfile(float deckHeight, float topHeight, float minDist, float maxDist, Vector3 bridgeLocal)
        {
            DeckHeight = deckHeight;
            TopHeight = topHeight;
            MinDist = minDist;
            MaxDist = maxDist;
            BridgeLocal = bridgeLocal;
        }
    }

    internal static class ShipCameraProfiles
    {
        private static readonly Dictionary<string, ShipCameraProfile> ByKey =
            new Dictionary<string, ShipCameraProfile>(StringComparer.OrdinalIgnoreCase)
            {
                ["AssaultCarrier1"] = new ShipCameraProfile(17f, 46f, 122f, 410f, new Vector3(6.0f, 30.5f, 49.0f)),
                ["FleetCarrier1"] = new ShipCameraProfile(19f, 51f, 135f, 440f, new Vector3(18.9f, 27.5f, 11.5f)),
                ["SmallCarrier1"] = new ShipCameraProfile(11f, 25f, 58f, 210f, new Vector3(-12.4f, 11.2f, 32.5f)),
                ["Destroyer1"] = new ShipCameraProfile(11.5f, 26f, 82f, 280f, new Vector3(0f, 12.5f, 8.5f)),
                ["Frigate1"] = new ShipCameraProfile(10.5f, 32f, 64f, 230f, new Vector3(0f, 9.5f, 25.0f)),
                ["Corvette1"] = new ShipCameraProfile(6.5f, 15f, 42f, 155f, new Vector3(0f, 5.2f, 6.5f)),
                ["PatrolBoat1"] = new ShipCameraProfile(4.8f, 12f, 20f, 95f, new Vector3(0f, 4.6f, 0.8f)),
                ["LandingCraft1"] = new ShipCameraProfile(4.5f, 11f, 18f, 85f, new Vector3(5.74f, 3.5f, 7.5f)),

                ["Aryx_Supercarrier1"] = new ShipCameraProfile(20f, 50f, 150f, 480f, new Vector3(31.8f, 31.0f, 30.0f)),
                ["Aryx_EscortCarrier1"] = new ShipCameraProfile(15f, 31f, 105f, 350f, new Vector3(13.8f, 18.5f, 24.5f)),
                ["Aryx_LightCATOBAR1"] = new ShipCameraProfile(15f, 31f, 105f, 350f, new Vector3(13.8f, 18.5f, 24.5f)),
                ["Aryx_StrikeCarrier1"] = new ShipCameraProfile(16f, 34f, 112f, 375f, new Vector3(15.0f, 22.5f, 32.0f)),
                ["Aryx_SupplyShip1"] = new ShipCameraProfile(14f, 33f, 98f, 340f, new Vector3(0f, 23.5f, 14.5f)),
                ["Aryx_HeavyFrigate1"] = new ShipCameraProfile(11f, 28f, 66f, 235f, new Vector3(0f, 13.0f, 14.0f)),
                ["Aryx_MissileFrigate_Styx"] = new ShipCameraProfile(6.5f, 16f, 34f, 135f, new Vector3(0f, 6.2f, 7.5f)),
                ["Aryx_Gunboat1"] = new ShipCameraProfile(4.5f, 10.5f, 19f, 90f, new Vector3(0f, 4.2f, 5.5f)),
                ["Aryx_USV1"] = new ShipCameraProfile(2.0f, 5.5f, 11f, 48f, new Vector3(0f, 1.6f, 1.2f)),

                ["P_SuperCarrier1"] = new ShipCameraProfile(22f, 52f, 165f, 540f, new Vector3(25.0f, 28.5f, 24.0f)),
                ["P_Cruiser1"] = new ShipCameraProfile(13f, 30f, 92f, 315f, new Vector3(0f, 14.0f, 8.0f)),
                ["P_Corvette1"] = new ShipCameraProfile(7.5f, 22f, 44f, 165f, new Vector3(0f, 8.0f, 14.5f)),
                ["P_Ekranoplan1"] = new ShipCameraProfile(14f, 30f, 88f, 320f, new Vector3(0f, 15.5f, 84.0f)),
                ["P_DroneBoat1"] = new ShipCameraProfile(2.5f, 6.5f, 12f, 52f, new Vector3(0f, 2.4f, 0.8f)),
            };

        private static readonly string[] BridgeKeywords = { "bridge", "wheelhouse", "helm", "island", "tower" };
        private static readonly string[] IgnoreKeywords = { "lod", "spotlight", "sound", "collider", "force", "light" };

        public static bool HasPreset(string key) => !string.IsNullOrEmpty(key) && ByKey.ContainsKey(key);

        public static ShipCameraProfile Resolve(Unit vehicle, Bounds hull, float centerOfMass, float roofClearance)
        {
            string key = vehicle.definition != null ? vehicle.definition.jsonKey : null;
            if (!string.IsNullOrEmpty(key) && ByKey.TryGetValue(key, out ShipCameraProfile profile))
            {
                float maxD = Mathf.Max(profile.MaxDist, ModConfig.CameraMaxDistance.Value);
                return new ShipCameraProfile(profile.DeckHeight, profile.TopHeight, profile.MinDist, maxD, profile.BridgeLocal);
            }

            float mastHeight = hull.max.y - centerOfMass;
            float deckH = Mathf.Clamp(mastHeight * 0.42f, 2.5f, 20f);
            float topH = Mathf.Max(deckH + 4f, mastHeight + roofClearance);
            float minD = Mathf.Max(hull.size.z * 0.52f, Mathf.Min(hull.size.x * 1.1f, hull.size.z * 0.75f), 11f);
            float maxDist = Mathf.Max(minD * 3.2f, ModConfig.CameraMaxDistance.Value);
            Vector3 bridge = DetectBridgeLocal(vehicle, hull);
            return new ShipCameraProfile(deckH, topH, minD, maxDist, bridge);
        }

        private static Vector3 DetectBridgeLocal(Unit vehicle, Bounds hull)
        {
            Transform root = vehicle.transform;
            bool found = false;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;

            foreach (Transform t in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                string lower = t.name.ToLowerInvariant();
                bool ignored = false;
                for (int i = 0; i < IgnoreKeywords.Length; i++)
                {
                    if (lower.Contains(IgnoreKeywords[i])) { ignored = true; break; }
                }
                if (ignored) continue;

                int prio = -1;
                for (int i = 0; i < BridgeKeywords.Length; i++)
                {
                    if (lower.Contains(BridgeKeywords[i])) { prio = BridgeKeywords.Length - i; break; }
                }
                if (prio < 0) continue;

                Vector3 lp = root.InverseTransformPoint(t.position);
                if (!hull.Contains(lp) && Mathf.Abs(lp.x) > hull.extents.x + 5f) continue;
                float score = prio * 100f + lp.y + lp.z * 0.25f;
                if (!found || score > bestScore)
                {
                    found = true;
                    bestScore = score;
                    best = lp;
                }
            }

            if (found)
            {
                return new Vector3(
                    Mathf.Clamp(best.x, hull.min.x + 1f, hull.max.x - 1f),
                    Mathf.Clamp(best.y + 3.0f, 1.5f, hull.max.y),
                    Mathf.Clamp(best.z + 2.5f, hull.min.z, hull.max.z));
            }
            return new Vector3(0f, Mathf.Clamp(hull.max.y * 0.52f, 2f, 22f), hull.max.z * 0.14f);
        }
    }
}
