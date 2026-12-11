using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class ShipDriver : MonoBehaviour
    {
        public enum DriveMode
        {
            Local,
            ClientDriver,
            ServerForClient,
        }

        private const float MaxRemoteAimDistance = 60000f;

        public Ship Ship;
        public ShipThrottle Throttle = new ShipThrottle();
        public ShipWeapons Weapons = new ShipWeapons();

        public DriveMode Mode { get; private set; }
        public float Steering { get; private set; }

        private float _targetHeading;
        private bool _hasTargetHeading;
        private bool _wasManualSteer;

        public void Init(Ship ship, DriveMode mode)
        {
            Ship = ship;
            Mode = mode;
            Steering = 0f;
            Weapons.NetworkInput = new NetworkFireInput();
            _hasTargetHeading = ship != null;
            if (ship != null) _targetHeading = ship.transform.eulerAngles.y;
            _wasManualSteer = false;
            Throttle.Enter(ship);
        }

        private void FixedUpdate()
        {
            if (Ship == null) return;
            ShipInputs inputs = Ship.GetInputs();
            if (inputs == null) return;

            float steerLimit = Mathf.Clamp01(Ship.AllowedSteerRate);
            if (Mode == DriveMode.ServerForClient)
            {
                inputs.throttle = Throttle.Value;
                inputs.steering = Weapons.NetworkInput.Fresh(Time.unscaledTime) ? Steering * steerLimit : 0f;
                return;
            }

            bool allowed = InputGate.GameplayInputAllowed && !Ship.disabled;
            inputs.throttle = allowed ? Throttle.Step(Ship, Time.fixedDeltaTime) : Throttle.Value;
            float manual = allowed ? ReadSteering() : 0f;
            Steering = Mathf.Abs(manual) > 0.01f ? ApplyManualSteering(manual) : HoldHeading();
            inputs.steering = Steering * steerLimit;
        }

        private float ApplyManualSteering(float manual)
        {
            _wasManualSteer = true;
            _targetHeading = Ship.transform.eulerAngles.y;
            _hasTargetHeading = true;
            return manual;
        }

        private float HoldHeading()
        {
            if (Ship.disabled || (Ship.speed < 0.5f && Mathf.Abs(Throttle.Value) < 0.02f))
            {
                _targetHeading = Ship.transform.eulerAngles.y;
                _hasTargetHeading = true;
                _wasManualSteer = false;
                return 0f;
            }

            float currentHeading = Ship.transform.eulerAngles.y;
            float yawRateDeg = Ship.rb != null ? Ship.rb.angularVelocity.y * Mathf.Rad2Deg : 0f;
            if (_wasManualSteer || !_hasTargetHeading)
            {
                _targetHeading = currentHeading + yawRateDeg * 0.25f;
                _hasTargetHeading = true;
                _wasManualSteer = false;
            }

            float error = Mathf.DeltaAngle(currentHeading, _targetHeading);
            if (Mathf.Abs(error) < 0.25f && Mathf.Abs(yawRateDeg) < 0.15f) return 0f;
            return Mathf.Clamp(-error * 0.06f + yawRateDeg * 0.08f, -1f, 1f);
        }

        private void Update()
        {
            if (Ship == null || Ship.disabled) return;
            if (Mode == DriveMode.ServerForClient)
            {
                Weapons.Tick(Ship);
                return;
            }
            if (Mode == DriveMode.ClientDriver) ShipClientLink.SendInput(Ship, this);
        }

        private float ReadSteering()
        {
            return Mathf.Clamp(InputGate.KeyAxis(ModConfig.LeftKey.Value, ModConfig.RightKey.Value)
                - InputGate.JoystickAxis(GameActions.MoveLateral, ModConfig.StickDeadZone.Value), -1f, 1f);
        }

        internal void ApplyRemoteInput(PvShipInput input)
        {
            if (Mode != DriveMode.ServerForClient || Ship == null) return;
            if (!IsFinite(input)) return;

            Throttle.Value = Mathf.Clamp(input.Throttle, -1f, 1f);
            Steering = Mathf.Clamp(input.Steer, -1f, 1f);

            Vector3 aimPoint = new GlobalPosition(input.AimX, input.AimY, input.AimZ).ToLocalPosition();
            Vector3 body = Ship.transform.position;
            Vector3 aimOffset = aimPoint - body;
            if (aimOffset.sqrMagnitude > MaxRemoteAimDistance * MaxRemoteAimDistance)
            {
                aimPoint = body + aimOffset.normalized * MaxRemoteAimDistance;
            }

            Unit lockTarget = null;
            if (input.LockId != 0 && UnitRegistry.TryGetUnit(new PersistentID?(new PersistentID { Id = input.LockId }), out Unit unit))
            {
                lockTarget = unit;
            }

            Vector3 aimDir = new Vector3(input.AimDirX, input.AimDirY, input.AimDirZ);
            if (aimDir.sqrMagnitude < 1e-4f) aimDir = (aimPoint - body).normalized;
            else aimDir.Normalize();

            int station = input.Station == ShipRemoteDriver.NoStation ? -1 : input.Station;
            Weapons.ApplyRemoteInput(Ship, station, lockTarget, aimPoint, aimDir, input.Fire, input.FirePresses, input.RecentPresses, input.TurretMode);
        }

        private static bool IsFinite(PvShipInput input)
        {
            return IsFinite(input.Throttle) && IsFinite(input.Steer)
                && IsFinite(input.AimX) && IsFinite(input.AimY) && IsFinite(input.AimZ)
                && IsFinite(input.AimDirX) && IsFinite(input.AimDirY) && IsFinite(input.AimDirZ)
                && IsFinite(input.ClientTime);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static ShipWeapons WeaponsFor(Unit unit)
        {
            Ship ship = unit as Ship;
            if (ship == null) return null;
            ShipDriver driver = ship.GetComponent<ShipDriver>();
            return driver != null ? driver.Weapons : null;
        }

        public static ShipWeapons WeaponsForStation(WeaponStation station)
        {
            if (station == null || station.Turrets == null || station.Turrets.Count == 0) return null;
            Turret turret = station.Turrets[0];
            return turret == null ? null : WeaponsFor(GameAccess.TurretAttachedUnit(turret));
        }
    }
}
