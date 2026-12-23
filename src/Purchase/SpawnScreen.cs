using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal static class SpawnScreen
    {
        public enum Mode
        {
            Air,
            Ground,
            Naval
        }

        private const int SortingOrder = 1000;
        private static readonly Vector2 ButtonSize = new Vector2(200f, 44f);
        private const float ButtonsTop = 30f;
        private const float ButtonsGap = 150f;

        private const string SelectDepotText = "Select Vehicle Depot or Airbase...";
        private const string SelectShipText = "Select Ship or Naval Base...";
        private const string SelectVehicleText = "SELECT VEHICLE";
        private const string SelectShipButtonText = "SELECT SHIP";

        private static readonly Color Selected = new Color32(0x40, 0x80, 0x40, 0xFF);
        private static readonly Color Unselected = new Color32(0x2E, 0x32, 0x38, 0xF0);

        public static Mode Current { get; private set; } = Mode.Air;
        public static bool GroundMode => Current == Mode.Ground;
        public static bool NavalMode => Current == Mode.Naval;
        public static bool Driving => VehicleSession.IsActive || ShipSession.IsActive;

        private static GameObject _canvas;
        private static Button _air;
        private static Button _ground;
        private static Button _naval;
        private static PurchasePoint _point;
        private static Unit _unit;
        private const float ApplyInterval = 0.25f;
        private static float _nextApply;
        private static bool _wasActive;
        private static PurchasePoint _appliedPoint;
        private static Mode _appliedMode;
        private static string _vanillaPrompt;
        private static string _vanillaButtonText;
        private static TMP_Text _accessHint;

        public static bool Active => !Driving && MapAvailable;
        public static bool CanSelectAircraftFromVehicle => Driving && MapAvailable && ModConfig.Enabled.Value;

        private static bool MapAvailable
        {
            get
            {
                if (!DynamicMap.mapMaximized || BuildingSession.IsActive || VanillaWindow.AnyOpen) return false;
                if (!GameManager.GetLocalPlayer(out Player player) || player.HQ == null || player.AircraftSpawnPending) return false;
                if (player.Aircraft != null && !player.Aircraft.disabled) return false;
                return !CursorManager.GetFlag(CursorFlags.SelectionMenu);
            }
        }

        public static void Tick()
        {
            bool active = CanSelectAircraftFromVehicle || (VehicleShop.Enabled && ModConfig.Enabled.Value && Active);
            if (active && _canvas == null && !Build()) return;
            if (_canvas != null && _canvas.activeSelf != active) _canvas.SetActive(active);
            bool justShown = active && !_wasActive;
            _wasActive = active;
            if ((!active || Driving) && _accessHint != null)
                _accessHint.transform.parent.gameObject.SetActive(false);
            if (!active) return;

            _ground.interactable = !Driving;
            _naval.interactable = !Driving;
            if (Driving)
            {
                if (MenuGamepad.NextTab || MenuGamepad.PreviousTab) SetMode(Mode.Air);
                return;
            }

            if (_point != null && (!GameManager.GetLocalHQ(out FactionHQ hq) || !_point.IsOwn(hq)
                || (NavalMode && !ShipShop.IsNavalBase(_point.Airbase, hq)))) _point = null;
            if (_unit != null && (_unit.disabled || !GameManager.GetLocalHQ(out FactionHQ unitHq) || _unit.NetworkHQ != unitHq)) _unit = null;

            HandleGamepad();

            if (Current == Mode.Ground)
            {
                AdoptMapSelection();
                if (justShown || _point != _appliedPoint || Current != _appliedMode || Time.unscaledTime >= _nextApply) ApplyMode(justShown);
            }
            else if (Current == Mode.Naval)
            {
                if (justShown || _point != _appliedPoint || Current != _appliedMode || Time.unscaledTime >= _nextApply) ApplyMode(justShown);
            }
        }

        private static void HandleGamepad()
        {
            if (VehicleSelectionMenu.IsOpen || VanillaWindow.AnyOpen) return;

            if (MenuGamepad.NextTab)
            {
                SetMode(Current == Mode.Air ? Mode.Ground : Current == Mode.Ground ? Mode.Naval : Mode.Air);
                return;
            }
            if (MenuGamepad.PreviousTab)
            {
                SetMode(Current == Mode.Air ? Mode.Naval : Current == Mode.Naval ? Mode.Ground : Mode.Air);
                return;
            }

            if (Current == Mode.Air) return;

            if (MenuGamepad.Extra)
            {
                if (_unit != null)
                {
                    _unit = null;
                    if (_point == null) CycleBase(1);
                }
                else
                {
                    CycleUnit(1);
                }
                ApplyMode(true);
                return;
            }

            Vector2Int step = MenuGamepad.Step();
            if (step.x != 0)
            {
                if (_unit != null) CycleUnit(step.x);
                else CycleBase(step.x);
                ApplyMode(true);
                return;
            }

            if (MenuGamepad.Confirm)
            {
                if (_unit != null) EnterSelectedUnit();
                else TryOpenSelectedDepot();
            }
        }

        private static void CycleBase(int dir)
        {
            if (!GameManager.GetLocalHQ(out FactionHQ hq)) return;
            System.Collections.Generic.List<PurchasePoint> points = NavalMode ? ShipShop.AllOwnBases(hq) : PurchasePoint.AllOwn(hq);
            if (points.Count == 0)
            {
                _point = null;
                return;
            }
            int idx = points.IndexOf(_point);
            _point = points[((idx < 0 ? (dir > 0 ? 0 : points.Count - 1) : idx + dir) % points.Count + points.Count) % points.Count];
        }

        private static void CycleUnit(int dir)
        {
            if (!GameManager.GetLocalPlayer(out Player player) || player.HQ == null) return;
            bool client = NetBridge.IsClientOnly;
            var list = new System.Collections.Generic.List<Unit>();
            if (NavalMode)
            {
                foreach (Ship ship in Object.FindObjectsByType<Ship>(UnityEngine.FindObjectsSortMode.InstanceID))
                {
                    if (ShipSession.CanDrive(ship) && ship.NetworkHQ == player.HQ &&
                        (client || VehicleAccess.CanDriveShip(player, ship, true))) list.Add(ship);
                }
            }
            else
            {
                foreach (GroundVehicle v in Object.FindObjectsByType<GroundVehicle>(UnityEngine.FindObjectsSortMode.InstanceID))
                {
                    if (v != null && !v.disabled && v.NetworkHQ == player.HQ &&
                        (client || VehicleAccess.CanDrive(player, v, true)))
                        list.Add(v);
                }
            }
            if (list.Count == 0)
            {
                _unit = null;
                ModLog.Notify(NavalMode ? "No ships available" : "No vehicles available");
                return;
            }
            int idx = list.IndexOf(_unit);
            _unit = list[((idx < 0 ? (dir > 0 ? 0 : list.Count - 1) : idx + dir) % list.Count + list.Count) % list.Count];
            if (_unit is Ship)
            {
                DynamicMap map = SceneSingleton<DynamicMap>.i;
                if (map != null)
                {
                    map.UnselectAll();
                    map.SelectIcon(_unit);
                }
                SceneSingleton<CameraStateManager>.i?.SetFollowingUnit(_unit);
            }
        }

        private static void EnterSelectedUnit()
        {
            Unit selected = _unit;
            _unit = null;
            if (selected is GroundVehicle vehicle) VehicleSession.TryEnter(vehicle);
            else if (selected is Ship ship) ShipSession.TryEnter(ship);
        }

        public static void Reset()
        {
            Current = Mode.Air;
            _canvas = null;
            _air = null;
            _ground = null;
            _naval = null;
            _point = null;
            _unit = null;
            _appliedPoint = null;
            _appliedMode = Mode.Air;
            _wasActive = false;
            _nextApply = 0f;
            _vanillaPrompt = null;
            _vanillaButtonText = null;
            _accessHint = null;
        }

        public static void SelectDepot(VehicleDepot depot)
        {
            if (!GroundMode || !Active || depot == null) return;
            _point = PurchasePoint.Of(depot);
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null)
            {
                map.DeselectAllIcons();
                map.SelectIcon(depot.attachedUnit);
            }
            ApplyMode();
        }

        public static bool SelectAirbase(Airbase airbase)
        {
            if ((!GroundMode && !NavalMode) || !Active || airbase == null || !GameManager.GetLocalHQ(out FactionHQ hq)) return false;
            PurchasePoint point = PurchasePoint.Of(airbase);
            if (point == null || !point.IsOwn(hq)) return false;
            if (NavalMode && !ShipShop.IsNavalBase(airbase, hq))
            {
                ModLog.Notify("Ships cannot be purchased at this base");
                return true;
            }
            _point = point;
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null)
            {
                map.DeselectAllIcons();
                map.SelectIcon(airbase);
            }
            ApplyMode();
            return true;
        }

        public static bool SelectLandingShip(Unit unit)
        {
            if (!GroundMode || !Active) return false;
            PurchasePoint point = PurchasePoint.Of(unit as Ship);
            if (point == null || !GameManager.GetLocalHQ(out FactionHQ hq) || !point.IsOwn(hq)) return false;
            _point = point;
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null)
            {
                map.DeselectAllIcons();
                map.SelectIcon(unit);
            }
            ApplyMode();
            return true;
        }

        public static bool SelectFob(Unit unit)
        {
            if (!GroundMode || !Active) return false;
            PurchasePoint point = PurchasePoint.Of(unit as Building);
            if (point == null || !GameManager.GetLocalHQ(out FactionHQ hq) || !point.IsOwn(hq)) return false;
            _point = point;
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map != null)
            {
                map.DeselectAllIcons();
                map.SelectIcon(unit);
            }
            ApplyMode();
            return true;
        }

        private static void AdoptMapSelection()
        {
            DynamicMap map = SceneSingleton<DynamicMap>.i;
            if (map == null || map.selectedIcons == null || !GameManager.GetLocalHQ(out FactionHQ hq)) return;
            for (int i = map.selectedIcons.Count - 1; i >= 0; i--)
            {
                PurchasePoint point = map.selectedIcons[i] is UnitMapIcon icon && PurchasePoint.DepotFor(icon.unit) is VehicleDepot depot ? PurchasePoint.Of(depot)
                    : map.selectedIcons[i] is AirbaseMapIcon airbaseIcon ? PurchasePoint.Of(airbaseIcon.airbase)
                    : null;
                if (point != null && point.IsOwn(hq))
                {
                    _point = point;
                    return;
                }
            }
        }

        public static bool TryOpenSelectedDepot()
        {
            if (Driving) return Current != Mode.Air;
            if (_unit != null)
            {
                EnterSelectedUnit();
                return true;
            }
            if (NavalMode)
            {
                if (_point == null) return true;
                if (VehicleSelectionMenu.ShipsAvailable) VehicleSelectionMenu.OpenShips(_point);
                else ShipPurchasePanel.Open(_point);
                return true;
            }
            if (!GroundMode) return false;
            if (_point == null) return true;
            if (VehicleSelectionMenu.Available) VehicleSelectionMenu.Open(_point);
            else PurchasePanel.Open(_point);
            return true;
        }

        private static void SetMode(Mode mode)
        {
            if (Driving)
            {
                if (mode != Mode.Air) return;
                if (Current == Mode.Air)
                {
                    RestoreAir();
                    return;
                }
            }
            if (Current == mode) return;
            Current = mode;
            _point = null;
            _unit = null;
            { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.DeselectAllIcons(); }

            if (mode == Mode.Air) RestoreAir();
            else ApplyMode();
            UpdateButtons();
        }

        private static void ApplyMode(bool forceShow = false)
        {
            bool modeChanged = forceShow || Current != _appliedMode;
            _nextApply = Time.unscaledTime + ApplyInterval;
            _appliedPoint = _point;
            _appliedMode = Current;

            DynamicMap map = SceneSingleton<DynamicMap>.i;
            bool naval = Current == Mode.Naval;
            if (map != null && DynamicMap.mapMaximized && modeChanged)
            {
                if (naval || Current == Mode.Ground) map.ShowAirbases();
            }

            GameplayUI ui = SceneSingleton<GameplayUI>.i;
            if (ui == null) return;
            TMP_Text prompt = GameAccess.GameplayUIAirbaseName != null ? GameAccess.GameplayUIAirbaseName(ui) : null;
            Button button = GameAccess.GameplayUISelectAircraftButton != null ? GameAccess.GameplayUISelectAircraftButton(ui) : null;

            if (prompt != null)
            {
                if (_vanillaPrompt == null) _vanillaPrompt = prompt.text;
                string text = _unit != null ? "[UNIT] " + _unit.unitName
                    : naval ? (_point != null ? _point.Name : SelectShipText)
                    : _point != null ? _point.Name : SelectDepotText;
                if (prompt.text != text) prompt.text = text;
                ShowAccessHint(ui, prompt, naval);
            }
            if (button != null)
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    if (_vanillaButtonText == null) _vanillaButtonText = label.text;
                    string btnText = _unit is Ship ? "ENTER SHIP" : _unit != null ? "ENTER VEHICLE"
                        : (naval ? SelectShipButtonText : SelectVehicleText);
                    if (label.text != btnText) label.text = btnText;
                }
                bool show = _unit != null || _point != null;
                if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
            }
        }

        private static void RestoreAir()
        {
            if (_accessHint != null) _accessHint.transform.parent.gameObject.SetActive(false);
            { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.ShowAirbases(); }
            GameplayUI ui = SceneSingleton<GameplayUI>.i;
            if (ui == null) return;

            TMP_Text prompt = GameAccess.GameplayUIAirbaseName != null ? GameAccess.GameplayUIAirbaseName(ui) : null;
            if (prompt != null && _vanillaPrompt != null) prompt.text = _vanillaPrompt;
            Button button = GameAccess.GameplayUISelectAircraftButton != null ? GameAccess.GameplayUISelectAircraftButton(ui) : null;
            TMP_Text label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null && _vanillaButtonText != null) label.text = _vanillaButtonText;
            ui.ShowSelectAirbase();
            _appliedMode = Mode.Air;
        }

        private static void ShowAccessHint(GameplayUI ui, TMP_Text prompt, bool naval)
        {
            if (_accessHint == null)
            {
                GameObject panel = GameAccess.GameplayUISelectAirbasePanel?.Invoke(ui);
                if (panel == null) return;

                var hint = new GameObject("PlayableVehicles_AccessHint", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                var rect = (RectTransform)hint.transform;
                rect.SetParent(panel.transform, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -4f);
                hint.GetComponent<LayoutElement>().ignoreLayout = true;
                Image background = hint.GetComponent<Image>();
                background.color = new Color(0.02f, 0.03f, 0.04f, 0.8f);
                background.raycastTarget = false;

                var label = new GameObject("Label", typeof(RectTransform));
                label.transform.SetParent(rect, false);
                _accessHint = label.AddComponent<TextMeshProUGUI>();
                _accessHint.font = prompt.font;
                _accessHint.fontSharedMaterial = prompt.fontSharedMaterial;
                _accessHint.fontSize = prompt.fontSize;
                _accessHint.color = prompt.color;
                _accessHint.alignment = TextAlignmentOptions.Center;
                _accessHint.raycastTarget = false;
                RectTransform labelRect = _accessHint.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
            }

            KeyCode key = ModConfig.ToggleKey.Value;
            string transport = naval ? "ship" : "vehicle";
            string text = key == KeyCode.None
                ? "Bind the enter / exit key in Controls."
                : $"[{key}] Enter selected {transport} / exit";
            RectTransform backgroundRect = (RectTransform)_accessHint.transform.parent;
            if (_accessHint.text != text)
            {
                _accessHint.text = text;
                backgroundRect.sizeDelta = _accessHint.GetPreferredValues(text, 0f, 0f) + new Vector2(24f, 10f);
            }
            backgroundRect.gameObject.SetActive(true);
        }

        private static void UpdateButtons()
        {
            Paint(_air, Current == Mode.Air);
            Paint(_ground, Current == Mode.Ground);
            Paint(_naval, Current == Mode.Naval);
        }

        private static void Paint(Button button, bool selected)
        {
            if (button == null) return;
            ColorBlock colors = button.colors;
            colors.normalColor = selected ? Selected : Unselected;
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
        }

        private static bool Build()
        {
            ContributeToFaction contribute = VanillaWindow.VanillaContribute();
            Transform source = contribute != null ? contribute.transform.Find("OptionsContainer/VehiclesButton") : null;
            if (source == null) return false;

            _canvas = VanillaWindow.CreateOverlayCanvas("SpawnModeCanvas", SortingOrder);
            if (_canvas == null) return false;

            float step = ButtonSize.x + ButtonsGap;
            _air = CreateButton(source, "AIR", -step * 0.5f, ButtonSize, () => SetMode(Mode.Air));
            float half = (ButtonSize.x - 8f) * 0.5f;
            _ground = CreateButton(source, "GRD", step * 0.5f - half * 0.5f, new Vector2(half, ButtonSize.y),
                () => SetMode(Mode.Ground));
            _naval = CreateButton(source, "NVL", step * 0.5f + half * 0.5f, new Vector2(half, ButtonSize.y),
                () => SetMode(Mode.Naval));
            UpdateButtons();
            return true;
        }

        private static Button CreateButton(Transform source, string text, float x, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = Object.Instantiate(source.gameObject, _canvas.transform, false);
            go.SetActive(true);
            go.name = "PlayableVehicles_SpawnMode_" + text;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -ButtonsTop);
            rect.sizeDelta = size;

            TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);

            button.transition = Selectable.Transition.ColorTint;
            Behaviour animator = go.GetComponent("Animator") as Behaviour;
            if (animator != null) animator.enabled = false;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            if (button.targetGraphic != null)
            {
                button.targetGraphic.color = Color.white;
                button.targetGraphic.material = null;
            }
            return button;
        }
    }
}
