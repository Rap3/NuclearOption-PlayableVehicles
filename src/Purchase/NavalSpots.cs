using UnityEngine;

namespace PlayableVehicles
{
    internal static class NavalSpots
    {
        private const float MinRadius = 250f;
        private const float MaxRadius = 4500f;
        private const float RingStep = 150f;
        private const float PointSpacing = 140f;
        private const float MinDepth = 10f;
        private const float ProbeHeight = 500f;
        private const float ProbeDepth = 1200f;
        private const float BodyMargin = 12f;

        private static readonly Collider[] _overlap = new Collider[16];

        public static bool TryFind(Airbase airbase, ShipDefinition definition, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (airbase == null || definition == null) return false;

            Transform anchor = airbase.center != null ? airbase.center : airbase.transform;
            Vector3 center = anchor.position;
            float seaY = Datum.LocalSeaY;
            float halfL = Mathf.Max(definition.length * 0.5f, 20f);
            float halfW = Mathf.Max(definition.width * 0.5f, 8f);
            float height = Mathf.Max(definition.height, 10f);

            for (float radius = MinRadius; radius <= MaxRadius; radius += RingStep)
            {
                int count = Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * radius / PointSpacing));
                for (int i = 0; i < count; i++)
                {
                    float angle = i * 2f * Mathf.PI / count;
                    Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    Vector3 flat = new Vector3(center.x + dir.x * radius, seaY, center.z + dir.z * radius);
                    Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

                    if (!DeepEnough(flat, rot, seaY, halfL, halfW)) continue;
                    if (Occupied(flat, rot, seaY, halfL, halfW, height)) continue;

                    position = flat;
                    rotation = rot;
                    return true;
                }
            }
            return false;
        }

        private static bool DeepEnough(Vector3 flat, Quaternion rot, float seaY, float halfL, float halfW)
        {
            if (!WaterAt(flat, seaY)) return false;
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            return WaterAt(flat + fwd * halfL, seaY)
                && WaterAt(flat - fwd * halfL, seaY)
                && WaterAt(flat + right * halfW, seaY)
                && WaterAt(flat - right * halfW, seaY);
        }

        private static bool WaterAt(Vector3 point, float seaY)
        {
            Vector3 from = new Vector3(point.x, seaY + ProbeHeight, point.z);
            int mask = PhysicsLayers.StaticsMask | PhysicsLayers.DefaultMask;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, ProbeHeight + ProbeDepth, mask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }
            return seaY - hit.point.y >= MinDepth;
        }

        private static bool Occupied(Vector3 flat, Quaternion rot, float seaY, float halfL, float halfW, float height)
        {
            Vector3 half = new Vector3(halfW + BodyMargin, height * 0.5f, halfL + BodyMargin);
            Vector3 boxCenter = new Vector3(flat.x, seaY + half.y + 1f, flat.z);
            int mask = PhysicsLayers.StaticsMask | PhysicsLayers.ShipsMask | PhysicsLayers.DefaultMask;
            int hits = Physics.OverlapBoxNonAlloc(boxCenter, half, _overlap, rot, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider col = _overlap[i];
                if (col == null) continue;
                if (col.GetComponentInParent<Unit>() != null) return true;
                if (col.gameObject.layer == PhysicsLayers.Statics || col.gameObject.layer == PhysicsLayers.Ships) return true;
            }
            return false;
        }
    }
}
