using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class ShipHud
    {
        private sealed class WidgetEntry
        {
            public HudWidget Widget;
            public GameObject[] Objects;
            public bool Failed;
        }

        private GameObject _root;
        private Canvas _canvas;
        private RectTransform _rootRect;
        private HudContext _context;
        private readonly List<WidgetEntry> _widgets = new List<WidgetEntry>();

        private GameObject _sight;
        private GameObject _sightFallback;
        private GameObject _rangeBlock;
        private TextMeshProUGUI _rangeValue;
        private TextMeshProUGUI _rangeStatus;
        private TextMeshProUGUI _weaponName;

        private TextMeshProUGUI _rotText;
        private float _lastHeading = float.NaN;
        private float _lastHeadingTime;
        private float _turnRate;
        private int _shownRate = int.MinValue;
        private int _shownRange = int.MinValue;

        public void Show(Ship ship, VehicleCamera view)
        {
            Hide();
            HudStyle.Refresh();
            GameUiLinks.Reset();

            _root = new GameObject("PlayableVehiclesShipHud", typeof(RectTransform));
            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _root.AddComponent<HudOverlay>();
            _rootRect = (RectTransform)_root.transform;

            _context = new HudContext { Unit = ship, Ship = ship, View = view };

            AddWidget(new UnitMarkersWidget());
            AddWidget(new HitMarkerWidget());
            AddWidget(new HitDirectionWidget());
            AddWidget(new CompassWidget());
            AddWidget(new LockWidget());
            AddWidget(new WeaponListWidget());
            AddWidget(new ShipSpeedWidget());
            AddWidget(new ShipHintWidget());
            AddWidget(new ProjectileCamWidget());
            AddWidget(new ShipStatusWidget());
            AddWidget(new SupplyWidget());
            AddWidget(new MissileWarningWidget());

            BuildRot();
            BuildSight();
        }

        private void BuildRot()
        {
            _rotText = HudStyle.CreateText("TurnRate", _rootRect, new Vector2(0.5f, 1f), new Vector2(0f, -128f),
                new Vector2(220f, 18f), 12f, TextAlignmentOptions.Center);
            _rotText.text = "ROT 0.0\u00b0/s";
        }

        private void BuildSight()
        {
            GameHudParts.TurretCrosshair crosshair = GameHudParts.Crosshair(_rootRect);
            if (crosshair != null && crosshair.Root != null)
            {
                _sight = crosshair.Root.gameObject;
                RectTransform rect = crosshair.Root;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                if (crosshair.Circle != null) crosshair.Circle.enabled = false;
                if (crosshair.Readiness != null) crosshair.Readiness.enabled = false;
                _sight.SetActive(false);
            }
            else
            {
                _sightFallback = new GameObject("ShipSight", typeof(RectTransform));
                var root = (RectTransform)_sightFallback.transform;
                root.SetParent(_rootRect, false);
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.pivot = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = Vector2.zero;
                root.sizeDelta = Vector2.zero;
                HudStyle.CreateImage("H", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 34f), HudStyle.Normal);
                HudStyle.CreateImage("V", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 2f), HudStyle.Normal);
                _sightFallback.SetActive(false);
            }

            _rangeBlock = new GameObject("RangeBlock", typeof(RectTransform));
            var block = (RectTransform)_rangeBlock.transform;
            block.SetParent(_rootRect, false);
            block.anchorMin = block.anchorMax = new Vector2(0.5f, 0.5f);
            block.pivot = new Vector2(0f, 0.5f);
            block.anchoredPosition = new Vector2(86f, 0f);
            block.sizeDelta = new Vector2(320f, 90f);

            HudStyle.CreateText("Label", block, new Vector2(0f, 1f), new Vector2(0f, -6f), new Vector2(120f, 14f),
                11f, TextAlignmentOptions.MidlineLeft).text = "RANGE";
            _rangeValue = HudStyle.CreateText("Value", block, new Vector2(0f, 1f), new Vector2(0f, -34f),
                new Vector2(240f, 36f), 30f, TextAlignmentOptions.MidlineLeft);
            _rangeStatus = HudStyle.CreateText("Status", block, new Vector2(0f, 1f), new Vector2(0f, -60f),
                new Vector2(300f, 18f), 13f, TextAlignmentOptions.MidlineLeft);
            _weaponName = HudStyle.CreateText("Weapon", block, new Vector2(0f, 1f), new Vector2(0f, -78f),
                new Vector2(300f, 16f), 11f, TextAlignmentOptions.MidlineLeft);
            _weaponName.color = HudStyle.Dim;
            foreach (TextMeshProUGUI text in block.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.rectTransform.pivot = new Vector2(0f, 1f);
            }
            _rangeBlock.SetActive(false);
        }

        public void Hide()
        {
            foreach (WidgetEntry entry in _widgets)
            {
                try
                {
                    entry.Widget.Dispose();
                }
                catch (System.Exception e)
                {
                    ModLog.Warning("Ship HUD: widget " + entry.Widget.GetType().Name + " failed to dispose: " + e);
                }
            }
            _widgets.Clear();
            _context = null;

            if (_root != null) Object.Destroy(_root);
            _root = null;
            _rootRect = null;
            _canvas = null;
            _sight = null;
            _sightFallback = null;
            _rangeBlock = null;
            _rotText = null;
            _lastHeading = float.NaN;
            _turnRate = 0f;
            _shownRate = _shownRange = int.MinValue;
            GameUiLinks.Reset();
        }

        private void AddWidget(HudWidget widget)
        {
            int firstChild = _rootRect.childCount;
            try
            {
                widget.Build(_rootRect, _context);
            }
            catch (System.Exception e)
            {
                ModLog.Warning("Ship HUD: widget " + widget.GetType().Name + " failed to build, skipped: " + e);
                try
                {
                    widget.Dispose();
                }
                catch (System.Exception disposeError)
                {
                    ModLog.Warning("Ship HUD: widget " + widget.GetType().Name + " failed to dispose: " + disposeError);
                }
                for (int i = _rootRect.childCount - 1; i >= firstChild; i--)
                {
                    Object.Destroy(_rootRect.GetChild(i).gameObject);
                }
                return;
            }

            var objects = new GameObject[_rootRect.childCount - firstChild];
            for (int i = 0; i < objects.Length; i++) objects[i] = _rootRect.GetChild(firstChild + i).gameObject;
            _widgets.Add(new WidgetEntry { Widget = widget, Objects = objects });
        }

        private static void DisableWidget(WidgetEntry entry, string stage, System.Exception e)
        {
            entry.Failed = true;
            ModLog.Warning("Ship HUD: widget " + entry.Widget.GetType().Name + " failed in " + stage
                + ", disabled until exit: " + e);
            foreach (GameObject obj in entry.Objects)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        private void TickWidgets()
        {
            if (_context == null) return;
            for (int i = 0; i < _widgets.Count; i++)
            {
                WidgetEntry entry = _widgets[i];
                if (entry.Failed) continue;
                try
                {
                    entry.Widget.Tick(_context);
                }
                catch (System.Exception e)
                {
                    DisableWidget(entry, "Tick", e);
                }
            }
        }

        public void Refresh(Ship ship, VehicleCamera view)
        {
            if (_root == null || ship == null) return;

            if (_context != null)
            {
                _context.Unit = ship;
                _context.Ship = ship;
                _context.View = view;
                _context.Camera = view != null && view.CurrentCamera != null ? view.CurrentCamera : Camera.main;
                _context.ScaleFactor = HudOverlay.Align(_canvas);
                TickWidgets();
            }

            bool visible = ModConfig.ShowOverlay.Value && !GameplayUI.GameIsPaused && !DynamicMap.mapMaximized;
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible) return;

            for (int i = 0; i < _widgets.Count; i++)
            {
                WidgetEntry entry = _widgets[i];
                if (entry.Failed) continue;
                try
                {
                    entry.Widget.Refresh(_context);
                }
                catch (System.Exception e)
                {
                    DisableWidget(entry, "Refresh", e);
                }
            }

            RefreshRot(ship);
            RefreshSight(view);
        }

        private void RefreshRot(Ship ship)
        {
            float heading = ship.transform.eulerAngles.y;
            float now = Time.unscaledTime;
            if (!float.IsNaN(_lastHeading) && now > _lastHeadingTime)
            {
                float dt = now - _lastHeadingTime;
                if (dt > 0.5f) _turnRate = 0f;
                else _turnRate = Mathf.Lerp(_turnRate, Mathf.DeltaAngle(_lastHeading, heading) / dt, 1f - Mathf.Exp(-6f * dt));
            }
            _lastHeading = heading;
            _lastHeadingTime = now;
            int rate = Mathf.RoundToInt(_turnRate * 10f);
            if (_rotText != null && rate != _shownRate)
            {
                _shownRate = rate;
                _rotText.text = "ROT " + (rate / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "\u00b0/s";
            }
        }

        private void RefreshSight(VehicleCamera view)
        {
            ShipWeapons weapons = ShipSession.Weapons;
            bool show = weapons != null && weapons.HasSight && view != null && view.IsZoomed;
            if (_sight != null && _sight.activeSelf != show) _sight.SetActive(show);
            if (_sightFallback != null && _sightFallback.activeSelf != show) _sightFallback.SetActive(show);
            if (_rangeBlock != null && _rangeBlock.activeSelf != show) _rangeBlock.SetActive(show);
            if (!show || weapons == null) return;

            Ship ship = _context != null ? _context.Ship : null;
            string sarhWarning = weapons.SarhRadarWarning(ship);
            bool guiding = sarhWarning == null && weapons.Target != null && weapons.IsGuiding(ship, weapons.Target);
            bool outOfReach = weapons.SelectedReach > 1f && weapons.AimDistance > weapons.SelectedReach;
            bool outOfRange = weapons.SelectedMaxRange > 1f && weapons.AimDistance > weapons.SelectedMaxRange;
            if (_rangeValue != null)
            {
                int range = weapons.AimDistance > 1f ? Mathf.RoundToInt(weapons.AimDistance * 0.1f) : -1;
                if (range != _shownRange)
                {
                    _shownRange = range;
                    _rangeValue.text = range >= 0 ? FormatKm(range * 10f) : "---";
                }
                _rangeValue.color = sarhWarning != null || outOfReach || outOfRange ? HudStyle.Alert : HudStyle.Normal;
            }
            if (_rangeStatus != null)
            {
                if (sarhWarning != null)
                {
                    _rangeStatus.text = sarhWarning;
                    _rangeStatus.color = HudStyle.Alert;
                }
                else if (guiding)
                {
                    _rangeStatus.text = "GUIDING...";
                    _rangeStatus.color = HudStyle.Normal;
                }
                else
                {
                    _rangeStatus.text = outOfReach ? "OUT OF REACH " + FormatKm(weapons.SelectedReach)
                        : outOfRange ? "OUT OF RANGE " + FormatKm(weapons.SelectedMaxRange)
                        : "IN RANGE";
                    _rangeStatus.color = _rangeValue != null ? _rangeValue.color : HudStyle.Normal;
                }
            }
            if (_weaponName != null) _weaponName.text = weapons.SelectedName;
        }

        private static string FormatKm(float meters)
        {
            return (meters / 1000f).ToString("0.00", CultureInfo.InvariantCulture) + " km";
        }
    }
}
