using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlayableVehicles
{
    internal static class VehicleCatalog
    {
        private static GameObject _holder;
        private static readonly Dictionary<VehicleDefinition, GameObject> _vanilla = new Dictionary<VehicleDefinition, GameObject>();
        private static readonly Dictionary<VehicleDefinition, GameObject> _installed = new Dictionary<VehicleDefinition, GameObject>();
        private static float _nextTry;

        public static bool Installed { get; private set; }

        public static void Install(Encyclopedia encyclopedia)
        {
            if (encyclopedia == null) return;
            if (_holder == null)
            {
                _holder = new GameObject("PlayableVehicles.VehiclePrefabs");
                _holder.SetActive(false);
                Object.DontDestroyOnLoad(_holder);
                _holder.hideFlags = HideFlags.HideAndDontSave;
            }

            int replaced = 0;
            if (encyclopedia.vehicles != null)
            {
                foreach (VehicleDefinition definition in encyclopedia.vehicles)
                {
                    if (Process(definition)) replaced++;
                }
            }
            Installed = true;
            if (replaced > 0) ModLog.Info("Vehicle catalog: " + replaced + " vehicle prefabs replaced with the mod's");
            CapabilityCatalog.UpdateReport(encyclopedia);
        }

        private static bool Process(VehicleDefinition definition)
        {
            if (definition == null || definition.unitPrefab == null) return false;
            GameObject vanilla = definition.unitPrefab;
            if (_installed.TryGetValue(definition, out var previous) && previous == vanilla) return false;
            if (vanilla.GetComponent<PvVehicle>() != null) return false;
            GameObject prefab = null;
            try
            {
                prefab = Object.Instantiate(vanilla, _holder.transform);
                prefab.name = vanilla.name;
                var marker = prefab.AddComponent<PvVehicle>();
                marker.Definition = definition;
                var vehicle = prefab.GetComponent<GroundVehicle>();
                if (vehicle != null && prefab.name == "Aryx_MC260_HLT-M")
                {
                    Rearmer rearmer = prefab.GetComponent<Rearmer>();
                    if (rearmer != null && rearmer.attachedUnit == null) rearmer.attachedUnit = vehicle;
                }
                if (vehicle != null && HltTbmPose.Matches(prefab.name) && HltTbmPose.StowCopy(prefab))
                    prefab.AddComponent<HltTbmPose>();
                DriveSpec manual = DriveSpec.Manual(prefab.name);
                if (manual == null && vehicle != null)
                {
                    marker.AutomaticDrive = AutomaticChassis.Detect(definition, vehicle, out marker.DriveReport);
                }
                if (vehicle != null && (manual != null || marker.AutomaticDrive != null))
                {
                    if (manual != null) TuneRecoil(prefab);
                    if (prefab.GetComponent<GroundAiDriver>() == null) prefab.AddComponent<GroundAiDriver>();
                    if (prefab.GetComponent<RemoteVehicleVisuals>() == null) prefab.AddComponent<RemoteVehicleVisuals>();
                }
                _vanilla[definition] = vanilla;
                _installed[definition] = prefab;
                definition.unitPrefab = prefab;
                return true;
            }
            catch (Exception e)
            {
                if (prefab != null) Object.Destroy(prefab);
                ModLog.Error("Vehicle catalog: " + definition.unitName + " kept vanilla: " + e);
                return false;
            }
        }

        public static void Shutdown()
        {
            foreach (var pair in _installed)
            {
                if (pair.Key != null && pair.Key.unitPrefab == pair.Value && _vanilla.TryGetValue(pair.Key, out var original))
                    pair.Key.unitPrefab = original;
            }
            _installed.Clear();
            _vanilla.Clear();
            if (_holder != null) Object.Destroy(_holder);
            _holder = null;
            Installed = false;
            _nextTry = _nextScan = 0f;
        }

        private static float _nextScan;
        public static void Tick()
        {
            Encyclopedia encyclopedia;
            try
            {
                encyclopedia = Encyclopedia.i;
            }
            catch
            {
                return;
            }
            if (encyclopedia == null) return;
            if (!Installed)
            {
                if (Time.unscaledTime < _nextTry) return;
                _nextTry = Time.unscaledTime + 1f;
                Install(encyclopedia);
                return;
            }
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 5f;
            int added = 0;
            if (encyclopedia.vehicles != null)
            {
                foreach (VehicleDefinition definition in encyclopedia.vehicles)
                {
                    if (Process(definition)) added++;
                }
            }
            if (added > 0) ModLog.Info("Vehicle catalog: " + added + " late vehicle prefabs replaced (mod-added vehicles)");
            CapabilityCatalog.UpdateReport(encyclopedia);
        }

        private const float RecoilPerRound = 0.45f;

        private static void TuneRecoil(GameObject prefab)
        {
            if (GameAccess.GunRecoilImpulse == null) return;
            foreach (Gun gun in prefab.GetComponentsInChildren<Gun>(true))
            {
                WeaponInfo info = gun != null ? gun.info : null;
                if (info == null) continue;
                ref float impulse = ref GameAccess.GunRecoilImpulse(gun);
                if (impulse <= 0f) continue;
                float real = RecoilPerRound * Mathf.Max(info.massPerRound, 0f) * info.muzzleVelocity;
                float tuned = real > 0f ? Mathf.Min(impulse, real) : impulse;
                ModLog.Info("Recoil " + prefab.name + " " + info.weaponName + ": " + impulse.ToString("0") + " -> " + tuned.ToString("0")
                    + " N*s (round " + info.massPerRound.ToString("0.###") + " kg, " + info.muzzleVelocity.ToString("0") + " m/s)");
                impulse = tuned;
            }
        }

        public static GameObject VanillaPrefab(VehicleDefinition definition)
        {
            return definition != null && _vanilla.TryGetValue(definition, out GameObject prefab) ? prefab : definition != null ? definition.unitPrefab : null;
        }

        public static bool IsModVehicle(Unit unit)
        {
            return unit != null && unit.GetComponent<PvVehicle>() != null;
        }
    }

    internal sealed class PvVehicle : MonoBehaviour
    {
        private const float WakeImpactSpeed = 1.5f;

        public VehicleDefinition Definition;
        [NonSerialized] internal DriveSpec AutomaticDrive;
        [NonSerialized] internal string DriveReport;

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody == null || collision.rigidbody.isKinematic) return;
            if (collision.relativeVelocity.sqrMagnitude < WakeImpactSpeed * WakeImpactSpeed || !NetBridge.IsServer) return;
            var vehicle = GetComponent<GroundVehicle>();
            if (vehicle == null || vehicle.disabled || !vehicle.NetworknetworkStationary || vehicle.IsSlung()) return;
            if (ControlRegistry.IsControlled(vehicle)) return;
            if (GameAccess.GroundVehicleAnchored != null && GameAccess.GroundVehicleAnchored(vehicle)) return;
            GroundAiDriver ai = GetComponent<GroundAiDriver>();
            if (ai != null && ai.Wake()) return;
            GameAccess.GroundVehicleResetStationary(vehicle) = true;
            vehicle.NetworknetworkStationary = false;
        }
    }
}
