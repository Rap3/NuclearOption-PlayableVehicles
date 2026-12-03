using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class LockWidget : HudWidget
    {
        private const float BoxSize = 56f;
        private const float ShipBoxSize = 72f;
        private const float CornerLength = 14f;
        private const float LineWidth = 2f;
        private const float MinLeadPixels = 6f;

        private sealed class SarhMark
        {
            public RectTransform Rect;
            public Image Box;
            public TextMeshProUGUI Label;
        }

        private RectTransform _root;
        private RectTransform _box;
        private RectTransform _lead;
        private TextMeshProUGUI _label;
        private Image[] _boxLines;
        private Image _boxSprite;
        private Image[] _leadLines;
        private Unit _labelTarget;
        private string _labelName;
        private readonly DistanceText _labelDistance = new DistanceText();
        private string _labelDistanceShown;
        private string _labelSarhShown;
        private string _labelText;

        private readonly List<SarhMark> _sarhPool = new List<SarhMark>();
        private readonly List<Unit> _guidedTargets = new List<Unit>();

        private static Sprite _hexagonLock;

        public override void Build(RectTransform root, HudContext context)
        {
            _root = root;
            bool ship = context.Ship != null;
            float boxSize = ship ? ShipBoxSize : BoxSize;
            _box = HudStyle.CreateRect("LockBox", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(boxSize, boxSize));
            float h = boxSize / 2f;
            float c = CornerLength / 2f;
            if (ship)
            {
                _boxSprite = HudStyle.CreateImage("TargetBox", _box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(boxSize, boxSize), HudStyle.Alert);
                _boxSprite.sprite = HexagonLockSprite();
                _boxSprite.preserveAspect = true;
                _boxLines = new Image[] { _boxSprite };
            }
            else
            {
                Sprite targetSprite = GameAssets.i != null ? GameAssets.i.targetUnitSprite : null;
                if (targetSprite != null)
                {
                    _boxSprite = HudStyle.CreateImage("TargetBox", _box, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BoxSize, BoxSize), HudStyle.Alert);
                    _boxSprite.sprite = targetSprite;
                    _boxSprite.preserveAspect = true;
                    _boxLines = new Image[] { _boxSprite };
                }
                else _boxLines = new[]
                {
                    Line(_box, new Vector2(-h + c, h), new Vector2(CornerLength, LineWidth)),
                    Line(_box, new Vector2(-h, h - c), new Vector2(LineWidth, CornerLength)),
                    Line(_box, new Vector2(h - c, h), new Vector2(CornerLength, LineWidth)),
                    Line(_box, new Vector2(h, h - c), new Vector2(LineWidth, CornerLength)),
                    Line(_box, new Vector2(-h + c, -h), new Vector2(CornerLength, LineWidth)),
                    Line(_box, new Vector2(-h, -h + c), new Vector2(LineWidth, CornerLength)),
                    Line(_box, new Vector2(h - c, -h), new Vector2(CornerLength, LineWidth)),
                    Line(_box, new Vector2(h, -h + c), new Vector2(LineWidth, CornerLength)),
                };
            }

            _label = HudStyle.CreateText("LockLabel", _box, new Vector2(0.5f, 1f), new Vector2(0f, 22f), new Vector2(320f, 40f),
                16f, TextAlignmentOptions.Bottom);

            _lead = HudStyle.CreateRect("Lead", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            _lead.localEulerAngles = new Vector3(0f, 0f, 45f);
            _leadLines = new[]
            {
                Line(_lead, new Vector2(0f, 8f), new Vector2(16f, LineWidth)),
                Line(_lead, new Vector2(0f, -8f), new Vector2(16f, LineWidth)),
                Line(_lead, new Vector2(-8f, 0f), new Vector2(LineWidth, 16f)),
                Line(_lead, new Vector2(8f, 0f), new Vector2(LineWidth, 16f)),
            };

            _box.gameObject.SetActive(false);
            _lead.gameObject.SetActive(false);
        }

        private static Image Line(RectTransform parent, Vector2 position, Vector2 size)
        {
            return HudStyle.CreateImage("Line", parent, new Vector2(0.5f, 0.5f), position, size, HudStyle.Alert);
        }

        private static Sprite HexagonLockSprite()
        {
            if (_hexagonLock != null) return _hexagonLock;
            Texture2D tex = HudStyle.CreateHexCornersTexture(128, 3f);
            _hexagonLock = Sprite.Create(tex, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f));
            return _hexagonLock;
        }

        public override void Refresh(HudContext context)
        {
            Camera camera = context.Camera;
            Unit target = context.Ship != null
                ? (ShipSession.Weapons != null ? ShipSession.Weapons.Target : null)
                : context.Unit is Building
                    ? (BuildingSession.Weapons != null ? BuildingSession.Weapons.Target : null)
                    : context.Turrets != null ? context.Turrets.LockedTarget : null;

            if (context.Ship != null || context.Turrets == null) RefreshSarhMarkers(context.Ship, camera, target);

            if (target == null)
            {
                SetActive(_box, false);
                SetActive(_lead, false);
                return;
            }

            if (camera == null) return;
            Vector3 targetPoint = TargetLock.AimPoint(target);
            Vector3 targetScreen = camera.WorldToScreenPoint(targetPoint);
            bool targetVisible = targetScreen.z > 0f;
            SetActive(_box, targetVisible);
            if (targetVisible)
            {
                _box.position = new Vector3(targetScreen.x, targetScreen.y, 0f);
                float distance = Vector3.Distance(context.Unit.transform.position, targetPoint);
                string reading = _labelDistance.Get(distance);
                string sarhStatus = context.Ship != null ? SarhStatus(context.Ship, target) : "";
                if (_labelText == null || target != _labelTarget || target.unitName != _labelName
                    || !ReferenceEquals(reading, _labelDistanceShown) || !ReferenceEquals(sarhStatus, _labelSarhShown))
                {
                    _labelTarget = target;
                    _labelName = target.unitName;
                    _labelDistanceShown = reading;
                    _labelSarhShown = sarhStatus;
                    _labelText = sarhStatus.Length > 0
                        ? _labelName + "\n<size=80%>TGT LOCKED  " + reading + "  [" + sarhStatus + "]</size>"
                        : _labelName + "\n<size=80%>TGT LOCKED  " + reading + "</size>";
                    _label.text = _labelText;
                }
                Color color = RangeColor(context, target, targetPoint);
                _label.color = color;
                SetColor(_boxLines, color);
            }

            if (context.Ship != null)
            {
                SetActive(_lead, false);
                return;
            }
            bool hasLead = context.Unit is Building
                ? (BuildingSession.Weapons != null && BuildingSession.Weapons.HasLead)
                : context.Turrets != null;
            if (!hasLead)
            {
                SetActive(_lead, false);
                return;
            }
            Vector3 leadWorld = context.Unit is Building ? BuildingSession.Weapons.LeadPoint : context.Turrets.LeadPoint;
            Vector3 leadScreen = camera.WorldToScreenPoint(leadWorld);
            bool leadVisible = targetVisible && leadScreen.z > 0f
                && Vector2.Distance(new Vector2(leadScreen.x, leadScreen.y), new Vector2(targetScreen.x, targetScreen.y)) >= MinLeadPixels;
            SetActive(_lead, leadVisible);
            if (leadVisible)
            {
                _lead.position = new Vector3(leadScreen.x, leadScreen.y, 0f);
                SetColor(_leadLines, RangeColor(context, target, targetPoint));
            }
        }

        private static string SarhStatus(Ship ship, Unit target)
        {
            ShipWeapons weapons = ShipSession.Weapons;
            if (weapons == null || ship == null || target == null) return "";
            if (weapons.IsGuiding(ship, target)) return "GUIDING";
            string warning = weapons.SarhRadarWarning(ship);
            if (warning != null) return warning;
            if (weapons.SelectedIsSarh && !weapons.OwnRadarSees(ship, target)) return "NO RADAR";
            return "";
        }

        private void RefreshSarhMarkers(Ship ship, Camera camera, Unit primaryTarget)
        {
            ShipWeapons weapons = ShipSession.Weapons;
            int used = 0;
            if (weapons != null && camera != null && _root != null)
            {
                weapons.CollectGuidedTargets(ship, _guidedTargets);
                for (int i = 0; i < _guidedTargets.Count; i++)
                {
                    Unit guided = _guidedTargets[i];
                    if (guided == null || guided == primaryTarget) continue;
                    Vector3 screen = camera.WorldToScreenPoint(TargetLock.AimPoint(guided));
                    if (screen.z <= 0f) continue;

                    SarhMark mark = AcquireSarhMark(used++);
                    if (!mark.Rect.gameObject.activeSelf) mark.Rect.gameObject.SetActive(true);
                    mark.Rect.position = new Vector3(screen.x, screen.y, 0f);
                }
            }
            for (int i = used; i < _sarhPool.Count; i++)
            {
                if (_sarhPool[i].Rect.gameObject.activeSelf) _sarhPool[i].Rect.gameObject.SetActive(false);
            }
        }

        private SarhMark AcquireSarhMark(int index)
        {
            if (index < _sarhPool.Count) return _sarhPool[index];
            float size = ShipBoxSize * 0.8f;
            RectTransform rect = HudStyle.CreateRect("SarhLockBox", _root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            Image box = HudStyle.CreateImage("SarhBox", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), HudStyle.Normal);
            box.sprite = HexagonLockSprite();
            box.preserveAspect = true;
            TextMeshProUGUI label = HudStyle.CreateText("SarhLabel", rect, new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(140f, 22f),
                13f, TextAlignmentOptions.Bottom);
            label.color = HudStyle.Normal;
            label.text = "SARH";
            var mark = new SarhMark { Rect = rect, Box = box, Label = label };
            _sarhPool.Add(mark);
            return mark;
        }

        private static Color RangeColor(HudContext context, Unit target, Vector3 targetPoint)
        {
            if (context.Unit is Building)
            {
                BuildingWeapons bw = BuildingSession.Weapons;
                float distance = Vector3.Distance(context.Unit.transform.position, targetPoint);
                bool outOfReach = bw != null && bw.SelectedReach > 1f && distance > bw.SelectedReach;
                bool outOfRange = bw != null && bw.SelectedMaxRange > 1f && distance > bw.SelectedMaxRange;
                return (outOfReach || outOfRange) ? HudStyle.Alert : HudStyle.Warning;
            }
            if (context.Ship != null || context.Turrets == null)
            {
                ShipWeapons weapons = ShipSession.Weapons;
                float distance = Vector3.Distance(context.Unit.transform.position, targetPoint);
                bool outOfReach = weapons != null && weapons.SelectedReach > 1f && distance > weapons.SelectedReach;
                bool outOfRange = weapons != null && weapons.SelectedMaxRange > 1f && distance > weapons.SelectedMaxRange;
                if (outOfReach || outOfRange) return HudStyle.Alert;
                if (weapons != null && weapons.SarhRadarWarning(context.Ship) != null) return HudStyle.Alert;
                if (weapons != null && weapons.IsGuiding(context.Ship, target)) return HudStyle.Normal;
                return HudStyle.Warning;
            }
            TurretController turrets = context.Turrets;
            bool bad = turrets != null && (turrets.Range == TurretController.RangeState.OutOfReach
                || turrets.Range == TurretController.RangeState.BeyondMaxRange);
            return bad ? HudStyle.Alert : HudStyle.Warning;
        }

        private static void SetActive(RectTransform rect, bool active)
        {
            if (rect.gameObject.activeSelf != active) rect.gameObject.SetActive(active);
        }

        private static void SetColor(Image[] lines, Color color)
        {
            foreach (Image line in lines)
            {
                line.color = color;
            }
        }
    }
}
