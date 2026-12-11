using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class ShipWeapons
    {
        public enum Mode
        {
            Engage,
            Defense,
            Hold
        }

        public sealed class WeaponGroup
        {
            public int Index;
            public WeaponInfo Info;
            public string Name;
            public readonly List<int> StationIndices = new List<int>();
            public readonly List<WeaponStation> Stations = new List<WeaponStation>();
            public readonly List<Turret> Turrets = new List<Turret>();

            public WeaponStation PrimaryStation => Stations.Count > 0 ? Stations[0] : null;
            public int PrimaryStationIndex => StationIndices.Count > 0 ? StationIndices[0] : -1;
            public bool HasTurrets => Turrets.Count > 0;
            public bool Selectable => HasTurrets || (Info != null && (Info.missile || Info.bomb));

            public bool Contains(WeaponStation station)
            {
                return station != null && Stations.Contains(station);
            }

            public bool ContainsStationIndex(int index)
            {
                return StationIndices.Contains(index);
            }
        }

        public int Selected { get; private set; } = -1;
        public int SelectedGroup { get; private set; } = -1;
        public WeaponGroup CurrentGroup { get; private set; }
        public Mode TurretMode { get; private set; } = Mode.Engage;
        public WeaponStation CurrentStation { get; private set; }
        public Turret SightTurret
        {
            get
            {
                for (int i = 0; i < Manual.Count; i++)
                {
                    if (IsTurretAlive(Manual[i])) return Manual[i];
                }
                return null;
            }
        }

        private readonly List<WeaponGroup> _groups = new List<WeaponGroup>();
        private Ship _groupsShip;
        private int _groupsStationCount = -1;

        public Vector3 AimPoint { get; private set; }
        public float AimDistance { get; private set; }
        public Vector3 AimRayDir { get; private set; }
        public bool HasSight => Selected >= 0 && (SightTurret != null || IsMissileOrBombSelected);
        private bool IsMissileOrBombSelected => CurrentStation != null && CurrentStation.WeaponInfo != null
            && (CurrentStation.WeaponInfo.missile || CurrentStation.WeaponInfo.bomb);
        public string SelectedName { get; private set; } = "";
        private readonly TargetLock Lock = new TargetLock();
        public Unit Target => Lock.Target;
        public float SelectedMaxRange { get; private set; }
        public float SelectedReach { get; private set; }
        public bool SelectedIsSarh { get; private set; }

        private Radar[] _radars;
        private Ship _radarsShip;

        private bool _remote;
        private Vector3 _remoteAimPoint;
        private Vector3 _remoteAimDir;
        internal NetworkFireInput NetworkInput { get; set; }
        private bool _clientDriver;

        public bool IsManual(Turret turret)
        {
            return turret != null && Manual.Contains(turret);
        }

        private struct TurretSightInfo
        {
            public bool HasVisibleMesh;
            public float RoofHeight;
        }

        private readonly Dictionary<Turret, TurretSightInfo> _turretSightCache = new Dictionary<Turret, TurretSightInfo>();
        private Ship _vantageShip;
        private Vector3 _shipVantageLocal;

        public bool TryGetSight(out Vector3 position)
        {
            position = Vector3.zero;
            if (!HasSight) return false;
            Turret t = SightTurret;

            if (IsMissileOrBombSelected || t == null)
            {
                return TryGetShipVantagePoint(_ship, out position);
            }

            TurretSightInfo info = GetTurretSightInfo(t);
            Transform scanner = GunSight.FindScanner(t.transform);
            if (scanner != null)
            {
                if (info.HasVisibleMesh && scanner.position.y < t.transform.position.y + info.RoofHeight * 0.8f)
                {
                    position = t.transform.position + Vector3.up * (info.RoofHeight + 0.6f) + t.transform.forward * 0.4f;
                    return true;
                }
                position = scanner.position;
                return true;
            }

            position = info.HasVisibleMesh
                ? t.transform.position + Vector3.up * (info.RoofHeight + 0.6f) + t.transform.forward * 0.4f
                : t.transform.position + t.transform.up * 3.5f;
            return true;
        }

        private TurretSightInfo GetTurretSightInfo(Turret turret)
        {
            if (turret == null) return default;
            if (_turretSightCache.TryGetValue(turret, out TurretSightInfo cached)) return cached;

            bool hasBounds = false;
            Bounds combined = default;
            Renderer[] renderers = turret.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 1e-4f || b.size.magnitude > 40f) continue;
                if (!hasBounds) { combined = b; hasBounds = true; }
                else combined.Encapsulate(b);
            }

            var info = new TurretSightInfo
            {
                HasVisibleMesh = hasBounds && combined.size.magnitude >= 0.8f,
                RoofHeight = hasBounds ? Mathf.Max(0.8f, combined.max.y - turret.transform.position.y) : 3f,
            };
            _turretSightCache[turret] = info;
            return info;
        }

        private bool TryGetShipVantagePoint(Ship ship, out Vector3 position)
        {
            position = Vector3.zero;
            if (ship == null) return false;
            if (_vantageShip != ship)
            {
                Bounds hull = VehicleGeometry.LocalBounds(ship);
                float topY = Mathf.Clamp(hull.max.y, 4f, 65f) + 3.0f;
                _shipVantageLocal = new Vector3(0f, topY, hull.center.z * 0.25f);
                _vantageShip = ship;
            }
            position = ship.transform.TransformPoint(_shipVantageLocal);
            return true;
        }

        private const float MinAimDistance = 12000f;
        private const float MaxAimDistance = 50000f;
        private const float AimRangeFactor = 1.25f;
        private const float MaxOffset = 12000f;
        private const float DefenseGunRange = 4000f;
        private const float DefenseMissileRange = 20000f;

        private readonly List<Turret> Manual = new List<Turret>();
        private bool _firing;
        private float _lastBlockNotify = -10f;
        private bool _noTargetNotified;
        private const float MissileRippleInterval = 0.4f;
        private int _groupFireCursor;
        private float _nextGroupMissileTime;

        private Ship _ship;
        private static readonly RaycastHit[] _rayHits = new RaycastHit[16];

        public void Tick(Ship ship)
        {
            _ship = ship;
            if (ship == null)
            {
                Release();
                return;
            }
            if (!_remote)
            {
                HandleMode(ship);
                HandleKeys(ship);
                HandleTarget(ship);
            }
            Lock.Validate(ship, !_remote);
            if (Selected < 0) return;
            Aim(ship);
            if (_clientDriver) return;
            bool fireHeld = _remote ? NetworkInput.Consume(Time.unscaledTime) : (InputGate.GameplayInputAllowed && InputGate.ActionHeld(GameActions.Fire));
            if (fireHeld) Fire(ship);
            else
            {
                _noTargetNotified = false;
                _nextGroupMissileTime = 0f;
            }
        }

        public void ApplyRemoteInput(Ship ship, int stationIndex, Unit lockTarget, Vector3 aimPoint, Vector3 aimDir, bool fire, byte presses, byte recentPresses, byte turretMode)
        {
            _remote = true;
            _remoteAimPoint = aimPoint;
            _remoteAimDir = aimDir;
            NetworkInput.Receive(fire, presses, recentPresses, stationIndex, Time.unscaledTime);
            if (turretMode <= (byte)Mode.Hold) TurretMode = (Mode)turretMode;
            if (Selected != stationIndex) Select(ship, stationIndex);
            if (lockTarget != null) Lock.Set(ship, lockTarget);
            else if (Target != null) Lock.Clear();
        }

        public void SetRemote(bool remote)
        {
            _remote = remote;
        }

        public void SetClientDriver(bool value)
        {
            _clientDriver = value;
        }

        private void HandleMode(Ship ship)
        {
            if (!InputGate.GameplayInputAllowed || !InputGate.ActionClicked(GameActions.TurretControl)) return;
            CycleTurretMode();
        }

        public void CycleTurretMode()
        {
            TurretMode = TurretMode == Mode.Engage ? Mode.Defense : TurretMode == Mode.Defense ? Mode.Hold : Mode.Engage;
            ModLog.Notify(TurretMode == Mode.Engage
                ? "Other turrets engage at will"
                : TurretMode == Mode.Defense
                    ? "Defense only: CIWS and short-range weapons stay active"
                    : "Other turrets hold fire");
        }

        private void HandleKeys(Ship ship)
        {
            if (!InputGate.GameplayInputAllowed) return;
            EnsureGroups(ship);
            if (InputGate.ActionClicked(GameActions.NextWeapon))
            {
                CycleGroup(ship, 1);
                return;
            }
            if (InputGate.ActionClicked(GameActions.PreviousWeapon))
            {
                CycleGroup(ship, -1);
                return;
            }
            int count = _groups.Count;
            for (int i = 0; i < count && i < 9; i++)
            {
                if (!InputGate.KeyDown(KeyCode.Alpha1 + i)) continue;
                SelectGroup(ship, i == SelectedGroup ? -1 : i);
                return;
            }
            if (InputGate.KeyDown(KeyCode.Alpha0)) SelectGroup(ship, -1);
        }

        private void CycleGroup(Ship ship, int dir)
        {
            int total = _groups.Count;
            if (total == 0)
            {
                SelectGroup(ship, -1);
                return;
            }
            int next = SelectedGroup;
            for (int step = 0; step <= total; step++)
            {
                next += dir;
                if (next >= total) next = -1;
                else if (next < -1) next = total - 1;
                if (next == -1 || _groups[next].Selectable)
                {
                    SelectGroup(ship, next);
                    return;
                }
            }
        }

        private Camera SessionCamera => ShipSession.Camera != null ? ShipSession.Camera.CurrentCamera : Camera.main;

        private void HandleTarget(Ship ship)
        {
            if (!InputGate.GameplayInputAllowed) return;
            if (InputGate.ActionClicked(GameActions.TargetCancel))
            {
                Lock.Release();
                return;
            }
            if (InputGate.ActionClicked(GameActions.TargetSelect)) Lock.Select(ship, SessionCamera);
        }

        private void ApplyWeaponTarget(WeaponStation station, Unit target)
        {
            if (station == null || station.Weapons == null) return;
            for (int i = 0; i < station.Weapons.Count; i++)
            {
                if (station.Weapons[i] != null) station.Weapons[i].SetTarget(target);
            }
        }

        public static void BuildGroups(Ship ship, List<WeaponGroup> output)
        {
            output.Clear();
            if (ship == null || ship.weaponStations == null) return;
            List<WeaponStation> stations = ship.weaponStations;
            for (int i = 0; i < stations.Count; i++)
            {
                WeaponStation station = stations[i];
                if (station == null || station.WeaponInfo == null) continue;
                bool hasTurrets = station.Turrets != null && station.Turrets.Count > 0;
                WeaponGroup group = null;
                for (int g = 0; g < output.Count; g++)
                {
                    WeaponGroup existing = output[g];
                    if (existing.Info == station.WeaponInfo && existing.HasTurrets == hasTurrets)
                    {
                        group = existing;
                        break;
                    }
                }
                if (group == null)
                {
                    group = new WeaponGroup
                    {
                        Index = output.Count,
                        Info = station.WeaponInfo
                    };
                    output.Add(group);
                }
                group.StationIndices.Add(i);
                group.Stations.Add(station);
                if (hasTurrets)
                {
                    for (int t = 0; t < station.Turrets.Count; t++)
                    {
                        Turret turret = station.Turrets[t];
                        if (turret != null) group.Turrets.Add(turret);
                    }
                }
            }
            for (int g = 0; g < output.Count; g++)
            {
                WeaponGroup group = output[g];
                string baseName = !string.IsNullOrEmpty(group.Info.weaponName)
                    ? group.Info.weaponName
                    : (!string.IsNullOrEmpty(group.Info.name) ? group.Info.name : "station " + (group.PrimaryStationIndex + 1));
                group.Name = group.Stations.Count > 1 ? baseName + " x" + group.Stations.Count : baseName;
            }
        }

        public static Turret[] CollectGroupTurrets(Ship ship, int stationIndex)
        {
            if (ship == null || ship.weaponStations == null || stationIndex < 0 || stationIndex >= ship.weaponStations.Count)
                return null;
            WeaponStation primary = ship.weaponStations[stationIndex];
            if (primary == null || primary.Turrets == null || primary.Turrets.Count == 0) return null;
            WeaponInfo info = primary.WeaponInfo;
            var collected = new List<Turret>(primary.Turrets.Count);
            List<WeaponStation> stations = ship.weaponStations;
            for (int i = 0; i < stations.Count; i++)
            {
                WeaponStation ws = stations[i];
                if (ws == null || ws.Turrets == null || ws.Turrets.Count == 0) continue;
                bool match = info != null ? ws.WeaponInfo == info : i == stationIndex;
                if (!match) continue;
                for (int t = 0; t < ws.Turrets.Count; t++)
                {
                    if (ws.Turrets[t] != null) collected.Add(ws.Turrets[t]);
                }
            }
            return collected.Count > 0 ? collected.ToArray() : null;
        }

        private void EnsureGroups(Ship ship)
        {
            int count = ship != null && ship.weaponStations != null ? ship.weaponStations.Count : -1;
            if (ship == _groupsShip && count == _groupsStationCount) return;
            _groupsShip = ship;
            _groupsStationCount = count;
            BuildGroups(ship, _groups);
        }

        private WeaponGroup FindGroupByStation(int stationIndex)
        {
            if (stationIndex < 0) return null;
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].ContainsStationIndex(stationIndex)) return _groups[i];
            }
            return null;
        }

        public void Select(Ship ship, int stationIndex)
        {
            EnsureGroups(ship);
            WeaponGroup group = FindGroupByStation(stationIndex);
            if (group != null)
            {
                SelectGroupInternal(ship, group);
                return;
            }
            SelectResolved(ship, stationIndex);
        }

        public void SelectGroup(Ship ship, int groupIndex)
        {
            EnsureGroups(ship);
            if (groupIndex < 0 || groupIndex >= _groups.Count)
            {
                Release();
                return;
            }
            SelectGroupInternal(ship, _groups[groupIndex]);
        }

        private void SelectGroupInternal(Ship ship, WeaponGroup group)
        {
            Release();
            _ship = ship;
            if (ship == null || group == null) return;
            if (!group.Selectable)
            {
                if (!_remote) ModLog.Notify("This station has no turret to aim");
                return;
            }
            for (int s = 0; s < group.Stations.Count; s++)
            {
                WeaponStation ws = group.Stations[s];
                int stIndex = group.StationIndices[s];
                if (ws == null || ws.Turrets == null) continue;
                for (int i = 0; i < ws.Turrets.Count; i++)
                {
                    Turret turret = ws.Turrets[i];
                    if (!IsTurretAlive(turret)) continue;
                    turret.SetTarget(PersistentID.None, (byte)stIndex);
                    turret.enabled = true;
                    Manual.Add(turret);
                }
            }
            WeaponStation primary = group.PrimaryStation;
            CurrentGroup = group;
            SelectedGroup = group.Index;
            Selected = group.PrimaryStationIndex;
            CurrentStation = primary;
            _groupFireCursor = 0;
            _nextGroupMissileTime = 0f;
            SelectedName = group.Name;
            SelectedIsSarh = IsSarhStation(primary);
            SelectedMaxRange = group.Info != null ? group.Info.targetRequirements.maxRange : 0f;
            SelectedReach = Ballistics.TryGetGunProfile(primary, StationBarrel(primary), out GunProfile reachProfile)
                ? reachProfile.Speed * reachProfile.Lifetime
                : 0f;
            if (!_remote) ModLog.Notify("Manual: " + SelectedName);
        }

        private void SelectResolved(Ship ship, int index)
        {
            Release();
            _ship = ship;
            if (ship == null || ship.weaponStations == null || index < 0 || index >= ship.weaponStations.Count) return;

            WeaponStation station = ship.weaponStations[index];
            bool hasTurrets = station != null && station.Turrets != null && station.Turrets.Count > 0;
            bool isMissileOrBomb = station != null && station.WeaponInfo != null && (station.WeaponInfo.missile || station.WeaponInfo.bomb);
            if (station == null || (!hasTurrets && !isMissileOrBomb))
            {
                if (!_remote) ModLog.Notify("This station has no turret to aim");
                return;
            }
            if (hasTurrets)
            {
                for (int i = 0; i < station.Turrets.Count; i++)
                {
                    Turret turret = station.Turrets[i];
                    if (!IsTurretAlive(turret)) continue;
                    turret.SetTarget(PersistentID.None, (byte)index);
                    turret.enabled = true;
                    Manual.Add(turret);
                }
            }
            Selected = index;
            CurrentStation = station;
            SelectedName = station.WeaponInfo != null ? station.WeaponInfo.name : "station " + (index + 1);
            SelectedIsSarh = IsSarhStation(station);
            SelectedMaxRange = station.WeaponInfo != null ? station.WeaponInfo.targetRequirements.maxRange : 0f;
            SelectedReach = Ballistics.TryGetGunProfile(station, StationBarrel(station), out GunProfile reachProfile)
                ? reachProfile.Speed * reachProfile.Lifetime
                : 0f;
            if (!_remote) ModLog.Notify("Manual: " + SelectedName);
        }

        private static bool IsSarhStation(WeaponStation station)
        {
            if (station == null || station.WeaponInfo == null || station.WeaponInfo.weaponPrefab == null) return false;
            if (station.WeaponInfo.targetRequirements.minIR > 0f) return false;
            MissileSeeker seeker = station.WeaponInfo.weaponPrefab.GetComponentInChildren<MissileSeeker>(true);
            return seeker is SARHSeeker;
        }

        private void EnsureRadars(Ship ship)
        {
            if (ship == _radarsShip && _radars != null) return;
            _radarsShip = ship;
            _radars = ship != null ? ship.GetComponentsInChildren<Radar>(true) : null;
        }

        private static bool IsRadarIntact(Radar radar)
        {
            if (radar == null || !radar.gameObject.activeInHierarchy) return false;
            if (GameAccess.TargetDetectorDisabled != null && GameAccess.TargetDetectorDisabled(radar)) return false;
            return true;
        }

        public string SarhRadarWarning(Ship ship)
        {
            if (!SelectedIsSarh || ship == null) return null;
            EnsureRadars(ship);
            if (_radars == null || _radars.Length == 0) return "RADAR INOP";
            bool anyIntact = false;
            bool anyActivated = false;
            for (int i = 0; i < _radars.Length; i++)
            {
                Radar radar = _radars[i];
                if (!IsRadarIntact(radar)) continue;
                anyIntact = true;
                if (radar.activated)
                {
                    anyActivated = true;
                    break;
                }
            }
            if (!anyIntact) return "RADAR INOP";
            return anyActivated ? null : "RADAR OFF";
        }

        public bool OwnRadarSees(Ship ship, Unit target)
        {
            if (ship == null || target == null) return false;
            EnsureRadars(ship);
            if (_radars == null) return false;
            for (int i = 0; i < _radars.Length; i++)
            {
                Radar radar = _radars[i];
                if (!IsRadarIntact(radar) || !radar.activated || radar.IsJammed()) continue;
                if (radar.detectedTargets != null && radar.detectedTargets.Contains(target)) return true;
            }
            return false;
        }

        public bool IsGuiding(Ship ship, Unit target)
        {
            if (ship == null || target == null) return false;
            EnsureRadars(ship);
            if (_radars == null) return false;
            for (int i = 0; i < _radars.Length; i++)
            {
                Radar radar = _radars[i];
                if (radar == null) continue;
                if (GameAccess.RadarGuidedMissiles != null)
                {
                    List<Missile> guided = GameAccess.RadarGuidedMissiles(radar);
                    if (guided == null) continue;
                    for (int m = 0; m < guided.Count; m++)
                    {
                        Missile missile = guided[m];
                        if (missile == null || missile.disabled || missile.seekerMode == Missile.SeekerMode.passive) continue;
                        if (missile.targetID == target.persistentID) return true;
                    }
                }
                else if (radar.CheckIsTarget(target))
                {
                    return true;
                }
            }
            return false;
        }

        public void CollectGuidedTargets(Ship ship, List<Unit> output)
        {
            output.Clear();
            if (ship == null || GameAccess.RadarGuidedMissiles == null) return;
            EnsureRadars(ship);
            if (_radars == null) return;
            for (int i = 0; i < _radars.Length; i++)
            {
                Radar radar = _radars[i];
                if (radar == null) continue;
                List<Missile> guided = GameAccess.RadarGuidedMissiles(radar);
                if (guided == null) continue;
                for (int m = 0; m < guided.Count; m++)
                {
                    Missile missile = guided[m];
                    if (missile == null || missile.disabled || missile.seekerMode == Missile.SeekerMode.passive) continue;
                    if (UnitRegistry.TryGetUnit(new PersistentID?(missile.targetID), out Unit target)
                        && target != null && !target.disabled && !output.Contains(target))
                    {
                        output.Add(target);
                    }
                }
            }
        }

        private void Aim(Ship ship)
        {
            Vector3 origin;
            Vector3 forward;
            Vector3 point;
            WeaponStation station = SelectedStation(ship);
            if (_remote)
            {
                forward = _remoteAimDir.sqrMagnitude > 1e-4f ? _remoteAimDir.normalized : ship.transform.forward;
                origin = ship.transform.position;
                point = _remoteAimPoint;
            }
            else
            {
                Camera cam = SessionCamera;
                if (cam == null) return;
                Ray ray = VehicleCamera.ViewRay(cam);
                origin = ray.origin;
                forward = ray.direction;
                float rayDistance = AimRange(station);
                point = origin + forward * rayDistance;
                if (AimRaycast.Cast(origin, forward, rayDistance, ship.transform, out RaycastHit ground))
                {
                    point = ground.point;
                }
                else if (forward.y < -1e-5f)
                {
                    float t = (Datum.LocalSeaY - origin.y) / forward.y;
                    if (t > 0f) point = origin + forward * Mathf.Min(t, rayDistance);
                }
            }

            if (Target != null && !Target.disabled)
            {
                point = TargetLock.AimPoint(Target);
                AimDistance = Vector3.Distance(origin, point);
            }

            AimPoint = point;
            if (Target == null) AimDistance = Vector3.Distance(origin, point);
            AimRayDir = forward;
            Vector3 aimPoint = point;
            if (station != null && Ballistics.TryGetGunProfile(station, StationBarrel(station), out GunProfile profile))
            {
                Vector3 offset = Vector3.zero;
                if (Target != null && !Target.disabled)
                {
                    Vector3 targetVel = TargetLock.Velocity(Target);
                    if (Ballistics.SolveIntercept(profile, point, targetVel, out Vector3 interceptPoint, out offset))
                    {
                        aimPoint = interceptPoint + offset;
                    }
                    else
                    {
                        Ballistics.Solve(profile, point, out offset, out _);
                        if (offset.sqrMagnitude < MaxOffset * MaxOffset) aimPoint = point + offset;
                    }
                }
                else
                {
                    Ballistics.Solve(profile, point, out offset, out _);
                    if (offset.sqrMagnitude < MaxOffset * MaxOffset) aimPoint = point + offset;
                }
            }
            else if (Target != null && !Target.disabled)
            {
                if (FireMissions.HasGuidedProjectile(station))
                {
                    Transform barrel = StationBarrel(station);
                    Vector3 muzzle = barrel != null ? barrel.position : (SightTurret != null ? SightTurret.transform.position : origin);
                    ArtillerySolver.Solution sol = ArtillerySolver.Solve(SightTurret, station.WeaponInfo, muzzle, point, FireMode.Low);
                    if (sol.Status == ArtillerySolver.Status.Ready && sol.Direction.sqrMagnitude > 1e-4f)
                    {
                        aimPoint = muzzle + sol.Direction.normalized * 1000f;
                    }
                }
                else
                {
                    WeaponInfo info = station != null ? station.WeaponInfo : null;
                    float maxSpeed = info != null ? info.GetMaxSpeed() : 0f;
                    if (maxSpeed > 0f)
                    {
                        Vector3 muzzle = station != null && station.Turrets != null && station.Turrets.Count > 0 && station.Turrets[0] != null
                            ? station.Turrets[0].transform.position
                            : origin;
                        Vector3 toTarget = point - muzzle;
                        float range = toTarget.magnitude;
                        Vector3 targetVel = TargetLock.Velocity(Target);
                        float closing = Vector3.Dot(toTarget.normalized, -targetVel);
                        float flight = range / (maxSpeed * 0.9f + closing);
                        if (flight > 0f) aimPoint = point + targetVel * flight;
                    }
                }
            }

            for (int i = 0; i < Manual.Count; i++)
            {
                Turret turret = Manual[i];
                if (!IsTurretAlive(turret)) continue;
                Vector3 aimVector = aimPoint - turret.transform.position;
                if (aimVector.sqrMagnitude <= 0.01f) continue;
                turret.SetVector(aimVector.normalized);
                GameAccess.TurretAimTurret?.Invoke(turret, aimVector);
            }
        }

        private static bool IsTurretAlive(Turret turret)
        {
            if (turret == null || !turret.gameObject.activeInHierarchy) return false;
            UnitPart part = turret.GetComponentInParent<UnitPart>();
            if (part != null && (part.hitPoints <= 0f || part.IsDetached())) return false;
            return true;
        }

        private static bool StationHasLivingTurret(WeaponStation station)
        {
            if (station == null || station.Turrets == null || station.Turrets.Count == 0) return true;
            for (int i = 0; i < station.Turrets.Count; i++)
            {
                if (IsTurretAlive(station.Turrets[i])) return true;
            }
            return false;
        }

        private void NotifyNoTarget()
        {
            if (_remote || _noTargetNotified) return;
            _noTargetNotified = true;
            ModLog.Notify("No target for this launcher");
        }

        private void Fire(Ship ship)
        {
            if (CurrentGroup != null && CurrentGroup.Stations.Count > 0)
            {
                WeaponInfo groupInfo = CurrentGroup.Info;
                if (groupInfo != null && (groupInfo.missile || groupInfo.bomb))
                {
                    if (Target == null || Target.disabled)
                    {
                        NotifyNoTarget();
                        return;
                    }
                    if (Time.unscaledTime < _nextGroupMissileTime) return;
                    int count = CurrentGroup.Stations.Count;
                    for (int offset = 0; offset < count; offset++)
                    {
                        int idx = (_groupFireCursor + offset) % count;
                        WeaponStation ws = CurrentGroup.Stations[idx];
                        if (ws == null || !ws.Ready() || ws.WeaponInfo == null) continue;
                        FireStation(ship, ws, ws.WeaponInfo);
                        _groupFireCursor = (idx + 1) % count;
                        _nextGroupMissileTime = Time.unscaledTime + MissileRippleInterval;
                        return;
                    }
                    return;
                }
                int readyCount = 0;
                int blockedCount = 0;
                for (int i = 0; i < CurrentGroup.Stations.Count; i++)
                {
                    WeaponStation ws = CurrentGroup.Stations[i];
                    if (ws == null || !ws.Ready() || ws.WeaponInfo == null || !StationHasLivingTurret(ws)) continue;
                    readyCount++;
                    if (!FireStation(ship, ws, ws.WeaponInfo)) blockedCount++;
                }
                if (readyCount > 0 && blockedCount == readyCount && !_remote && Time.unscaledTime - _lastBlockNotify > 1f)
                {
                    _lastBlockNotify = Time.unscaledTime;
                    ModLog.Notify("Cannot fire: own hull in the way");
                }
                return;
            }

            WeaponStation station = SelectedStation(ship);
            if (station == null || !station.Ready()) return;
            WeaponInfo info = station.WeaponInfo;
            if (info == null) return;
            if ((info.missile || info.bomb) && (Target == null || Target.disabled))
            {
                NotifyNoTarget();
                return;
            }
            if (!FireStation(ship, station, info) && !_remote && Time.unscaledTime - _lastBlockNotify > 1f)
            {
                _lastBlockNotify = Time.unscaledTime;
                ModLog.Notify("Cannot fire: own hull in the way");
            }
        }

        private bool FireStation(Ship ship, WeaponStation station, WeaponInfo info)
        {
            if (info.missile || info.bomb)
            {
                ApplyWeaponTarget(station, Target);
                _firing = true;
                try
                {
                    station.Fire(ship, Target);
                }
                finally
                {
                    _firing = false;
                }
                return true;
            }

            if (station.Weapons != null)
            {
                for (int i = 0; i < station.Weapons.Count; i++)
                {
                    if (station.Weapons[i] != null) station.Weapons[i].Safety = false;
                }
            }
            if (Target != null && !Target.disabled) ApplyWeaponTarget(station, Target);
            if (LineOfFireHitsOwnShip(ship, station)) return false;

            _firing = true;
            try
            {
                station.Fire(ship, Target);
            }
            finally
            {
                _firing = false;
            }
            return true;
        }

        private bool LineOfFireHitsOwnShip(Ship ship, WeaponStation station)
        {
            if (ship == null || station == null) return false;
            if (ship.GetComponent("AryxKamikazeShipAI") != null) return false;
            float probe = 80f;
            if (ship.definition != null)
            {
                probe = Mathf.Max(ship.definition.length, ship.definition.width, 80f) + 20f;
            }
            if (station.Turrets != null && station.Turrets.Count > 0)
            {
                for (int i = 0; i < station.Turrets.Count; i++)
                {
                    Turret turret = station.Turrets[i];
                    if (turret != null && TurretHitsOwnShip(ship, turret, probe)) return true;
                }
                return false;
            }
            return SightTurret != null && TurretHitsOwnShip(ship, SightTurret, probe);
        }

        private static bool TurretHitsOwnShip(Ship ship, Turret turret, float probe)
        {
            Transform barrel = GameAccess.TurretElevationTransform != null
                ? GameAccess.TurretElevationTransform(turret)
                : turret.transform;
            if (barrel == null) return false;
            int hits = Physics.RaycastNonAlloc(barrel.position, barrel.forward, _rayHits, probe,
                ~PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider col = _rayHits[i].collider;
                if (col == null) continue;
                Transform t = col.transform;
                if (t.IsChildOf(turret.transform)) continue;
                if (t.IsChildOf(ship.transform)) return true;
            }
            return false;
        }

        private static float AimRange(WeaponStation station)
        {
            float range = 0f;
            if (station != null && station.WeaponInfo != null) range = station.WeaponInfo.targetRequirements.maxRange;
            if (range <= 1f) return MinAimDistance;
            return Mathf.Clamp(range * AimRangeFactor, MinAimDistance, MaxAimDistance);
        }

        private WeaponStation SelectedStation(Ship ship)
        {
            if (ship == null || ship.weaponStations == null) return null;
            if (Selected < 0 || Selected >= ship.weaponStations.Count) return null;
            return ship.weaponStations[Selected];
        }

        private Transform StationBarrel(WeaponStation station)
        {
            Turret turret = station != null && station.Turrets != null && station.Turrets.Count > 0 && station.Turrets[0] != null
                ? station.Turrets[0]
                : SightTurret;
            if (turret == null) return null;
            Transform barrel = GameAccess.TurretElevationTransform != null
                ? GameAccess.TurretElevationTransform(turret)
                : null;
            return barrel != null ? barrel : turret.transform;
        }

        public bool AllowsStation(WeaponStation station)
        {
            if (station == null) return true;
            if (_firing) return true;
            if (CurrentGroup != null ? CurrentGroup.Contains(station) : station == CurrentStation) return false;
            bool allowed;
            switch (TurretMode)
            {
                case Mode.Engage:
                    allowed = true;
                    break;
                case Mode.Defense:
                    allowed = IsDefense(station);
                    break;
                default:
                    allowed = false;
                    break;
            }
            if (!allowed) return false;
            WeaponInfo info = station.WeaponInfo;
            if (info != null && !info.missile && !info.bomb && _ship != null && LineOfFireHitsOwnShip(_ship, station))
            {
                return false;
            }
            return true;
        }

        private static bool IsDefense(WeaponStation station)
        {
            if (station == null || station.WeaponInfo == null) return false;
            WeaponInfo info = station.WeaponInfo;
            float range = info.targetRequirements.maxRange;
            if (info.energy) return true;
            if (info.gun && range > 0f && range <= DefenseGunRange) return true;
            if (info.missile && !info.overHorizon && info.targetRequirements.minIR > 0f
                && range > 0f && range <= DefenseMissileRange) return true;
            return false;
        }

        public void AssignTarget(Ship ship, Unit target)
        {
            if (ship == null || target == null) return;
            Lock.Set(ship, target);
        }

        public void ReleaseTarget()
        {
            Lock.Clear();
        }

        public void Release()
        {
            for (int i = 0; i < Manual.Count; i++)
            {
                if (Manual[i] != null) Manual[i].enabled = true;
            }
            Manual.Clear();
            Selected = -1;
            SelectedGroup = -1;
            CurrentGroup = null;
            CurrentStation = null;
            Lock.Clear();
            SelectedMaxRange = 0f;
            SelectedReach = 0f;
            SelectedIsSarh = false;
            _noTargetNotified = false;
        }
    }
}
