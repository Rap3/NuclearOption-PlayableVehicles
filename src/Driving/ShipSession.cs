using System;
using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipSession
    {
        public static bool IsActive { get; private set; }
        public static Ship Ship { get; private set; }

        public static bool IsClientDriver => IsActive && _mode == ShipDriver.DriveMode.ClientDriver;

        private static ShipDriver _driver;
        private static ShipDriver.DriveMode _mode;
        private static ShipAI[] _ai;
        private static VehicleCamera _camera;
        private static ShipHud _hud;

        public static VehicleCamera Camera => _camera;
        public static ShipWeapons Weapons => _driver != null ? _driver.Weapons : null;
        public static ShipThrottle Throttle => _driver != null ? _driver.Throttle : null;
        public static ShipHelm Helm => _driver != null ? _driver.Helm : default;
        public static ShipCourse Course => _driver != null ? _driver.Course : default;
        private static bool _autopilot;
        private static Aircraft _previousAircraft;
        private static bool _wasInCockpit;
        private static RigidbodyInterpolation _origInterpolation;

        private const float ReturnToSpawnDelay = 2f;
        private static float _returnToSpawnAt = -1f;

        private static readonly ErrorThrottle CameraErrors = new ErrorThrottle("ShipSession camera");
        private static readonly ErrorThrottle HudErrors = new ErrorThrottle("ShipSession HUD");

        public static bool CanDrive(Ship ship)
        {
            return ship != null && !ship.disabled && ship.rb != null;
        }

        public static bool Enter(Ship ship, ShipDriver.DriveMode mode = ShipDriver.DriveMode.Local)
        {
            if (!CanDrive(ship))
            {
                ModLog.Notify("This ship cannot be driven");
                return false;
            }
            if (mode == ShipDriver.DriveMode.Local)
            {
                if (!GameManager.GetLocalPlayer(out Player localPlayer) || !VehicleAccess.CanDriveShip(localPlayer, ship, true))
                {
                    ModLog.Notify(VehicleAccess.DeniedText);
                    return false;
                }
                if (ControlRegistry.IsControlled(ship) || KillCredit.TryGetActiveDriver(ship, out _))
                {
                    ModLog.Notify(ship.unitName + " is already controlled");
                    return false;
                }
            }
            if (IsActive) Exit("Switching ship");
            if (BuildingSession.IsActive) BuildingSession.Exit("Switching to ship");
            if (VehicleSession.IsActive) VehicleSession.Toggle();
            try { return EnterSteps(ship, mode); }
            catch (Exception e)
            {
                ModLog.Error("Ship enter failed, rolling back: " + e);
                Exit("Ship entry failed", false);
                return false;
            }
        }

        private static bool EnterSteps(Ship ship, ShipDriver.DriveMode mode)
        {
            _mode = mode;
            Ship = ship;
            IsActive = true;
            _returnToSpawnAt = -1f;
            if (ship.rb != null) _origInterpolation = ship.rb.interpolation;

            _ai = ShipAiControl.Suspend(ship);

            _driver = ship.gameObject.AddComponent<ShipDriver>();
            _driver.Init(ship, mode);
            if (mode == ShipDriver.DriveMode.ClientDriver) _driver.Weapons.SetClientDriver(true);

            ControlRegistry.Add(ship);
            if (GameManager.GetLocalPlayer(out Player player)) KillCredit.Begin(ship, player);

            _previousAircraft = GameManager.GetLocalAircraft(out Aircraft plane) && plane != null && !plane.disabled && !plane.HasEjected()
                ? plane
                : null;
            _autopilot = _previousAircraft != null;
            if (_previousAircraft != null) AircraftAutopilot.Engage(_previousAircraft);

            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            _wasInCockpit = csm != null && csm.currentState == csm.cockpitState && _previousAircraft != null;
            if (csm != null) csm.SetFollowingUnit(ship);

            _camera = new VehicleCamera();
            _hud = new ShipHud();
            _hud.Show(ship, _camera);
            _camera.Attach(ship);

            if (ship.rb != null)
            {
                if (!ship.rb.isKinematic) ship.rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null) map.Minimize();

            HudOverrides.Apply();

            _camera.UpdateCamera();
            EnsureMinimap();
            if (ship.weaponStations != null && ship.weaponStations.Count > 0)
            {
                int firstTurret = -1;
                for (int i = 0; i < ship.weaponStations.Count; i++)
                {
                    WeaponStation ws = ship.weaponStations[i];
                    if (ws != null && ws.Turrets != null && ws.Turrets.Count > 0)
                    {
                        firstTurret = i;
                        break;
                    }
                }
                _driver.Weapons.Select(ship, firstTurret >= 0 ? firstTurret : 0);
            }
            ModLog.Notify(ship.unitName + ": helm");
            return true;
        }

        public static void EnterAsClient(Ship ship)
        {
            Enter(ship, ShipDriver.DriveMode.ClientDriver);
        }

        public static void EndFromHost(string message)
        {
            Exit(message, true, false);
        }

        public static Ship FindSelectedShip()
        {
            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            if (csm != null && csm.followingUnit is Ship followed && CanDrive(followed)) return followed;

            CombatHUD combatHud = SceneSingleton<CombatHUD>.i;
            List<Unit> targets = combatHud != null ? combatHud.GetTargetList() : null;
            if (targets != null)
            {
                for (int i = targets.Count - 1; i >= 0; i--)
                {
                    if (targets[i] is Ship target && CanDrive(target)) return target;
                }
            }

            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null && map.selectedIcons != null)
            {
                foreach (MapIcon icon in map.selectedIcons)
                {
                    if (icon is UnitMapIcon unitIcon && unitIcon.unit is Ship mapped && CanDrive(mapped)) return mapped;
                }
            }
            return null;
        }

        public static void TryEnterSelected() => TryEnter(FindSelectedShip());

        internal static void TryEnter(Ship ship)
        {
            if (!ModConfig.Enabled.Value)
            {
                ModLog.Notify("Vehicles are disabled on this server");
                return;
            }
            if (!CanDrive(ship))
            {
                ModLog.Notify("No ship selected! Select one on the map (M), with Target Select or with the camera.");
                return;
            }
            if (!GameManager.GetLocalHQ(out FactionHQ hq) || hq == null)
            {
                if (!VehicleAccess.AllowSpectatorNeutral || ship.NetworkHQ != null)
                {
                    ModLog.Notify("Join a faction to drive vehicles (you are spectating)");
                    return;
                }
            }
            if (hq != null && ship.NetworkHQ != hq)
            {
                ModLog.Notify("This ship belongs to another faction");
                return;
            }
            if (ControlRegistry.IsControlled(ship) || KillCredit.TryGetActiveDriver(ship, out _))
            {
                string driverName = KillCredit.TryGetActiveDriver(ship, out Player busyBy) ? KillCredit.DisplayName(busyBy) : "another player";
                ModLog.Notify(ship.unitName + " is already controlled by " + driverName);
                return;
            }
            if (NetBridge.IsClientOnly)
            {
                ShipClientLink.RequestEnter(ship);
                return;
            }
            Enter(ship);
        }

        public static void Exit(string reason)
        {
            Exit(reason, false);
        }

        public static void Exit(string reason, bool lost, bool notifyHost = false)
        {
            if (!IsActive) return;
            bool wasClientDriver = _mode == ShipDriver.DriveMode.ClientDriver;
            IsActive = false;
            Plugin.Cleanup("Ship projectile camera", ProjectileCam.Stop);

            Ship lostShip = Ship;
            if (lostShip != null)
            {
                ControlRegistry.Remove(lostShip);
                Plugin.Cleanup("Ship credit", () => KillCredit.End(lostShip));
            }
            ReleaseDriver();
            Ship = null;

            if (lostShip != null)
            {
                ShipInputs inputs = lostShip.GetInputs();
                if (inputs != null)
                {
                    inputs.throttle = 0f;
                    inputs.steering = 0f;
                }
                if (lostShip.rb != null && !lostShip.rb.isKinematic) lostShip.rb.interpolation = _origInterpolation;
            }
            ShipAiControl.Restore(ref _ai);

            if (_hud != null)
            {
                Plugin.Cleanup("Ship HUD", _hud.Hide);
                _hud = null;
            }
            Plugin.Cleanup("Ship HUD restore", HudOverrides.Restore);
            if (_camera != null)
            {
                Plugin.Cleanup("Ship camera", _camera.Detach);
                _camera = null;
            }
            if (_autopilot)
            {
                _autopilot = false;
                Plugin.Cleanup("Ship autopilot", AircraftAutopilot.Disengage);
            }

            CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
            if (csm != null && _previousAircraft != null && !_previousAircraft.disabled && !_previousAircraft.HasEjected())
            {
                csm.SetFollowingUnit(_previousAircraft);
                if (_wasInCockpit) csm.SwitchState(csm.cockpitState);
            }
            _previousAircraft = null;
            _wasInCockpit = false;

            if (!HasLivingAircraft())
            {
                _returnToSpawnAt = Time.unscaledTime + (lost ? ReturnToSpawnDelay : 0f);
            }

            if (wasClientDriver && notifyHost && lostShip != null) ShipClientLink.SendExit(lostShip);

            if (!string.IsNullOrEmpty(reason)) ModLog.Info("ShipSession exit: " + reason);
        }

        private static bool HasLivingAircraft()
        {
            return GameManager.GetLocalAircraft(out Aircraft aircraft) && aircraft != null && !aircraft.disabled && !aircraft.HasEjected();
        }

        private static void ReleaseDriver()
        {
            ShipDriver driver = _driver;
            _driver = null;
            if (driver == null) return;
            driver.enabled = false;
            Plugin.Cleanup("Ship weapons", driver.Weapons.Release);
            Plugin.Cleanup("Ship throttle", driver.Throttle.Reset);
            UnityEngine.Object.Destroy(driver);
        }

        public static void Reset()
        {
            if (IsActive)
            {
                Plugin.Cleanup("Ship projectile camera", ProjectileCam.Stop);
                Ship lost = Ship;
                if (lost != null)
                {
                    ControlRegistry.Remove(lost);
                    Plugin.Cleanup("Ship credit", () => KillCredit.End(lost));
                }
                ReleaseDriver();
                if (_hud != null)
                {
                    Plugin.Cleanup("Ship HUD", _hud.Hide);
                    _hud = null;
                }
                if (_camera != null)
                {
                    Plugin.Cleanup("Ship camera", _camera.Detach);
                    _camera = null;
                }
                if (_autopilot)
                {
                    _autopilot = false;
                    Plugin.Cleanup("Ship autopilot", AircraftAutopilot.Disengage);
                }
            }
            Ship = null;
            ShipAiControl.Restore(ref _ai);
            IsActive = false;
            _mode = ShipDriver.DriveMode.Local;
            _returnToSpawnAt = -1f;
            _previousAircraft = null;
            _wasInCockpit = false;
        }

        public static void Tick()
        {
            if (_returnToSpawnAt >= 0f && Time.unscaledTime >= _returnToSpawnAt)
            {
                _returnToSpawnAt = -1f;
                DynamicMap map = SceneSingleton<DynamicMap>.i;
                if (!IsActive && !HasLivingAircraft() && !DynamicMap.mapMaximized && map != null
                    && GameManager.gameState.IsSingleOrMultiplayer())
                {
                    map.Maximize();
                }
            }

            if (!IsActive) return;
            if (GameManager.GetLocalAircraft(out Aircraft aircraft) && aircraft != null
                && aircraft != _previousAircraft && !aircraft.disabled && !aircraft.HasEjected())
            {
                Exit("Aircraft spawned", false, true);
                return;
            }
            if (!CanDrive(Ship))
            {
                Exit("Ship lost", true);
                return;
            }
            _driver.Weapons.Tick(Ship);
            if (InputGate.GameplayInputAllowed && InputGate.KeyDown(ModConfig.ShipDamageControlKey.Value))
            {
                ShipDamageControl.CycleMode();
            }
            VehicleRadialMenu.Tick();
        }

        private static void EnsureMinimap()
        {
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map == null || DynamicMap.mapMaximized || !map.gameObject.activeSelf || Ship == null) return;
            if (map.mapImage == null || map.mapBackground == null) return;

            float factor = map.mapDisplayFactor;
            Vector3 shipPos = Ship.transform.position.ToGlobalPosition().AsVector3() * factor;
            Transform image = map.mapImage.transform;
            image.eulerAngles = Vector3.zero;
            image.localPosition = (image.right * -shipPos.x + image.up * -shipPos.z)
                * image.localScale.x * map.mapBackground.transform.localScale.x;

            if (map.viewIndicator != null)
            {
                Transform view = map.viewIndicator.transform;
                view.localPosition = new Vector3(shipPos.x, shipPos.z, 0f);
                CameraStateManager csm = SceneSingleton<CameraStateManager>.i;
                float cameraYaw = csm != null ? csm.transform.eulerAngles.y : Ship.transform.eulerAngles.y;
                view.eulerAngles = new Vector3(0f, 0f, image.eulerAngles.z - cameraYaw);
            }
        }

        public static void UpdateCamera()
        {
            if (!IsActive || _camera == null || CameraStateManager.cameraMode == CameraMode.selection) return;
            try
            {
                _camera.UpdateCamera();
            }
            catch (Exception e)
            {
                CameraErrors.Report(e);
            }
            EnsureMinimap();
            if (!GameplayUI.GameIsPaused) HudOverrides.Tick();
            try
            {
                _hud?.Refresh(Ship, _camera);
            }
            catch (Exception e)
            {
                HudErrors.Report(e);
            }
        }
    }
}
