using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class ShipFireControlPanel
    {
        private static readonly Vector2 Size = new Vector2(512f, 440f);
        private const float ListTop = 56f;
        private const float ListBottom = 222f;
        private const float RefreshInterval = 0.5f;

        private static VanillaWindow _window;
        private static VanillaWindow.Row _row;
        private static TMP_Text _target;
        private static TMP_Text _range;
        private static TMP_Text _line3;
        private static TMP_Text _line3Label;
        private static TMP_Text _line4;
        private static TMP_Text _line4Label;
        private static TMP_Text _status;

        private static FireMissionKind _kind;
        private static Unit _shownTarget;
        private static ArtillerySolver.Solution _solution;
        private static float _nextRefresh;

        public static bool IsOpen => _window != null && _window.IsOpen;

        public static void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            if (!ShipSession.IsActive || ShipSession.Ship == null) return;
            FireMissionKind kind = FireMissions.KindOfForShip(ShipSession.Weapons.CurrentStation);
            if (kind == FireMissionKind.None)
            {
                ModLog.Notify("Fire control: select a missile or main gun (90mm+)");
                return;
            }
            if ((_window == null || !_window.Alive) && !Build())
            {
                ModLog.Notify("Fire control is not available: game menu not found");
                return;
            }

            SetKind(kind);
            _window.Show();
            FireControlMap.Open(_window.Rect);
            Tick();
        }

        public static void Close()
        {
            _window?.Hide();
            FireControlMap.Close();
        }

        public static void Reset()
        {
            _window = null;
            _row = null;
            _target = null;
            _range = null;
            _line3 = null;
            _line3Label = null;
            _line4 = null;
            _line4Label = null;
            _status = null;
            _kind = FireMissionKind.None;
            _shownTarget = null;
            _solution = default;
            _nextRefresh = 0f;
            FireControlMap.Reset();
        }

        public static void Tick()
        {
            if (!IsOpen) return;

            Ship ship = ShipSession.IsActive ? ShipSession.Ship : null;
            WeaponStation station = ShipSession.Weapons != null ? ShipSession.Weapons.CurrentStation : null;
            FireMissionKind kind = FireMissions.KindOfForShip(station);
            if (ship == null || ship.disabled || kind == FireMissionKind.None)
            {
                Close();
                return;
            }
            if (kind != _kind) SetKind(kind);
            FireControlMap.Tick(_window.Rect);

            Unit target = FindTarget(ship);
            if (target != _shownTarget || Time.unscaledTime >= _nextRefresh)
            {
                _shownTarget = target;
                _nextRefresh = Time.unscaledTime + RefreshInterval;
                if (target == null) _solution = default;
                else if (kind == FireMissionKind.Artillery)
                {
                    Turret turret = ShipSession.Weapons != null ? ShipSession.Weapons.SightTurret : null;
                    Vector3 muzzle = turret != null ? turret.transform.position : ship.transform.position;
                    _solution = ArtillerySolver.Solve(turret, station.WeaponInfo, muzzle, TargetLock.AimPoint(target), FireMode.Low);
                }
                else _solution = FireMissions.Check(kind, ship, station, target);
                _row.State = -1;
            }

            bool ready = target != null && _solution.Status == ArtillerySolver.Status.Ready;
            UpdateRow(_row, WeaponCaption(station), target, _solution);

            _line3.text = _kind == FireMissionKind.Ballistic ? WarheadText(station)
                : _kind == FireMissionKind.Artillery ? (ready ? _solution.Elevation.ToString("F1") + "°" : "-")
                : target != null ? UnitConverter.AltitudeReading(target.radarAlt) : "-";
            _line4.text = station != null ? AmmoSync.Of(ShipSession.Ship, station).Ammo + " / " + station.FullAmmo : "-";

            _target.text = target != null ? target.unitName : "-";
            _range.text = target != null ? UnitConverter.DistanceReading(_solution.Range) : "-";
            _status.text = StatusText(target, _solution);

            _window.Confirm.interactable = ready;
            _window.SetButtonText(_window.Cancel, ShipSession.Weapons.Target != null ? "CEASE FIRE" : "CANCEL");
        }

        private static void SetKind(FireMissionKind kind)
        {
            _kind = kind;
            _shownTarget = null;
            _nextRefresh = 0f;
            _row.State = -1;
            _line3Label.text = kind == FireMissionKind.Ballistic ? "Warhead:"
                : kind == FireMissionKind.Artillery ? "Elevation:" : "Target altitude:";
            _line4Label.text = kind == FireMissionKind.Artillery ? "Ammo:" : "Missiles:";
        }

        private static void UpdateRow(VanillaWindow.Row row, string caption, Unit target, in ArtillerySolver.Solution solution)
        {
            bool available = target != null && solution.Status == ArtillerySolver.Status.Ready;
            int state = (available ? 1 : 0) | ((int)solution.Status << 2);
            if (state == row.State) return;
            row.State = state;

            row.Label.text = caption;
            string reason = target == null || available ? null : " ( " + Reason(solution.Status) + " )";
            VanillaWindow.SetRowState(row, target == null || available, reason);
        }

        private static string WeaponCaption(WeaponStation station)
        {
            WeaponInfo info = station != null ? station.WeaponInfo : null;
            return info != null && !string.IsNullOrEmpty(info.weaponName) ? info.weaponName.ToUpperInvariant() : "MISSILE";
        }

        private static string WarheadText(WeaponStation station)
        {
            WeaponInfo info = station != null ? station.WeaponInfo : null;
            if (info != null && info.nuclear) return "Nuclear";
            MissileLauncher launcher = FireMissions.Launcher(station);
            return launcher != null && launcher.missile != null ? launcher.missile.unitName : "-";
        }

        private static string Reason(ArtillerySolver.Status status)
        {
            switch (status)
            {
                case ArtillerySolver.Status.ElevationLimit: return "Beyond elevation limits";
                case ArtillerySolver.Status.TooClose: return "Too close";
                case ArtillerySolver.Status.NotAirborne: return "Not an air target";
                case ArtillerySolver.Status.AltitudeLimit: return "Target too high";
                case ArtillerySolver.Status.NoRadar: return "No radar link";
                case ArtillerySolver.Status.NoLineOfSight: return "No line of sight";
                default: return "Out of range";
            }
        }

        private static string StatusText(Unit target, in ArtillerySolver.Solution solution)
        {
            if (ShipSession.Weapons.Target != null && ShipSession.Weapons.Target == target) return "TARGET ASSIGNED - FIRE TO LAUNCH";
            if (target == null) return _kind == FireMissionKind.AirDefense ? "SELECT AN AIR TARGET ON THE MAP" : "SELECT A TARGET ON THE MAP";
            if (solution.Status == ArtillerySolver.Status.Ready) return "READY TO LAUNCH";
            if (solution.Status == ArtillerySolver.Status.NoRadar) return "NO RADAR LINK - NEED RADAR WITHIN 300 M";
            return Reason(solution.Status).ToUpperInvariant();
        }

        private static void Engage()
        {
            if (_shownTarget == null) return;
            if (_solution.Status != ArtillerySolver.Status.Ready) return;

            ShipSession.Weapons.AssignTarget(ShipSession.Ship, _shownTarget);
            ModLog.Notify("Fire mission: " + _shownTarget.unitName + ", " + UnitConverter.DistanceReading(_solution.Range) + ". Fire to launch");
            Close();
        }

        private static void CancelOrCeaseFire()
        {
            if (ShipSession.Weapons.Target != null) ShipSession.Weapons.ReleaseTarget();
            Close();
        }

        private static Unit FindTarget(Ship ship)
        {
            FactionHQ hq = ship.NetworkHQ;
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null && map.selectedIcons != null)
            {
                for (int i = map.selectedIcons.Count - 1; i >= 0; i--)
                {
                    if (map.selectedIcons[i] is UnitMapIcon icon && IsTarget(icon.unit, hq)) return icon.unit;
                }
            }

            if (IsTarget(ShipSession.Weapons.Target, hq)) return ShipSession.Weapons.Target;

            CombatHUD combatHud = SceneSingleton<CombatHUD>.i;
            List<Unit> targets = combatHud != null ? combatHud.GetTargetList() : null;
            if (targets != null)
            {
                for (int i = targets.Count - 1; i >= 0; i--)
                {
                    if (IsTarget(targets[i], hq)) return targets[i];
                }
            }
            return null;
        }

        private static bool IsTarget(Unit unit, FactionHQ hq)
        {
            if (unit == null || unit.disabled || (hq != null && unit.NetworkHQ == hq)) return false;
            bool air = unit is Aircraft || unit is Missile;
            return _kind == FireMissionKind.AirDefense ? air : !air;
        }

        private static bool Build()
        {
            _window = VanillaWindow.Create("ShipFireControlPanel", "FIRE CONTROL", Size, new Vector2(1f, 0.5f), new Vector2(-40f, 0f),
                ListTop, ListBottom, false);
            if (_window == null) return false;

            _target = _window.AddLine("Target:", 192f);
            _range = _window.AddLine("Range:", 164f);
            _line3 = _window.AddLine("Warhead:", 136f, out _line3Label);
            _line4 = _window.AddLine("Missiles:", 108f, out _line4Label);
            _status = _window.AddLine("", 80f);
            _status.rectTransform.sizeDelta = new Vector2(440f, _status.rectTransform.sizeDelta.y);
            _status.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _status.fontSizeMax = _status.fontSize;
            _status.fontSizeMin = _status.fontSize * 0.6f;
            _status.enableAutoSizing = true;

            _row = _window.AddRow("MISSILE", null, null);
            if (_row == null)
            {
                _window.Destroy();
                _window = null;
                return false;
            }

            _window.SetButtonText(_window.Confirm, "ENGAGE");
            _window.Confirm.onClick.AddListener(Engage);
            _window.Cancel.onClick.AddListener(CancelOrCeaseFire);
            return true;
        }
    }
}
