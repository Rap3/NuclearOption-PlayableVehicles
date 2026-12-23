using NuclearOption.Networking;
using UnityEngine;

namespace PlayableVehicles
{
    internal struct ShipCourse
    {
        public bool Manual { get; private set; }
        public bool Holding { get; private set; }
        public float Target { get; private set; }
        private bool _correcting;

        public float Step(float manual, float heading, float yawRate, bool underway)
        {
            bool wasManual = Manual;
            Manual = Mathf.Abs(manual) > 0.01f;
            if (Manual || !underway)
            {
                Target = heading;
                Holding = _correcting = false;
                return Manual ? manual : 0f;
            }
            if (!Holding)
                Target = Mathf.Repeat(heading + (wasManual ? yawRate * 0.25f : 0f), 360f);
            Holding = true;
            float error = Mathf.DeltaAngle(heading, Target);
            if (Mathf.Abs(error) < 0.25f && Mathf.Abs(yawRate) < 0.15f) _correcting = false;
            else if (Mathf.Abs(error) >= 0.4f || Mathf.Abs(yawRate) >= 0.2f) _correcting = true;
            return _correcting ? Mathf.Clamp(-error * 0.06f + yawRate * 0.08f, -1f, 1f) : 0f;
        }
    }

    internal readonly struct ShipHelm
    {
        public readonly float Throttle;
        public readonly float Rudder;
        public readonly bool AutoStop;

        public ShipHelm(float throttle, float rudder, bool autoStop)
        {
            Throttle = throttle;
            Rudder = rudder;
            AutoStop = autoStop;
        }

        public void Apply(ShipInputs inputs)
        {
            inputs.throttle = Throttle;
            inputs.steering = Rudder;
        }
    }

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
        public ShipHelm Helm { get; private set; }

        private ShipCourse _course;
        public ShipCourse Course => _course;

        public void Init(Ship ship, DriveMode mode)
        {
            Ship = ship;
            Mode = mode;
            Steering = 0f;
            Weapons.NetworkInput = new NetworkFireInput();
            _course = default;
            Throttle.Enter(ship);
            Helm = new ShipHelm(Throttle.Value, 0f, false);
        }

        private void FixedUpdate()
        {
            if (Ship == null) return;
            ShipInputs inputs = Ship.GetInputs();
            if (inputs == null) return;

            float steerLimit = Mathf.Clamp01(Ship.AllowedSteerRate);
            if (Mode == DriveMode.ServerForClient)
            {
                float rudder = Weapons.NetworkInput.Fresh(Time.unscaledTime) ? Steering * steerLimit : 0f;
                Helm = new ShipHelm(Throttle.Value, rudder, false);
                Helm.Apply(inputs);
                return;
            }

            bool allowed = InputGate.GameplayInputAllowed && !Ship.disabled;
            if (!allowed) Throttle.CancelStop();
            float throttle = allowed ? Throttle.Step(Ship, Time.fixedDeltaTime) : Throttle.Value;
            float manual = allowed ? ReadSteering() : 0f;
            float yawRate = Ship.rb != null ? Ship.rb.angularVelocity.y * Mathf.Rad2Deg : 0f;
            float speed = Ship.rb != null ? ShipThrottle.GroundSpeed(Ship.rb.linearVelocity) : Ship.speed;
            bool underway = !Ship.disabled && (speed >= 0.5f || Mathf.Abs(throttle) >= 0.02f);
            Steering = _course.Step(manual, Ship.transform.eulerAngles.y, yawRate, underway);
            Helm = new ShipHelm(throttle, Steering * steerLimit, Throttle.AutoStop);
            Helm.Apply(inputs);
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
