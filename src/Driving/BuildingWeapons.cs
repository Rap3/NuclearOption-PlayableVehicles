using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class BuildingWeapons
    {
        public enum Mode : byte
        {
            Engage,
            Defense,
            Hold,
        }

        private const float MinAimDistance = 1500f;
        private const float MaxAimDistance = 30000f;
        private const float AimRangeFactor = 1.25f;
        private const float DefenseRange = 5000f;
        private const float MissileFireInterval = 0.4f;

        private readonly TargetLock _lock = new TargetLock();
        private bool _clientDriver;
        private bool _remote;
        internal NetworkFireInput NetworkInput { get; set; }
        private Vector3 _remoteAimPoint;
        private Vector3 _remoteAimDir = Vector3.forward;
        private bool _firingNow;
        private float _nextMissileFireAt;

        public int Selected { get; private set; } = -1;
        public Mode TurretMode { get; private set; } = Mode.Engage;
        public Vector3 AimPoint { get; private set; }
        public Vector3 AimWorld { get; private set; }
        public Vector3 AimRayDir { get; private set; } = Vector3.forward;
        public float AimDistance { get; private set; }
        public float SelectedMaxRange { get; private set; }
        public float SelectedReach { get; private set; }
        public bool HasLead { get; private set; }
        public Vector3 LeadPoint { get; private set; }
        public Unit Target => _lock.Target;

        public WeaponStation CurrentStation(Building b)
        {
            if (b == null || b.weaponStations == null || Selected < 0 || Selected >= b.weaponStations.Count) return null;
            return b.weaponStations[Selected];
        }

        public Turret PrimaryTurret(Building b)
        {
            WeaponStation st = CurrentStation(b);
            if (st == null || st.Turrets == null) return null;
            for (int i = 0; i < st.Turrets.Count; i++)
            {
                if (st.Turrets[i] != null && st.Turrets[i].gameObject.activeInHierarchy) return st.Turrets[i];
            }
            return null;
        }

        public bool HasSight(Building b) => PrimaryTurret(b) != null;

        public bool TryGetSight(Building b, out Vector3 position)
        {
            Turret t = PrimaryTurret(b);
            if (t == null)
            {
                position = default;
                return false;
            }
            Transform scanner = GunSight.FindScanner(t.transform);
            if (scanner != null)
            {
                position = scanner.position + t.transform.forward * 0.25f;
                return true;
            }
            position = t.transform.position + Vector3.up * 0.9f + t.transform.forward * 0.4f;
            return true;
        }

        public void SetClientDriver(bool value) => _clientDriver = value;

        public void SetRemote(bool remote)
        {
            _remote = remote;
        }

        public void SetTurretMode(byte mode)
        {
            if (mode <= (byte)Mode.Hold) TurretMode = (Mode)mode;
        }

        public void CycleTurretMode()
        {
            TurretMode = TurretMode == Mode.Engage ? Mode.Defense : TurretMode == Mode.Defense ? Mode.Hold : Mode.Engage;
            ModLog.Notify(TurretMode == Mode.Engage
                ? "Other turrets engage at will"
                : TurretMode == Mode.Defense
                    ? "Defense only: short-range weapons stay active"
                    : "Other turrets hold fire");
        }

        public bool IsManual(Turret turret)
        {
            if (turret == null || _clientDriver) return false;
            Building b = turret.GetComponentInParent<Building>();
            WeaponStation st = CurrentStation(b);
            return st != null && st.Turrets != null && st.Turrets.Contains(turret);
        }

        public bool AllowsStation(Building b, WeaponStation station)
        {
            if (b == null || station == null) return true;
            if (Selected >= 0 && CurrentStation(b) == station) return _firingNow;
            switch (TurretMode)
            {
                case Mode.Defense:
                    return PointDefence.IsPointDefenceStation(station)
                        || (station.WeaponInfo != null && station.WeaponInfo.targetRequirements.maxRange <= DefenseRange);
                case Mode.Hold:
                    return false;
                default:
                    return true;
            }
        }

        public void Select(Building b, int index)
        {
            if (b == null || b.weaponStations == null || index < 0 || index >= b.weaponStations.Count)
            {
                Selected = -1;
                return;
            }
            Selected = index;
        }

        public void ApplyRemoteInput(Building b, int stationIndex, Unit lockTarget, Vector3 aimPoint, Vector3 aimDir, bool fire, byte presses, byte recentPresses, byte turretMode)
        {
            _remote = true;
            _remoteAimPoint = aimPoint;
            _remoteAimDir = aimDir;
            NetworkInput.Receive(fire, presses, recentPresses, stationIndex, Time.unscaledTime);
            SetTurretMode(turretMode);
            if (Selected != stationIndex) Select(b, stationIndex);
            if (lockTarget != null) _lock.Set(b, lockTarget);
            else if (_lock.Target != null) _lock.Clear();
        }

        public void TickLocal(Building b, VehicleCamera cam)
        {
            if (b == null || b.disabled) return;
            if (Selected < 0 && b.weaponStations != null && b.weaponStations.Count > 0) Selected = 0;

            HandleKeys(b);

            if (InputGate.GameplayInputAllowed)
            {
                Camera c = cam != null && cam.CurrentCamera != null ? cam.CurrentCamera : Camera.main;
                if (InputGate.ActionClicked(GameActions.TargetSelect)) _lock.Select(b, c);
                else if (InputGate.ActionClicked(GameActions.TargetCancel)) _lock.Release();
                if (InputGate.ActionClicked(GameActions.TurretControl)) CycleTurretMode();
            }
            _lock.Validate(b, true);

            if (cam != null && cam.HasAimRay)
            {
                Ray ray = cam.AimRay;
                AimRayDir = ray.direction;
                AimPoint = RayPoint(b, ray, CurrentStation(b));
            }
            else
            {
                AimPoint = b.transform.position + b.transform.forward * MinAimDistance;
            }

            UpdateAimWorld(b);

            if (!_clientDriver && InputGate.GameplayInputAllowed && InputGate.ActionHeld(GameActions.Fire))
            {
                TryFire(b);
            }
        }

        public void TickRemote(Building b)
        {
            if (b == null || b.disabled || !_remote) return;
            AimPoint = _remoteAimPoint;
            AimRayDir = _remoteAimDir;
            _lock.Validate(b, true);
            UpdateAimWorld(b);
            if (NetworkInput.Consume(Time.unscaledTime)) TryFire(b);
        }

        public void FixedAim(Building b)
        {
            if (b == null || b.disabled || _clientDriver) return;
            WeaponStation st = CurrentStation(b);
            if (st == null || st.Turrets == null) return;
            for (int i = 0; i < st.Turrets.Count; i++)
            {
                Turret t = st.Turrets[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Vector3 dir = AimWorld - t.transform.position;
                if (dir.sqrMagnitude > 0.01f) GameAccess.TurretAimTurret?.Invoke(t, dir);
            }
        }

        public void Release()
        {
            _lock.Clear();
            _firingNow = false;
            _remote = false;
            Selected = -1;
            SelectedMaxRange = 0f;
            SelectedReach = 0f;
            AimDistance = 0f;
            HasLead = false;
        }

        private void HandleKeys(Building b)
        {
            if (!InputGate.GameplayInputAllowed || b.weaponStations == null || b.weaponStations.Count == 0) return;
            int count = b.weaponStations.Count;
            if (InputGate.ActionClicked(GameActions.NextWeapon))
            {
                Selected = (Selected + 1) % count;
                return;
            }
            if (InputGate.ActionClicked(GameActions.PreviousWeapon))
            {
                Selected = Selected <= 0 ? count - 1 : Selected - 1;
                return;
            }
            for (int i = 0; i < count && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    Selected = i;
                    return;
                }
            }
        }

        private void UpdateAimWorld(Building b)
        {
            WeaponStation st = CurrentStation(b);
            Turret t = PrimaryTurret(b);
            SelectedMaxRange = st != null && st.WeaponInfo != null ? st.WeaponInfo.targetRequirements.maxRange : 0f;
            GunProfile profile = default;
            bool hasProfile = st != null && st.WeaponInfo != null && st.WeaponInfo.gun && t != null
                && Ballistics.TryGetGunProfile(st, t.transform, out profile);
            SelectedReach = hasProfile ? profile.Speed * profile.Lifetime : 0f;

            bool hasTarget = Target != null && !Target.disabled;
            Vector3 point = hasTarget ? TargetLock.AimPoint(Target) : AimPoint;
            AimDistance = Vector3.Distance(b.transform.position, point);
            HasLead = false;

            if (hasProfile)
            {
                if (hasTarget
                    && Ballistics.SolveIntercept(profile, point, TargetLock.Velocity(Target), out Vector3 intercept, out Vector3 leadOffset))
                {
                    AimWorld = intercept + leadOffset;
                    HasLead = true;
                    LeadPoint = AimWorld;
                }
                else if (Ballistics.Solve(profile, point, out Vector3 offset, out float _))
                {
                    AimWorld = point + offset;
                }
                else
                {
                    AimWorld = point;
                }
            }
            else
            {
                AimWorld = point;
            }
        }

        private static void ApplyWeaponTarget(WeaponStation station, Unit target)
        {
            if (station == null || station.Weapons == null) return;
            for (int i = 0; i < station.Weapons.Count; i++)
            {
                if (station.Weapons[i] != null) station.Weapons[i].SetTarget(target);
            }
        }

        private void TryFire(Building b)
        {
            WeaponStation st = CurrentStation(b);
            if (st == null || st.Ammo <= 0 || st.WeaponInfo == null) return;
            if (!st.WeaponInfo.gun)
            {
                if (Time.unscaledTime < _nextMissileFireAt) return;
                _nextMissileFireAt = Time.unscaledTime + MissileFireInterval;
            }
            _firingNow = true;
            try
            {
                ApplyWeaponTarget(st, Target);
                st.Fire(b, Target);
            }
            finally
            {
                _firingNow = false;
            }
        }

        private static float AimRange(WeaponStation station)
        {
            float range = station != null && station.WeaponInfo != null ? station.WeaponInfo.targetRequirements.maxRange : 0f;
            if (range <= 1f) return MinAimDistance;
            return Mathf.Clamp(range * AimRangeFactor, MinAimDistance, MaxAimDistance);
        }

        private static Vector3 RayPoint(Building b, Ray ray, WeaponStation station)
        {
            float rayDistance = AimRange(station);
            if (AimRaycast.Cast(ray.origin, ray.direction, rayDistance, b.transform, out RaycastHit hit))
            {
                return hit.point;
            }
            return ray.origin + ray.direction * rayDistance;
        }
    }
}
