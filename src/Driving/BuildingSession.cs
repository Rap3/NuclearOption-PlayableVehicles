using System;
using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class BuildingDriver : MonoBehaviour
    {
        public enum DriveMode { Local, ClientDriver, ServerForClient }

        public Building Building { get; private set; }
        public DriveMode Mode { get; private set; }
        public BuildingWeapons Weapons { get; } = new BuildingWeapons();

        public void Init(Building building, DriveMode mode)
        {
            Building = building;
            Mode = mode;
            Weapons.NetworkInput = new NetworkFireInput();
            Weapons.SetClientDriver(mode == DriveMode.ClientDriver);
            Weapons.SetRemote(mode == DriveMode.ServerForClient);
            if (building != null && building.weaponStations != null && building.weaponStations.Count > 0)
            {
                Weapons.Select(building, 0);
            }
        }

        private void FixedUpdate()
        {
            if (Building == null || Building.disabled) return;
            Weapons.FixedAim(Building);
        }

        private void Update()
        {
            if (Building == null || Building.disabled) return;
            if (Mode == DriveMode.ServerForClient)
            {
                Weapons.TickRemote(Building);
                return;
            }
            Weapons.TickLocal(Building, BuildingSession.Camera);
            if (Mode == DriveMode.ClientDriver) BuildingClientLink.SendInput(Building, this);
        }

        public void ApplyRemoteInput(PvBuildingInput input)
        {
            if (Mode != DriveMode.ServerForClient || Building == null) return;
            Vector3 aimPoint = new GlobalPosition(input.AimX, input.AimY, input.AimZ).ToLocalPosition();
            Vector3 aimDir = new Vector3(input.AimDirX, input.AimDirY, input.AimDirZ);
            if (aimDir.sqrMagnitude < 1e-4f) aimDir = Building.transform.forward;
            else aimDir.Normalize();
            Unit lockTarget = null;
            if (input.LockId != 0 && UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = input.LockId }), out Unit unit))
            {
                lockTarget = unit;
            }
            int station = input.Station == 255 ? -1 : input.Station;
            Weapons.ApplyRemoteInput(Building, station, lockTarget, aimPoint, aimDir, input.Fire, input.FirePresses, input.RecentPresses, input.TurretMode);
        }

        public static BuildingWeapons WeaponsFor(Unit unit)
        {
            if (!(unit is Building b)) return null;
            BuildingDriver d = b.GetComponent<BuildingDriver>();
            return d != null ? d.Weapons : null;
        }

        public static BuildingWeapons WeaponsForStation(WeaponStation station)
        {
            if (station == null) return null;
            foreach (BuildingDriver d in BuildingSession.ActiveDrivers)
            {
                if (d != null && d.Building != null && d.Building.weaponStations != null
                    && d.Building.weaponStations.Contains(station))
                {
                    return d.Weapons;
                }
            }
            return null;
        }
    }

    internal static class BuildingSession
    {
        public static bool IsActive { get; private set; }
        public static Building Building { get; private set; }
        public static bool IsClientDriver => IsActive && _mode == BuildingDriver.DriveMode.ClientDriver;
        public static VehicleCamera Camera => _camera;
        public static BuildingWeapons Weapons => _driver != null ? _driver.Weapons : null;

        internal static readonly List<BuildingDriver> ActiveDrivers = new List<BuildingDriver>();

        private static BuildingDriver _driver;
        private static BuildingDriver.DriveMode _mode;
        private static VehicleCamera _camera;
        private static BuildingHud _hud;
        private static Aircraft _previousAircraft;
        private static bool _autopilot;
        private static bool _wasInCockpit;

        private static readonly ErrorThrottle CameraErrors = new ErrorThrottle("BuildingSession camera");
        private static readonly ErrorThrottle HudErrors = new ErrorThrottle("BuildingSession HUD");

        public static bool CanControl(Unit unit)
        {
            if (!VehicleAccess.AllowStaticEmplacements) return false;
            if (!(unit is Building b) || b.disabled) return false;
            if (b.weaponStations == null || b.weaponStations.Count == 0) return false;
            for (int i = 0; i < b.weaponStations.Count; i++)
            {
                WeaponStation st = b.weaponStations[i];
                if (st != null && st.WeaponInfo != null && st.Turrets != null && st.Turrets.Count > 0) return true;
            }
            return false;
        }

        public static BuildingWeapons WeaponsFor(Unit unit) => BuildingDriver.WeaponsFor(unit);

        public static bool AllowsStation(WeaponStation station)
        {
            if (station == null) return true;
            for (int i = 0; i < ActiveDrivers.Count; i++)
            {
                BuildingDriver d = ActiveDrivers[i];
                if (d != null && d.Building != null && d.Building.weaponStations != null
                    && d.Building.weaponStations.Contains(station))
                {
                    return d.Weapons.AllowsStation(d.Building, station);
                }
            }
            return true;
        }

        public static Building FindSelectedBuilding()
        {
            if (!GameManager.GetLocalHQ(out FactionHQ localHq) || localHq == null) return null;

            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            if (csm != null && csm.followingUnit is Building followed && CanControl(followed) && followed.NetworkHQ == localHq)
                return followed;

            CombatHUD combatHud = SceneSingleton<CombatHUD>.i;
            List<Unit> targets = combatHud != null ? combatHud.GetTargetList() : null;
            if (targets != null)
            {
                for (int i = targets.Count - 1; i >= 0; i--)
                {
                    if (targets[i] is Building t && CanControl(t) && t.NetworkHQ == localHq) return t;
                }
            }

            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null && map.selectedIcons != null)
            {
                foreach (MapIcon icon in map.selectedIcons)
                {
                    if (icon is UnitMapIcon ui && ui.unit is Building mapped && CanControl(mapped) && mapped.NetworkHQ == localHq)
                        return mapped;
                }
            }
            return null;
        }

        public static void TryEnterSelected()
        {
            Building target = FindSelectedBuilding();
            if (target != null) TryEnter(target);
        }

        public static void TryEnter(Building building)
        {
            if (!ModConfig.Enabled.Value || !CanControl(building)) return;
            if (ControlRegistry.IsControlled(building) || KillCredit.TryGetActiveDriver(building, out _))
            {
                string driver = KillCredit.TryGetActiveDriver(building, out Player busyBy) ? KillCredit.DisplayName(busyBy) : "another player";
                ModLog.Notify(building.unitName + " is already manned by " + driver);
                return;
            }
            if (NetBridge.IsClientOnly)
            {
                BuildingClientLink.RequestEnter(building);
                return;
            }
            Enter(building, BuildingDriver.DriveMode.Local);
        }

        public static bool Enter(Building building, BuildingDriver.DriveMode mode = BuildingDriver.DriveMode.Local)
        {
            if (!CanControl(building)) return false;
            if (IsActive) Exit("Switching emplacement");
            if (ShipSession.IsActive) ShipSession.Exit("Switching to emplacement");
            if (VehicleSession.IsActive) VehicleSession.Toggle();

            try { return EnterSteps(building, mode); }
            catch (Exception e)
            {
                ModLog.Error("Emplacement enter failed, rolling back: " + e);
                Cleanup("Could not take control of emplacement", true);
                return false;
            }
        }

        private static bool EnterSteps(Building building, BuildingDriver.DriveMode mode)
        {
            Building = building;
            _mode = mode;
            _driver = building.gameObject.AddComponent<BuildingDriver>();
            _driver.Init(building, mode);
            ActiveDrivers.Add(_driver);

            ControlRegistry.Add(building);
            if (GameManager.GetLocalPlayer(out Player player)) KillCredit.Begin(building, player);

            _previousAircraft = GameManager.GetLocalAircraft(out Aircraft plane) && plane != null && !plane.disabled && !plane.HasEjected()
                ? plane
                : null;
            _autopilot = _previousAircraft != null;
            if (_previousAircraft != null) AircraftAutopilot.Engage(_previousAircraft);

            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            _wasInCockpit = csm != null && csm.currentState == csm.cockpitState && _previousAircraft != null;
            if (csm != null) csm.SetFollowingUnit(building);

            IsActive = true;

            _camera = new VehicleCamera();
            _hud = new BuildingHud();
            _hud.Show(building, _camera);
            _camera.Attach(building);

            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null) map.Minimize();
            HudOverrides.Apply();
            EnsureMinimap();

            ModLog.Info("[BUILDING] " + building.unitName + ": manned");
            return true;
        }

        public static void Exit(string reason)
        {
            if (!IsActive) return;
            if (_mode == BuildingDriver.DriveMode.ClientDriver && Building != null)
            {
                BuildingClientLink.SendExit(Building.persistentID.Id);
            }
            Cleanup(reason, true);
        }

        public static void EndFromHost(string reason)
        {
            if (!IsActive) return;
            Cleanup(reason, true);
        }

        public static void Reset()
        {
            if (IsActive) Cleanup("Mission reset", false);
            ActiveDrivers.Clear();
        }

        public static void Tick()
        {
            if (!IsActive) return;
            if (Building == null || Building.disabled)
            {
                Exit("Emplacement destroyed");
                return;
            }
            VehicleRadialMenu.Tick();
        }

        private static void EnsureMinimap()
        {
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map == null || DynamicMap.mapMaximized || !map.gameObject.activeSelf || Building == null) return;
            if (map.mapImage == null || map.mapBackground == null) return;

            float factor = map.mapDisplayFactor;
            Vector3 pos = Building.transform.position.ToGlobalPosition().AsVector3() * factor;
            Transform image = map.mapImage.transform;
            image.eulerAngles = Vector3.zero;
            image.localPosition = (image.right * -pos.x + image.up * -pos.z)
                * image.localScale.x * map.mapBackground.transform.localScale.x;

            if (map.viewIndicator != null)
            {
                Transform view = map.viewIndicator.transform;
                view.localPosition = new Vector3(pos.x, pos.z, 0f);
                CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
                float cameraYaw = csm != null ? csm.transform.eulerAngles.y : Building.transform.eulerAngles.y;
                view.eulerAngles = new Vector3(0f, 0f, image.eulerAngles.z - cameraYaw);
            }
        }

        public static void UpdateCamera()
        {
            if (!IsActive) return;
            try
            {
                _camera?.UpdateCamera();
            }
            catch (Exception e)
            {
                CameraErrors.Report(e);
            }
            EnsureMinimap();
            if (!GameplayUI.GameIsPaused) HudOverrides.Tick();
            try
            {
                _hud?.Tick();
            }
            catch (Exception e)
            {
                HudErrors.Report(e);
            }
        }

        private static void Cleanup(string reason, bool restoreScene)
        {
            Building b = Building;
            IsActive = false;
            Building = null;
            Plugin.Cleanup("Emplacement projectile camera", ProjectileCam.Stop);

            if (_driver != null)
            {
                ActiveDrivers.Remove(_driver);
                _driver.enabled = false;
                Plugin.Cleanup("Emplacement weapons", _driver.Weapons.Release);
                UnityEngine.Object.Destroy(_driver);
                _driver = null;
            }
            ControlRegistry.Remove(b);
            Plugin.Cleanup("Emplacement credit", () => KillCredit.End(b));
            if (_autopilot)
            {
                Plugin.Cleanup("Emplacement autopilot", AircraftAutopilot.Disengage);
                _autopilot = false;
            }
            if (_camera != null)
            {
                Plugin.Cleanup("Emplacement camera", _camera.Detach);
                _camera = null;
            }
            if (_hud != null)
            {
                Plugin.Cleanup("Emplacement HUD", _hud.Hide);
                _hud = null;
            }
            if (restoreScene)
            {
                Plugin.Cleanup("Emplacement HUD restore", HudOverrides.Restore);
                CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
                if (csm != null)
                {
                    if (_previousAircraft != null && !_previousAircraft.disabled && !_previousAircraft.HasEjected())
                    {
                        csm.SetFollowingUnit(_previousAircraft);
                        if (_wasInCockpit) csm.SwitchState(csm.cockpitState);
                    }
                    else
                    {
                        csm.SetFollowingUnit(null);
                    }
                }
            }
            _previousAircraft = null;
            _wasInCockpit = false;
            if (!string.IsNullOrEmpty(reason)) ModLog.Notify(reason);
        }
    }
}
