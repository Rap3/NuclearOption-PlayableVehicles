using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class BuildingHud
    {
        private sealed class WidgetEntry
        {
            public HudWidget Widget;
            public GameObject[] Objects;
            public bool Failed;
            public bool HiddenByProjectileCam;
        }

        private GameObject _root;
        private Canvas _canvas;
        private RectTransform _rootRect;
        private HudContext _context;
        private readonly List<WidgetEntry> _widgets = new List<WidgetEntry>();

        private GameObject _sight;
        private TextMeshProUGUI _rangeText;

        public void Show(Building building, VehicleCamera view)
        {
            Hide();
            HudStyle.Refresh();
            GameUiLinks.Reset();

            _root = new GameObject("PlayableVehiclesBuildingHud", typeof(RectTransform));
            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _rootRect = (RectTransform)_root.transform;

            _context = new HudContext { Unit = building, View = view };

            AddWidget(new UnitMarkersWidget());
            AddWidget(new HitMarkerWidget());
            AddWidget(new HitDirectionWidget());
            AddWidget(new OpticWidget());
            AddWidget(new ProjectileCamWidget());
            AddWidget(new CompassWidget());
            AddWidget(new LockWidget());
            AddWidget(new WeaponListWidget());
            AddWidget(new MissileWarningWidget());

            GameHudParts.TurretCrosshair crosshair = GameHudParts.Crosshair(_rootRect);
            if (crosshair != null && crosshair.Root != null)
            {
                _sight = crosshair.Root.gameObject;
                RectTransform rect = crosshair.Root;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                if (crosshair.Circle != null) crosshair.Circle.enabled = false;
            }

            _rangeText = HudStyle.CreateText("Range", _rootRect, new Vector2(0.5f, 0.5f), new Vector2(90f, -24f),
                new Vector2(160f, 20f), 12f, TextAlignmentOptions.Left);
            _rangeText.text = "";
        }

        public void Tick()
        {
            if (_root == null || _context == null) return;

            for (int i = 0; i < _widgets.Count; i++)
            {
                WidgetEntry entry = _widgets[i];
                if (entry.Failed) continue;
                try
                {
                    entry.Widget.Tick(_context);
                }
                catch (Exception e)
                {
                    Disable(entry, "Tick", e);
                }
            }

            Camera camera = _context.View != null && _context.View.CurrentCamera != null
                ? _context.View.CurrentCamera
                : Camera.main;
            bool visible = ModConfig.ShowOverlay.Value && !GameplayUI.GameIsPaused && !DynamicMap.mapMaximized && camera != null;
            if (_root.activeSelf != visible) _root.SetActive(visible);
            if (!visible) return;

            _context.Camera = camera;
            _context.ScaleFactor = _canvas != null && _canvas.scaleFactor > 0.01f ? _canvas.scaleFactor : 1f;

            bool projectileCam = ProjectileCam.IsActive;
            bool showSight = !projectileCam;
            if (_sight != null && _sight.activeSelf != showSight) _sight.SetActive(showSight);
            if (_rangeText != null)
            {
                if (_rangeText.gameObject.activeSelf != showSight) _rangeText.gameObject.SetActive(showSight);
                if (showSight && _context.Unit is Building b)
                {
                    BuildingWeapons w = BuildingSession.Weapons;
                    if (w != null)
                    {
                        float dist = w.AimDistance;
                        WeaponStation st = w.CurrentStation(b);
                        string name = st != null && st.WeaponInfo != null ? st.WeaponInfo.shortName : "";
                        bool outOfReach = w.SelectedReach > 1f && dist > w.SelectedReach;
                        bool outOfRange = w.SelectedMaxRange > 1f && dist > w.SelectedMaxRange;
                        string status = outOfReach ? "  OUT OF REACH" : outOfRange ? "  OUT OF RANGE" : "";
                        _rangeText.text = name + "  " + Mathf.RoundToInt(dist) + "m" + status;
                        _rangeText.color = (outOfReach || outOfRange) ? HudStyle.Alert : HudStyle.Normal;
                    }
                }
            }

            for (int i = 0; i < _widgets.Count; i++)
            {
                WidgetEntry entry = _widgets[i];
                if (entry.Failed) continue;
                if (projectileCam && !entry.Widget.VisibleInProjectileCam)
                {
                    for (int o = 0; o < entry.Objects.Length; o++)
                    {
                        GameObject obj = entry.Objects[o];
                        if (obj != null && obj.activeSelf) obj.SetActive(false);
                    }
                    entry.HiddenByProjectileCam = true;
                    continue;
                }
                if (entry.HiddenByProjectileCam)
                {
                    entry.HiddenByProjectileCam = false;
                    for (int o = 0; o < entry.Objects.Length; o++)
                    {
                        GameObject obj = entry.Objects[o];
                        if (obj != null && !obj.activeSelf) obj.SetActive(true);
                    }
                }
                try
                {
                    entry.Widget.Refresh(_context);
                }
                catch (Exception e)
                {
                    Disable(entry, "Refresh", e);
                }
            }
        }

        private static void Disable(WidgetEntry entry, string stage, Exception e)
        {
            entry.Failed = true;
            ModLog.Warning("BuildingHUD: widget " + entry.Widget.GetType().Name + " failed in " + stage + ", disabled until exit: " + e.Message);
            foreach (GameObject obj in entry.Objects)
            {
                try
                {
                    if (obj != null) obj.SetActive(false);
                }
                catch { }
            }
        }

        public void Hide()
        {
            for (int i = 0; i < _widgets.Count; i++)
            {
                try { _widgets[i].Widget.Dispose(); } catch { }
            }
            _widgets.Clear();
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
                _root = null;
            }
            _canvas = null;
            _rootRect = null;
            _context = null;
            _sight = null;
            _rangeText = null;
        }

        private void AddWidget(HudWidget widget)
        {
            int firstChild = _rootRect.childCount;
            try
            {
                widget.Build(_rootRect, _context);
                var objs = new GameObject[_rootRect.childCount - firstChild];
                for (int i = 0; i < objs.Length; i++) objs[i] = _rootRect.GetChild(firstChild + i).gameObject;
                _widgets.Add(new WidgetEntry { Widget = widget, Objects = objs });
            }
            catch (Exception e)
            {
                ModLog.Warning("BuildingHUD: widget " + widget.GetType().Name + " failed to build: " + e.Message);
                try { widget.Dispose(); } catch { }
                for (int i = _rootRect.childCount - 1; i >= firstChild; i--)
                {
                    UnityEngine.Object.Destroy(_rootRect.GetChild(i).gameObject);
                }
            }
        }
    }
}
