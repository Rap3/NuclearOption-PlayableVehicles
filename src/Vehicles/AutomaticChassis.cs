using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class AutomaticChassis
    {
        internal static DriveSpec Detect(VehicleDefinition definition, GroundVehicle vehicle, out string report)
        {
            report = "game drive (mobility or drive data unavailable)";
            try
            {
                if (GameAccess.GroundVehicleMobile == null || !GameAccess.GroundVehicleMobile(vehicle)
                    || GameAccess.GroundVehicleTracks == null || GameAccess.GroundVehicleTopSpeedOnroad == null
                    || GameAccess.GroundVehicleAcceleration == null) return null;
                float mass = definition.mass;
                float speed = GameAccess.GroundVehicleTopSpeedOnroad(vehicle);
                float accel = GameAccess.GroundVehicleAcceleration(vehicle);
                if (!InRange(mass, 1f, 1e7f) || !InRange(speed, 0.1f, 500f) || !InRange(accel, 0.001f, 100f))
                    return null;

                Transform root = vehicle.transform;
                if ((root.lossyScale - Vector3.one).sqrMagnitude > 0.0001f)
                {
                    report = "game drive (scaled chassis root)";
                    return null;
                }
                Renderer tracks = GameAccess.GroundVehicleTracks(vehicle);
                DriveSpec spec;
                if (tracks != null)
                {
                    report = "game drive (cannot measure both tracks)";
                    if (!tracks.transform.IsChildOf(root)) return null;
                    var skin = tracks as SkinnedMeshRenderer;
                    Mesh mesh = tracks.GetComponent<MeshFilter>()?.sharedMesh;
                    if (skin == null && mesh == null) return null;
                    Bounds b = LocalBounds(root, tracks.transform, skin != null ? skin.localBounds : mesh.bounds);
                    spec = Tracks(b);
                    if (!(spec is TankSpec tank)) return null;
                    report = $"tracked (automatic, {tank.TrackLength:0.##} m track, {tank.RoadWheels} estimated road wheels per side)";
                }
                else
                {
                    report = "game drive (incomplete or asymmetric wheel geometry)";
                    GameObject[] wheels = GameAccess.GroundVehicleWheels?.Invoke(vehicle);
                    if (wheels == null || wheels.Length < 2) return null;
                    var parts = new List<Bounds>();
                    foreach (GameObject wheel in wheels)
                    {
                        if (wheel == null || wheel.transform == root || !wheel.transform.IsChildOf(root)) return null;
                        int before = parts.Count;
                        foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (filter.sharedMesh != null)
                                parts.Add(LocalBounds(root, filter.transform, filter.sharedMesh.bounds));
                        }
                        if (parts.Count == before) return null;
                    }
                    var wheeled = Wheels(parts);
                    if (wheeled == null) return null;
                    spec = wheeled;
                    report = $"wheeled (automatic, {wheeled.AxleZ.Length} axles, {wheeled.WheelRadius:0.##} m wheel radius)";
                }

                spec.Prefab = root.name;
                if (spec is WheeledSpec hlt && ApplyHltProfile(hlt))
                {
                    report = "wheeled (HLT 8x8, measured geometry, two steering axles)";
                    return hlt;
                }
                spec.Prototype = "Automatic chassis";
                spec.Mass = mass;
                spec.TopKmh = speed;
                spec.ReverseKmh = Mathf.Min(speed * 0.3f, 25f);
                spec.PowerKw = mass * Mathf.Clamp(accel * speed / 7.2f, 4f, 45f) / 1000f;
                spec.IdleRpm = 750f;
                spec.MaxRpm = 2600f;
                spec.Gears = new[] { 4.5f, 2.7f, 1.65f, 1.0f, 0.75f };
                return spec;
            }
            catch (Exception error)
            {
                report = "game drive (chassis inspection failed: " + error.GetType().Name + ")";
                return null;
            }
        }

        public static bool ApplyHltProfile(WheeledSpec spec)
        {
            if (spec.Prefab != "HLT-E" && spec.Prefab != "HLT-TBM" && spec.Prefab != "HLT-TBM-N") return false;
            WheeledSpec family = WheeledSpec.ByPrefab["HLT-L"];
            if (spec.AxleZ.Length != 4 || !InRange(spec.WheelRadius, 0.62f, 0.72f)) return false;
            for (int i = 0; i < 4; i++)
                if (Mathf.Abs(spec.AxleZ[i] - family.AxleZ[i]) > 0.35f) return false;
            spec.Prototype = family.Prototype;
            spec.PowerKw = family.PowerKw;
            spec.IdleRpm = family.IdleRpm;
            spec.MaxRpm = family.MaxRpm;
            spec.Gears = (float[])family.Gears.Clone();
            spec.TopKmh = family.TopKmh;
            spec.ReverseKmh = family.ReverseKmh;
            spec.CenterOfMassY = spec.WheelBottomY + (family.CenterOfMassY - family.WheelBottomY);
            spec.SteeredAxles = family.SteeredAxles;
            spec.MaxSteerDeg = family.MaxSteerDeg;
            return true;
        }

        private static bool InRange(float value, float min, float max) => value >= min && value <= max;

        private static Bounds LocalBounds(Transform root, Transform part, Bounds bounds)
        {
            Matrix4x4 toRoot = root.worldToLocalMatrix * part.localToWorldMatrix;
            var result = new Bounds(toRoot.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                result.Encapsulate(toRoot.MultiplyPoint3x4(corner));
            }
            return result;
        }

        private static bool Centered(Bounds b) =>
            InRange(b.extents.x, 0.2f, 12f) && Mathf.Abs(b.center.x) <= 0.15f * b.extents.x;

        internal static TankSpec Tracks(Bounds b)
        {
            float length = b.size.z;
            if (!Centered(b) || !InRange(length, 1f, 35f) || !InRange(b.size.y, 0.2f, length * 0.55f)
                || !InRange(b.min.y, -20f, 10f) || Mathf.Abs(b.center.z) >= length * 0.45f) return null;
            float radius = Mathf.Clamp(b.size.y * 0.32f, 0.12f, length * 0.1f + 0.02f);
            return new TankSpec
            {
                TrackX = b.extents.x * 0.82f, TrackZ = b.center.z, TrackLength = length, TrackBottomY = b.min.y,
                WheelRadius = radius, RoadInset = radius * 1.5f, EndWheelRaise = radius * 0.55f,
                RoadWheels = Mathf.Clamp(Mathf.RoundToInt(length / (2.5f * radius)) - 1, 3, 12),
                CenterOfMassY = b.min.y + b.extents.x * 0.65f
            };
        }

        internal static WheeledSpec Wheels(List<Bounds> parts)
        {
            parts.Sort((a, b) => b.center.z.CompareTo(a.center.z));
            var rows = new List<Bounds>();
            foreach (Bounds part in parts)
            {
                if (!InRange(part.center.z, -35f, 35f) || !InRange(part.size.y, 0.01f, 6f)) return null;
                int i = rows.Count - 1;
                if (i >= 0 && Mathf.Abs(rows[i].center.z - part.center.z) < Mathf.Min(rows[i].size.y, part.size.y) * 0.25f)
                {
                    Bounds row = rows[i];
                    row.Encapsulate(part);
                    rows[i] = row;
                }
                else rows.Add(part);
            }
            if (rows.Count < 2 || rows.Count > 12 || rows[0].center.z <= 0 || rows[rows.Count - 1].center.z >= 0)
                return null;
            var z = new float[rows.Count];
            float half = 0f, radius = 0f, bottom = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                Bounds b = rows[i];
                float r = b.extents.y;
                if (!Centered(b) || !InRange(r, 0.15f, 3f) || !InRange(b.extents.z, 0.7f * r, 1.35f * r)
                    || !InRange(b.min.y, -20f, 10f) || b.extents.x < r
                    || Mathf.Abs(b.min.y - rows[0].min.y) > r * 0.35f
                    || Mathf.Abs(b.extents.x - rows[0].extents.x) > b.extents.x * 0.25f
                    || (i > 0 && z[i - 1] - b.center.z < 1.5f * r)) return null;
                z[i] = b.center.z;
                half += b.extents.x - r * 0.25f;
                radius += r;
                bottom += b.min.y;
            }
            half /= rows.Count;
            bottom /= rows.Count;
            return new WheeledSpec
            {
                AxleZ = z, TrackHalf = half, WheelRadius = radius / rows.Count, WheelBottomY = bottom,
                CenterOfMassY = bottom + half * 0.8f
            };
        }
    }
}
