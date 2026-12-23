using UnityEngine;

namespace PlayableVehicles
{
    internal static class NavalSpots
    {
        private const float MinRadius = 750f;
        internal const float MaxRadius = 4500f;
        private const float RingStep = 150f;
        private const float PointSpacing = 140f;
        private const float MinDepth = 10f;
        private const float ProbeHeight = 4096f;
        private const float ProbeDepth = 1200f;
        private const float BodyMargin = 40f;
        private const float SampleStep = 20f;

        public static Vector3 Channel(float length, float width)
        {
            float halfLength = Mathf.Max(length * 0.5f, 20f);
            float stern = halfLength + BodyMargin;
            float beam = Mathf.Max(width * 0.5f, 8f) + BodyMargin;
            return new Vector3(beam, stern, stern + Mathf.Max(120f, 2f * halfLength));
        }

        public static float HullRadius(float length, float width)
        {
            float l = Mathf.Max(length * 0.5f, 20f);
            float w = Mathf.Max(width * 0.5f, 8f);
            return Mathf.Sqrt(l * l + w * w);
        }

        public static bool ClearOfShip(Vector2 relative, Vector2 forward, float run, float radius, float otherRadius)
        {
            float along = Mathf.Clamp(Vector2.Dot(relative, forward), 0f, run);
            float clearance = radius + otherRadius + BodyMargin;
            return (relative - forward * along).sqrMagnitude > clearance * clearance;
        }

        private static Vector3[] ShipPositions()
        {
            Ship[] ships = Object.FindObjectsByType<Ship>(FindObjectsSortMode.None);
            var positions = new Vector3[ships.Length];
            for (int i = 0; i < ships.Length; i++)
            {
                Ship ship = ships[i];
                Vector3 p = ship.transform.position;
                UnitDefinition d = ship.definition;
                positions[i] = new Vector3(p.x, d != null ? HullRadius(d.length, d.width) : 180f, p.z);
            }
            return positions;
        }

        internal static MapSettings CurrentMap
        {
            get
            {
                LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
                return level != null ? level.LoadedMapSettings : null;
            }
        }

        public static bool TryFind(Airbase airbase, ShipDefinition definition, out Vector3 position, out Quaternion rotation)
            => Search(CurrentMap, airbase, definition, true, out position, out rotation);

        internal static bool HasDeepWater(MapSettings map, Airbase airbase, ShipDefinition definition)
            => Search(map, airbase, definition, false, out _, out _);

        private static bool Search(MapSettings map, Airbase airbase, ShipDefinition definition, bool requireFree,
            out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (map == null || airbase == null || definition == null) return false;

            Transform anchor = airbase.center != null ? airbase.center : airbase.transform;
            Vector3 center = anchor.position;
            float seaY = Datum.LocalSeaY;
            Vector2 size = map.MapSize;
            if (!InsideMap(0f, 0f, size) || !float.IsFinite(seaY) || !float.IsFinite(center.y)) return false;
            float top = ProbeTop(seaY, center.y);
            bool islands = IsIslandMap(map.name);
            int mask = PhysicsLayers.StaticsMask | PhysicsLayers.DefaultMask;
            if (!float.IsFinite(definition.length) || !float.IsFinite(definition.width)
                || !float.IsFinite(definition.height) || !float.IsFinite(definition.spawnOffset.y)) return false;
            float height = Mathf.Max(definition.height, 10f);
            float hull = HullRadius(definition.length, definition.width);
            Vector3 channel = Channel(definition.length, definition.width);
            float beam = channel.x, stern = channel.y, ahead = channel.z;
            float run = ahead - stern;
            int rows = Mathf.CeilToInt((stern + ahead) / SampleStep);
            int columns = Mathf.CeilToInt(beam / SampleStep);
            Vector3[] ships = requireFree ? ShipPositions() : null;

            for (float radius = MinRadius; radius <= MaxRadius; radius += RingStep)
            {
                int count = Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * radius / PointSpacing));
                for (int i = 0; i < count; i++)
                {
                    float angle = i * 2f * Mathf.PI / count;
                    Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vector3 flat = new Vector3(center.x + dir.x * radius, seaY, center.z + dir.z * radius);
                    if (!WaterAt(flat)) continue;
                    if (!WaterAt(flat + dir * ahead) || !WaterAt(flat - dir * stern)) continue;
                    Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
                    if (requireFree)
                    {
                        if (!ClearChannel(flat, dir)) continue;
                        Vector3 half = new Vector3(beam, (height + MinDepth + Mathf.Abs(definition.spawnOffset.y)) * 0.5f, stern + run * 0.5f);
                        Vector3 box = flat + dir * (run * 0.5f) + Vector3.up * (half.y - MinDepth);
                        if (Physics.CheckBox(box, half, rot, mask | PhysicsLayers.ShipsMask, QueryTriggerInteraction.Ignore)) continue;
                    }
                    if (!DeepChannel(flat, dir)) continue;

                    position = flat;
                    rotation = rot;
                    return true;
                }
            }
            return false;

            bool ClearChannel(Vector3 point, Vector3 forward)
            {
                Vector2 heading = new Vector2(forward.x, forward.z);
                foreach (Vector3 ship in ships)
                    if (!ClearOfShip(new Vector2(ship.x - point.x, ship.z - point.z), heading, run, hull, ship.y)) return false;
                return true;
            }

            bool DeepChannel(Vector3 point, Vector3 forward)
            {
                Vector3 step = new Vector3(forward.z, 0f, -forward.x) * (beam / columns);
                for (int row = 0; row <= rows; row++)
                {
                    Vector3 mid = point + forward * Mathf.Lerp(-stern, ahead, row / (float)rows);
                    for (int col = -columns; col <= columns; col++)
                        if (!WaterAt(mid + step * col)) return false;
                }
                return true;
            }

            bool WaterAt(Vector3 point)
            {
                GlobalPosition global = point.ToGlobalPosition();
                if (!InsideMap(global.x, global.z, size)) return false;
                Vector3 from = new Vector3(point.x, top, point.z);
                bool found = Physics.Raycast(from, Vector3.down, out RaycastHit hit,
                    (top - seaY) + ProbeDepth, mask, QueryTriggerInteraction.Ignore);
                return HasDepth(found, seaY, hit.point.y, islands);
            }
        }

        private static float ProbeTop(float seaY, float anchorY) => Mathf.Max(seaY, anchorY) + ProbeHeight;

        private static bool InsideMap(float x, float z, Vector2 size)
            => float.IsFinite(size.x) && float.IsFinite(size.y)
                && Mathf.Abs(x) < size.x * 0.5f && Mathf.Abs(z) < size.y * 0.5f;

        private static bool IsIslandMap(string mapName) => mapName == "Terrain_naval";

        private static bool HasDepth(bool found, float seaY, float hitY, bool islands)
        {
            if (!found) return islands;
            return float.IsFinite(hitY) && seaY - hitY >= MinDepth;
        }
    }
}
