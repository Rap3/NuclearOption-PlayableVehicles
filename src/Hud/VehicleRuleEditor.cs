using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class ConfigurationManagerAttributes
    {
        public Action<ConfigEntryBase> CustomDrawer;
        public bool? HideDefaultButton;
    }

    internal sealed class VehicleRuleEditor
    {
        private enum Page { Availability, Prices, Multiplier }
        private const string ManagerId = "com.bepis.bepinex.configurationmanager";
        private const int WindowId = 0x50765245;
        private const CursorFlags EditorCursor = (CursorFlags)(1 << 24);
        private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
        private static readonly float[] Presets = { 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 5f, 10f };
        private static VehicleRuleEditor _editor;
        private static VehicleRuleEditor _pending;

        public static bool IsOpen => _editor != null || _pending != null;
        public static ConfigurationManagerAttributes AvailabilityDrawer => Drawer(Page.Availability, "Manage vehicles");
        public static ConfigurationManagerAttributes PricesDrawer => Drawer(Page.Prices, "Edit vehicle prices");
        public static ConfigurationManagerAttributes MultiplierDrawer => Drawer(Page.Multiplier, "Global multiplier");

        private sealed class Row
        {
            public UnitDefinition Unit;
            public string Id;
            public string Name;
            public string Category;
            public float Original;
        }

        private readonly Page _page;
        private readonly GUISkin _skin;
        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<string, string> _draft = new Dictionary<string, string>(Keys);
        private readonly Dictionary<string, Row> _editedRows = new Dictionary<string, Row>(Keys);
        private readonly Dictionary<string, string> _originalRules = new Dictionary<string, string>(Keys);
        private readonly string _raw;
        private string _search = "";
        private string[] _categories;
        private int _category;
        private int _availabilityFilter;
        private bool _changedOnly;
        private Rect _window;
        private Vector2 _scroll;
        private string _multiplier;
        private bool _multiplyCustom;
        private readonly float _previousMultiplier;
        private readonly bool _previousMultiplyCustom;
        private BaseUnityPlugin _manager;
        private PropertyInfo _managerWindow;

        private VehicleRuleEditor(Page page, GUISkin skin)
        {
            _page = page;
            _skin = skin;
            _previousMultiplier = ModConfig.VehiclePriceMultiplier.Value;
            _multiplier = Number(_previousMultiplier);
            _previousMultiplyCustom = _multiplyCustom = ModConfig.ApplyMultiplierToCustomPrices.Value;
            _raw = ReadRules();
            foreach (string token in VehicleAccess.SplitRules(_raw))
            {
                if (page == Page.Availability)
                    _originalRules[token.Trim()] = "disabled";
                else if (VehicleAccess.TrySplitPriceRule(token, out string key, out string value)
                    && VehicleAccess.TryParsePrice(value, out _))
                    _originalRules[key] = value;
            }
            Refresh();
            _window = new Rect((Screen.width - WindowWidth) * 0.5f, (Screen.height - WindowHeight) * 0.5f, 0f, 0f);
        }

        private static ConfigurationManagerAttributes Drawer(Page page, string label)
        {
            return new ConfigurationManagerAttributes
            {
                HideDefaultButton = true,
                CustomDrawer = _ =>
                {
                    if (NetBridge.IsClientOnly)
                    {
                        GUILayout.Label("Managed by the host");
                        return;
                    }
                    if (GUILayout.Button(label) && !IsOpen)
                        _pending = new VehicleRuleEditor(page, GUI.skin);
                }
            };
        }

        public static void Draw()
        {
            if (_pending != null && Event.current.type == EventType.Layout)
            {
                _editor = _pending;
                _pending = null;
                _editor.TakeFocus();
            }
            VehicleRuleEditor editor = _editor;
            if (editor == null) return;
            if (NetBridge.IsClientOnly || editor.ManagerIsOpen())
            {
                Close(false);
                return;
            }
            GUISkin previous = GUI.skin;
            try
            {
                if (editor._skin != null) GUI.skin = editor._skin;
                editor.DrawWindow();
            }
            finally
            {
                GUI.skin = previous;
            }
        }

        private void TakeFocus()
        {
            if (Chainloader.PluginInfos.TryGetValue(ManagerId, out PluginInfo plugin))
            {
                _manager = plugin.Instance;
                _managerWindow = _manager?.GetType().GetProperty("DisplayingWindow");
                if (_managerWindow?.CanWrite == true) _managerWindow.SetValue(_manager, false);
                else _managerWindow = null;
            }
            CursorManager.SetFlag(EditorCursor, true);
        }

        private bool ManagerIsOpen()
        {
            return _manager != null && _managerWindow?.GetValue(_manager) is bool open && open;
        }

        public static void Close(bool returnToManager)
        {
            VehicleRuleEditor editor = _editor;
            _editor = _pending = null;
            if (editor == null) return;
            CursorManager.SetFlag(EditorCursor, false);
            if (returnToManager && editor._manager != null)
                editor._managerWindow?.SetValue(editor._manager, true);
        }

        private void Refresh()
        {
            _rows.Clear();
            var ids = new HashSet<string>(Keys);
            for (int i = 0, count = VehicleShop.Catalog?.Count ?? 0; i < count; i++)
            {
                if (VehicleShop.TryGet(i, out VehicleDefinition unit))
                    Add(unit, VehicleDriver.IsStaticDefinition(unit) ? "Static emplacement" : "Ground / " + unit.vehicleType,
                        VehicleShop.BasePrice(unit), ids);
            }
            for (int i = 0, count = ShipShop.Catalog?.Count ?? 0; i < count; i++)
            {
                if (ShipShop.TryGet(i, out ShipDefinition unit))
                    Add(unit, "Naval / " + unit.shipType, ShipShop.BasePrice(unit), ids);
            }
            _rows.Sort((first, second) => Keys.Compare(first.Name, second.Name));
            _categories = new[] { "All categories" }.Concat(_rows.Select(row => row.Category).Distinct().OrderBy(name => name)).ToArray();
            _category = 0;
            _scroll = Vector2.zero;
        }

        private void Add(UnitDefinition unit, string category, float price, HashSet<string> ids)
        {
            string id = string.IsNullOrWhiteSpace(unit.jsonKey) ? unit.unitName : unit.jsonKey;
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return;
            _rows.Add(new Row { Unit = unit, Id = id, Name = unit.unitName ?? id, Category = category, Original = price });
        }

        private static float WindowWidth => Mathf.Min(920f, Screen.width - 16f);
        private static float WindowHeight => Mathf.Min(720f, Screen.height - 16f);

        private void DrawWindow()
        {
            _window.width = WindowWidth;
            _window.height = WindowHeight;
            _window.x = Mathf.Clamp(_window.x, 0f, Screen.width - _window.width);
            _window.y = Mathf.Clamp(_window.y, 0f, Screen.height - _window.height);
            string title = _page == Page.Availability ? "Vehicle Availability Manager"
                : _page == Page.Prices ? "Vehicle Price Editor" : "Global Price Multiplier";
            _window = GUI.Window(WindowId, _window, DrawContents, title);
        }

        private void DrawContents(int id)
        {
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                Event.current.Use();
                Close(true);
                return;
            }

            GUILayout.BeginArea(new Rect(8f, 24f, _window.width - 16f, _window.height - 32f));
            bool valid = true;
            if (_page == Page.Multiplier) valid = DrawMultiplier();
            else DrawFilters();
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            foreach (Row row in _rows)
            {
                string value = Value(row);
                if (_page == Page.Multiplier || Matches(row, value))
                    DrawRow(row, value);
            }
            if (_rows.Count == 0) GUILayout.Label("No vehicles discovered. Load a mission or refresh the catalog.");
            GUILayout.EndScrollView();

            if (_page == Page.Prices) valid = _draft.Values.All(value => value.Length == 0 || ParseEntryPrice(value, out _));
            bool conflict = !SettingsMatch();
            if (conflict) GUILayout.Label("Settings changed while this window was open. Cancel and reopen to load the latest values.");
            else if (!valid) GUILayout.Label(_page == Page.Prices ? "Use a non-negative price, for example 500k, 15M, or 1B." : "Enter a multiplier from 0.1 to 10.0.");

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && valid && !conflict && !NetBridge.IsClientOnly;
            bool apply = GUILayout.Button("Apply", GUILayout.Width(90f));
            GUI.enabled = enabled;
            bool cancel = GUILayout.Button("Cancel", GUILayout.Width(90f));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.DragWindow(new Rect(0f, 0f, _window.width, 22f));
            if (apply) Apply();
            else if (cancel) Close(true);
        }

        private void DrawFilters()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", GUILayout.Width(54f));
            _search = GUILayout.TextField(_search);
            if (GUILayout.Button(_categories[_category]))
                _category = (_category + 1) % _categories.Length;
            if (_page == Page.Availability)
            {
                string filter = _availabilityFilter == 0 ? "All states" : _availabilityFilter == 1 ? "Enabled only" : "Disabled only";
                if (GUILayout.Button(filter)) _availabilityFilter = (_availabilityFilter + 1) % 3;
            }
            else
                _changedOnly = GUILayout.Toggle(_changedOnly, "Custom prices only");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (_page == Page.Availability)
            {
                int disabled = _rows.Count(row => Value(row).Length != 0);
                GUILayout.Label($"Enabled: {_rows.Count - disabled}   Disabled: {disabled}");
                if (GUILayout.Button("Enable all")) EditAll("");
                if (GUILayout.Button("Disable all")) EditAll("disabled");
            }
            else
            {
                GUILayout.Label("Blank = original price");
                if (GUILayout.Button("Reset all")) EditAll("");
            }
            if (GUILayout.Button("Refresh")) Refresh();
            GUILayout.EndHorizontal();
        }

        private bool DrawMultiplier()
        {
            bool valid = TryMultiplier(out float multiplier);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Multiplier", GUILayout.Width(72f));
            float slid = GUILayout.HorizontalSlider(valid ? multiplier : 1f, 0.1f, 10f);
            if (slid != (valid ? multiplier : 1f)) _multiplier = Number(Mathf.Round(slid * 100f) / 100f);
            _multiplier = GUILayout.TextField(_multiplier, GUILayout.Width(64f));
            GUILayout.Label("x", GUILayout.Width(18f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (float preset in Presets)
            {
                if (GUILayout.Button(Number(preset) + "x")) _multiplier = Number(preset);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _multiplyCustom = GUILayout.Toggle(_multiplyCustom, "Apply multiplier to custom prices");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Reset"))
            {
                _multiplier = "1";
                _multiplyCustom = false;
            }
            GUILayout.EndHorizontal();
            valid = TryMultiplier(out multiplier);
            GUILayout.Label(valid ? $"Price change where applied: {(multiplier - 1f) * 100f:+0.##;-0.##;0}%" : "Price change: —");
            return valid;
        }

        private void DrawRow(Row row, string value)
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.BeginVertical();
            GUILayout.Label(row.Name);
            GUILayout.Label(row.Id + "  /  " + row.Category);
            GUILayout.EndVertical();
            if (_page == Page.Availability)
            {
                bool enabled = value.Length == 0;
                if (GUILayout.Toggle(enabled, enabled ? "Enabled" : "Disabled", GUILayout.Width(90f)) != enabled)
                    Edit(row, enabled ? "disabled" : "");
            }
            else
            {
                bool custom = ParseEntryPrice(value, out float customPrice);
                if (_page == Page.Prices)
                {
                    GUILayout.Label("Original " + UnitConverter.ValueReading(row.Original), GUILayout.Width(115f));
                    Color color = GUI.color;
                    if (value.Length != 0) GUI.color = custom ? new Color(1f, 0.88f, 0.53f) : new Color(1f, 0.55f, 0.55f);
                    string edited = GUILayout.TextField(value, GUILayout.Width(75f));
                    GUI.color = color;
                    if (edited != value) Edit(row, edited);
                    custom = ParseEntryPrice(edited, out customPrice);
                    bool valid = edited.Length == 0 || custom;
                    float effective = VehicleAccess.CalculatePrice(custom ? customPrice : row.Original, custom,
                        ModConfig.VehiclePriceMultiplier.Value, ModConfig.ApplyMultiplierToCustomPrices.Value);
                    GUILayout.Label(valid ? "Final " + UnitConverter.ValueReading(effective) : "Invalid price", GUILayout.Width(105f));
                    if (GUILayout.Button("Reset", GUILayout.Width(54f))) Edit(row, "");
                }
                else
                {
                    float amount = custom ? customPrice : row.Original;
                    float before = VehicleAccess.CalculatePrice(amount, custom, _previousMultiplier, _previousMultiplyCustom);
                    GUILayout.Label("Current " + UnitConverter.ValueReading(before), GUILayout.Width(120f));
                    string after = TryMultiplier(out float multiplier)
                        ? UnitConverter.ValueReading(VehicleAccess.CalculatePrice(amount, custom, multiplier, _multiplyCustom)) : "—";
                    GUILayout.Label("Preview " + after, GUILayout.Width(120f));
                }
            }
            GUILayout.EndHorizontal();
        }

        private bool Matches(Row row, string value)
        {
            if (_category != 0 && row.Category != _categories[_category]) return false;
            if (_search.Length > 0 && row.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0
                && row.Id.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (_page == Page.Prices) return !_changedOnly || value.Length > 0;
            return _availabilityFilter == 0 || (_availabilityFilter == 1) == (value.Length == 0);
        }

        private void EditAll(string value)
        {
            foreach (Row row in _rows) Edit(row, value);
        }

        private void Edit(Row row, string value)
        {
            string original = VehicleAccess.TryGetRule(row.Unit, _originalRules, out string rule) ? rule : "";
            if (value == original)
            {
                _draft.Remove(row.Id);
                _editedRows.Remove(row.Id);
                return;
            }
            _draft[row.Id] = value;
            _editedRows[row.Id] = row;
        }

        private string Value(Row row)
        {
            if (_draft.TryGetValue(row.Id, out string draft)) return draft;
            return VehicleAccess.TryGetRule(row.Unit, _originalRules, out string value) ? value : "";
        }

        private string ReadRules()
        {
            return _page == Page.Availability ? ModConfig.UnitBlacklist.Value : ModConfig.VehiclePriceOverrides.Value;
        }

        private bool SettingsMatch()
        {
            return _raw == ReadRules()
                && (_page != Page.Multiplier || (ModConfig.VehiclePriceMultiplier.Value.Equals(_previousMultiplier)
                    && ModConfig.ApplyMultiplierToCustomPrices.Value == _previousMultiplyCustom));
        }

        private void Apply()
        {
            if (_page == Page.Multiplier)
            {
                if (!TryMultiplier(out float multiplier)) return;
                ModConfig.VehiclePriceMultiplier.Value = multiplier;
                ModConfig.ApplyMultiplierToCustomPrices.Value = _multiplyCustom;
            }
            else if (_draft.Count != 0)
            {
                var removedKeys = new HashSet<string>(Keys);
                foreach (Row row in _editedRows.Values)
                {
                    removedKeys.Add(row.Id);
                    removedKeys.Add(row.Name);
                }

                var result = new List<string>();
                foreach (string token in VehicleAccess.SplitRules(_raw))
                {
                    string key = token.Trim();
                    if (_page != Page.Availability) VehicleAccess.TrySplitPriceRule(token, out key, out _);
                    if (!removedKeys.Contains(key)) result.Add(token.Trim());
                }

                foreach (Row row in _rows.Concat(_editedRows.Values).GroupBy(row => row.Id, Keys).Select(group => group.First()))
                {
                    if (!removedKeys.Contains(row.Id) && !removedKeys.Contains(row.Name)) continue;
                    string value = Value(row);
                    if (value.Length == 0) continue;
                    result.Add(_page == Page.Availability ? row.Id : row.Id + "=" + value.Trim().Replace(',', '.'));
                }

                string raw = string.Join(", ", result);
                if (_page == Page.Availability) ModConfig.UnitBlacklist.Value = raw;
                else ModConfig.VehiclePriceOverrides.Value = raw;
            }
            Close(true);
        }

        private bool TryMultiplier(out float multiplier)
        {
            return float.TryParse(_multiplier.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier)
                && multiplier >= 0.1f && multiplier <= 10f;
        }

        private static bool ParseEntryPrice(string text, out float price)
        {
            return VehicleAccess.TryParsePrice(text.Trim(), out price);
        }

        private static string Number(float value) => value.ToString("G", CultureInfo.InvariantCulture);
    }
}
