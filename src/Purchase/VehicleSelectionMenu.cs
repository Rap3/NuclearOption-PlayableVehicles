using System.Collections.Generic;
using NuclearOption.MissionEditorScripts.Buttons;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal static class VehicleSelectionMenu
    {
        private const float PadProbeHeight = 4f;
        private const float PadProbeDepth = 30f;
        private const float RefreshInterval = 0.5f;
        private const float TabFontSize = 15f;

        private sealed class Entry
        {
            public UnitDefinition Definition;
            public float Price;
            public GameObject Root;
            public Image Icon;
            public Image Border;
            public Image Background;
            public Text Label;
            public Text PriceText;
            public RawImage Thumbnail;
            public ShowHoverText Hover;
            public Unit Vehicle;
            public SaleQuote Quote;
            public Airbase CheckedBase;
            public float CheckAgain;
            public bool WaterAvailable;
        }

        private static readonly Vector2 CardSize = new Vector2(124f, 92f);
        private static readonly Color CardBackground = new Color(0.14f, 0.15f, 0.16f, 0.88f);
        private const float CardSpacing = 5f;
        private const int MaxRows = 3;
        private const float ScrollbarWidth = 16f;
        private static RectTransform _gridViewport;
        private static LayoutElement _gridViewportLayout;

        private static GameObject _root;
        private static readonly List<Entry> _entries = new List<Entry>();
        private static readonly List<(Button button, int type)> _tabs = new List<(Button, int)>();
        private static HoverText _hover;

        private static TMP_Text _playerName, _rank, _funds, _depotName, _vehicleName;
        private static GameObject _insufficientRank, _insufficientFunds;
        private static TMP_Text _escalationText;
        private static Image _escalationPointer, _escalationUnderline, _factionLogo;
        private static Transform _conventionalStart, _tacticalStart, _strategicStart, _strategicEnd;
        private static TMP_Text _factionLabel, _factionScore, _factionFunds, _warheads;
        private static GameObject _weaponImageArea, _weaponInfoArea;
        private static Image _weaponImage;
        private static TMP_Text _seeker, _range, _ap, _he, _rcs, _cost, _description;
        private static TMP_Text _stats;
        private static TMP_Text _priceValue, _typeLabel, _typeValue, _remainingValue, _infoLabel1, _infoValue1, _infoLabel2, _infoValue2;
        private static GameObject _unaffordable;
        private static Button _deploy;
        private static TMP_Text _deployText;
        private static GameObject _confirm;
        private static TMP_Text _confirmTitle, _confirmValues;
        private const float SellButtonGap = 6f;
        private static Button _sell;
        private static Button _packFob;
        private static TMP_Text _sellText;
        private static Unit _sellTarget;
        private static float _confirmedRefund;
        private static bool _sellMode;
        private static readonly List<Entry> _sellEntries = new List<Entry>();
        private static Entry _buySelected;
        private static GameObject _buttonPrefab;
        private static GameObject _tabsRow;
        private static TMP_Text _priceLabel, _remainingLabel;
        private static Light _light;
        private static RectTransform _grid;
        private static readonly List<RectTransform> _layoutChain = new List<RectTransform>();

        private static PurchasePoint _point;
        private static Entry _selected;
        private static int _tab = -1;
        private static bool _naval;
        private static bool _builtNaval;
        private static Transform _tabsTemplate;
        private static GameObject _preview;
        private static Transform _followProxy;
        private static float _nextRefresh;
        private static string _noticeText;
        private static float _noticeUntil;

        public static void ShowNotice(string text)
        {
            if (!IsOpen || string.IsNullOrEmpty(text)) return;
            _noticeText = text;
            _noticeUntil = Time.unscaledTime + 4f;
            _nextRefresh = 0f;
        }

        public static bool IsOpen => _root != null && _root.activeSelf;

        public static bool Available => VehicleShop.Enabled && GameAccess.SelectionCameraAvailable;
        public static bool ShipsAvailable => GameAccess.SelectionCameraAvailable && ShipShop.Catalog.Count > 0;

        public static void Open(PurchasePoint point)
        {
            OpenInternal(point, false);
        }

        public static void OpenShips(PurchasePoint point)
        {
            OpenInternal(point, true);
        }

        private static void OpenInternal(PurchasePoint point, bool naval)
        {
            if (!GameManager.GetLocalPlayer(out Player player)) return;
            bool own = naval ? ShipShop.IsNavalBase(point != null ? point.Airbase : null, player.HQ) : VehicleShop.IsOwn(point, player.HQ);
            if (!own) return;

            _naval = naval;
            if (_root == null && !Build())
            {
                if (naval) ShipPurchasePanel.Open(point);
                else PurchasePanel.Open(point);
                return;
            }
            if (_builtNaval != _naval) RebuildModeCatalog();
            SaleRoster.Reset();
            if (_sell != null) _sell.gameObject.SetActive(true);

            _point = point;
            _sellMode = false;
            ClearSellEntries();
            ApplyModeLabels();
            if (_tabsRow != null) _tabsRow.SetActive(true);
            if (GameManager.GetLocalAircraft(out Aircraft aircraft) && aircraft != null && !aircraft.disabled) AircraftAutopilot.Engage(aircraft);
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            HideConfirm();
            CursorManager.SetFlag(CursorFlags.SelectionMenu, true);
            GameplayUI.AllowPauseKeybind = false;
            DynamicMap.AllowedToOpen = false;
            GameplayUI ui = SceneSingleton<GameplayUI>.i;
            if (ui != null) ui.HideSelectAirbase();

            SelectTab(_tab);
            Entry first = _selected != null && _entries.Contains(_selected) ? _selected : FirstVisible();
            Select(first, true);
            RebuildLayout();
            Refresh();
        }

        public static void CloseForDeploy() => Close(false);

        public static void Close()
        {
            Close(true);
        }

        private static void Close(bool returnToMap)
        {
            if (!IsOpen) return;
            _root.SetActive(false);
            HideConfirm();
            DestroyPreview();
            if (_sellMode)
            {
                _sellMode = false;
                ClearSellEntries();
                if (_buySelected != null) _selected = _buySelected;
            }
            _restorePauseKeyFrame = Time.frameCount + 1;
            DynamicMap.AllowedToOpen = true;

            CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            if (cam != null)
            {
                Transform spawn = _point == null ? null : _point.Depot != null ? GameAccess.VehicleDepotSpawnTransform(_point.Depot) : _point.Anchor;
                if (spawn != null) cam.transform.position = spawn.position + Vector3.up * 2f;
                cam.SwitchState(cam.freeState);
            }
            if (!VanillaWindow.AnyOpen && Object.FindFirstObjectByType<AircraftSelectionMenu>() == null) CursorManager.SetFlag(CursorFlags.SelectionMenu, false);
            if (returnToMap) ReturnToPreviousView();
            _point = null;
            _noticeText = null;
        }

        public static void ReturnToPreviousView()
        {
            if (VehicleSession.IsActive || ShipSession.IsActive || IsOpen) return;
            if (GameManager.GetLocalAircraft(out Aircraft aircraft) && aircraft != null && !aircraft.disabled)
            {
                AircraftAutopilot.Disengage();
                CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
                if (cam != null) cam.SetFollowingUnit(aircraft);
            }
            else
            {
                DynamicMap map = SceneSingleton<DynamicMap>.i;
                if (map != null) map.Maximize();
            }
        }

        public static void Reset()
        {
            if (_root != null)
            {
                GameplayUI.AllowPauseKeybind = true;
                DynamicMap.AllowedToOpen = true;
            }
            _root = null;
            _point = null;
            _selected = null;
            _entries.Clear();
            _layoutChain.Clear();
            _preview = null;
            _followProxy = null;
            _sell = null;
            _sellText = null;
            _packFob = null;
            _sellTarget = null;
            _sellMode = false;
            _sellEntries.Clear();
            _buySelected = null;
            _buttonPrefab = null;
            _tabsRow = null;
            _tabsTemplate = null;
            _builtNaval = false;
            _naval = false;
            _nextRefresh = 0f;
        }

        private static int _restorePauseKeyFrame = -1;

        public static void Tick()
        {
            if (_restorePauseKeyFrame >= 0 && Time.frameCount >= _restorePauseKeyFrame && !IsOpen)
            {
                _restorePauseKeyFrame = -1;
                GameplayUI.AllowPauseKeybind = true;
            }
            if (!IsOpen) return;
            if (!GameManager.GetLocalPlayer(out Player player)
                || !(_naval ? ShipShop.IsNavalBase(_point != null ? _point.Airbase : null, player.HQ) : VehicleShop.IsOwn(_point, player.HQ)))
            {
                Close();
                return;
            }
            if (GameManager.playerInput != null && GameManager.playerInput.GetButton("Pause") || Input.GetKeyDown(KeyCode.Escape))
            {
                if (_confirm.activeSelf) HideConfirm();
                else Back();
                return;
            }
            if (HandleGamepad()) return;
            if (Time.unscaledTime >= _nextRefresh) Refresh();
            UpdateEscalation();
            if (_light != null && _preview != null)
            {
                _light.enabled = NetworkSceneSingleton<LevelInfo>.i != null
                    && (NetworkSceneSingleton<LevelInfo>.i.timeOfDay < 6f || NetworkSceneSingleton<LevelInfo>.i.timeOfDay > 18f);
            }
        }

        private static bool HandleGamepad()
        {
            if (_confirm.activeSelf)
            {
                if (MenuGamepad.Confirm) ConfirmOk();
                else if (MenuGamepad.Back) HideConfirm();
                return !IsOpen;
            }
            if (MenuGamepad.Back)
            {
                Back();
                return true;
            }
            if (MenuGamepad.Confirm)
            {
                if (_deploy.interactable) Deploy();
                return false;
            }
            if (InputGate.JoystickButtonDown(GameActions.Gear))
            {
                SetSellMode(!_sellMode);
                return false;
            }
            if (MenuGamepad.NextTab && !_sellMode) CycleTab(1);
            else if (MenuGamepad.PreviousTab && !_sellMode) CycleTab(-1);
            if (MenuGamepad.Extra) CycleDepot(1);

            Vector2Int step = MenuGamepad.Step();
            if (step != Vector2Int.zero) MoveSelection(step);
            return false;
        }

        private static void CycleTab(int step)
        {
            if (_tabs.Count == 0) return;
            int index = _tabs.FindIndex(tab => tab.type == _tab);
            index = ((index < 0 ? 0 : index + step) % _tabs.Count + _tabs.Count) % _tabs.Count;
            SelectTab(_tabs[index].type);
            ScrollToSelected();
        }

        private static void MoveSelection(Vector2Int step)
        {
            var visible = new List<Entry>();
            foreach (Entry entry in _sellMode ? _sellEntries : _entries)
            {
                if (entry.Root.activeSelf) visible.Add(entry);
            }
            if (visible.Count == 0) return;
            int index = Mathf.Max(visible.IndexOf(_selected), 0);
            int columns = GridColumns();
            int delta = step.x != 0 ? step.x : -step.y * columns;
            int next = index + delta;
            if (step.x != 0) next = (next % visible.Count + visible.Count) % visible.Count;
            else if (next < 0 || next >= visible.Count) return;
            Select(visible[next]);
            ScrollToSelected();
        }

        private static int GridColumns()
        {
            GridLayoutGroup layout = _grid != null ? _grid.GetComponent<GridLayoutGroup>() : null;
            if (layout == null) return 1;
            float width = _grid.rect.width - layout.padding.left - layout.padding.right;
            return Mathf.Max(1, Mathf.FloorToInt((width + layout.spacing.x) / (layout.cellSize.x + layout.spacing.x)));
        }

        private static void ScrollToSelected()
        {
            if (_selected == null || _gridViewport == null || _grid == null) return;
            GridLayoutGroup layout = _grid.GetComponent<GridLayoutGroup>();
            if (layout == null) return;
            int index = 0;
            foreach (Entry entry in _sellMode ? _sellEntries : _entries)
            {
                if (entry == _selected) break;
                if (entry.Root.activeSelf) index++;
            }
            int row = index / GridColumns();
            float rowHeight = layout.cellSize.y + layout.spacing.y;
            float top = layout.padding.top + row * rowHeight;
            float bottom = top + layout.cellSize.y;
            float view = _gridViewport.rect.height;
            float position = _grid.anchoredPosition.y;
            if (top < position) position = top;
            else if (bottom > position + view) position = bottom - view;
            float max = Mathf.Max(0f, _grid.rect.height - view);
            _grid.anchoredPosition = new Vector2(_grid.anchoredPosition.x, Mathf.Clamp(position, 0f, max));
        }

        private static void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (!GameManager.GetLocalPlayer(out Player player) || player.HQ == null) return;
            FactionHQ hq = player.HQ;

            _playerName.text = player.GetDisplayName(PlayerNameContext.Other);
            _rank.text = string.Format("Rank {0}", player.PlayerRank);
            _funds.text = UnitConverter.ValueReading(player.Allocation);
            SaleRoster.Refresh(player, _point, _naval, _sellMode);
            _depotName.text = DepotName(_point);

            _factionLabel.text = hq.faction.factionExtendedName;
            _factionScore.text = hq.factionScore.ToString("F1");
            _factionFunds.text = UnitConverter.ValueReading(hq.factionFunds);
            _warheads.text = hq.GetWarheadStockpile().ToString();
            if (_factionLogo != null) _factionLogo.sprite = hq.faction.factionColorLogo;

            if (_sellMode)
            {
                SyncSellEntries();
                if (_confirm.activeSelf && (_sellTarget == null || _sellTarget.disabled || _selected?.Vehicle != _sellTarget ||
                    _selected.Quote.Status != VehicleShop.Result.ReadyToSell || _selected.Price != _confirmedRefund))
                {
                    HideConfirm();
                    ShowNotice("Sale details changed. Review before confirming.");
                }
            }
            foreach (Entry entry in _sellMode ? _sellEntries : _entries)
            {
                if (!_sellMode)
                {
                    float price = UnitPrice(entry.Definition);
                    if (!Mathf.Approximately(entry.Price, price))
                    {
                        entry.Price = price;
                        if (entry.PriceText != null) entry.PriceText.text = UnitConverter.ValueReading(price);
                    }
                }
                bool available = _sellMode ? entry.Quote.Status == VehicleShop.Result.ReadyToSell : Availability(player, entry, out _) == null;
                Color color = available ? Color.white : Color.grey;
                bool active = entry == _selected;
                entry.Icon.color = color;
                if (entry.Label != null) entry.Label.color = color;
                if (entry.PriceText != null) entry.PriceText.color = color;
                if (entry.Thumbnail != null)
                {
                    if (entry.Thumbnail.texture == null)
                    {
                        Texture2D texture = VehicleThumbnails.Get(entry.Definition);
                        if (texture != null)
                        {
                            entry.Thumbnail.texture = texture;
                            entry.Thumbnail.enabled = true;
                            entry.Icon.enabled = false;
                        }
                    }
                    entry.Thumbnail.color = color;
                }
                if (entry.Border != null)
                {
                    entry.Border.enabled = active;
                    entry.Border.color = color;
                }
                if (entry.Background != null) entry.Background.color = active ? Color.black : CardBackground;
            }

            UpdateDetails(player);
            UpdateSell();
            FitStats();
        }

        private static void UpdateSell()
        {
            if (_sell == null) return;
            _sell.interactable = true;
            if (_sellText != null)
            {
                string slots = SaleRoster.Total < 0 ? "" : "  " + SaleRoster.Total + "/" + VehicleAccess.MaxVehiclesPerPlayer;
                _sellText.text = (_sellMode ? "BUY" : "SELL") + (_naval ? " SHIP" : " VEHICLE") + slots;
                _sellText.enableAutoSizing = true;
                _sellText.fontSizeMin = 11f;
                _sellText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            }
            if (_packFob != null) _packFob.gameObject.SetActive(!_sellMode && _point != null && _point.IsFob);
        }

        private static void Back()
        {
            if (_sellMode) SetSellMode(false);
            else Close();
        }

        private static void SetSellMode(bool sell)
        {
            if (_sellMode == sell) return;
            HideConfirm();
            _sellMode = sell;
            SaleRoster.Reset();
            if (_tabsRow != null) _tabsRow.SetActive(!sell);
            ApplyModeLabels();
            if (sell)
            {
                _buySelected = _selected;
                foreach (Entry entry in _entries) entry.Root.SetActive(false);
                _selected = null;
                Show(null, true);
            }
            else
            {
                ClearSellEntries();
                _selected = null;
                SelectTab(_tab);
                Show(_buySelected != null && _buySelected.Root.activeSelf ? _buySelected : FirstVisible(), true);
            }
            RebuildLayout();
            Refresh();
        }

        private static void ApplyModeLabels()
        {
            if (_priceLabel != null) _priceLabel.text = _sellMode ? "Refund :\n\n" : "Price :\n\n";
            if (_remainingLabel != null) _remainingLabel.text = _sellMode ? "Funds after :\n\n" : "Remaining :\n\n";
            if (_infoLabel1 != null) _infoLabel1.text = _sellMode ? "Hull :\n\n" : "Range :\n\n";
            if (_infoLabel2 != null) _infoLabel2.text = _sellMode ? "Ammo :\n\n" : "Cooldown :\n\n";
        }

        private static void SyncSellEntries()
        {
            var rows = new List<(Unit unit, SaleQuote quote)>();
            if (SaleRoster.Quotes != null)
            {
                foreach (SaleQuote quote in SaleRoster.Quotes)
                {
                    if (!UnitRegistry.TryGetUnit(new PersistentID { Id = quote.Id }, out Unit unit) ||
                        unit == null || unit.disabled || unit.definition == null ||
                        !(_naval ? unit is Ship : unit is GroundVehicle)) continue;
                    rows.Add((unit, quote));
                }
            }

            rows.Sort((a, b) => a.quote.Id.CompareTo(b.quote.Id));
            bool same = rows.Count == _sellEntries.Count;
            for (int i = 0; same && i < rows.Count; i++)
                same = _sellEntries[i].Vehicle == rows[i].unit;
            Unit selected = _selected?.Vehicle;
            if (!same) ClearSellEntries();
            Entry keep = null;
            for (int i = 0; i < rows.Count; i++)
            {
                var (unit, quote) = rows[i];
                Entry entry = same ? _sellEntries[i] : CreateButton(_buttonPrefab, _grid, unit.definition);
                if (entry == null) continue;
                if (!same)
                {
                    entry.Vehicle = unit;
                    entry.Root.name = "SellButton_" + quote.Id;
                    _sellEntries.Add(entry);
                }
                bool statusChanged = same && entry == _selected && entry.Quote.Status != quote.Status;
                entry.Quote = quote;
                if (statusChanged) Show(entry, true);
                entry.Price = quote.Refund;
                string price = "+" + UnitConverter.ValueReading(quote.Refund);
                bool ready = quote.Status == VehicleShop.Result.ReadyToSell;
                if (entry.PriceText != null) entry.PriceText.text = ready ? price : "LOCKED";
                if (entry.Hover != null) entry.Hover.SetText(entry.Definition.unitName + "\n" +
                    (ready ? price : VehicleShop.Describe(quote.Status, entry.Definition as VehicleDefinition)));
                if (unit == selected) keep = entry;
            }
            if (same) return;
            RebuildLayout();
            Show(keep ?? _sellEntries.Find(e => e.Quote.Status == VehicleShop.Result.ReadyToSell)
                ?? (_sellEntries.Count > 0 ? _sellEntries[0] : null), true);
        }

        private static void ClearSellEntries()
        {
            foreach (Entry entry in _sellEntries)
            {
                if (entry.Root == null) continue;
                entry.Root.SetActive(false);
                Object.Destroy(entry.Root);
            }
            _sellEntries.Clear();
            if (_selected != null && !ReferenceEquals(_selected.Vehicle, null)) _selected = null;
        }

        private static void UpdateSellDetails(Player player)
        {
            _unaffordable?.SetActive(false);
            _insufficientFunds?.SetActive(false);
            _insufficientRank?.SetActive(false);
            _deployText.text = "SELL >";
            Unit vehicle = _selected?.Vehicle;
            string radius = UnitConverter.DistanceReading(_point.SaleRadius(_naval));
            if (vehicle == null || vehicle.disabled)
            {
                _vehicleName.text = "";
                _description.text = !ClientLink.HostCompatible ? "Compatible host required"
                    : SaleRoster.Quotes == null ? "Checking purchases..."
                    : SaleRoster.Quotes.Length > 0 ? "Waiting for vehicle data..."
                    : (_naval ? "No ships" : "No ground vehicles") + " owned in this faction.\n"
                        + "Park within " + radius + " of " + _point.Name + " and exit to sell.";
                _priceValue.text = _typeValue.text = _remainingValue.text = _infoValue1.text = _infoValue2.text = "-";
                _deploy.interactable = false;
                return;
            }

            UnitDefinition definition = _selected.Definition;
            SaleQuote quote = _selected.Quote;
            bool ready = quote.Status == VehicleShop.Result.ReadyToSell;
            _vehicleName.text = definition.unitName;
            Transform anchor = _point.SaleAnchor(_naval);
            Vector3 delta = anchor != null ? vehicle.transform.position - anchor.position : Vector3.zero;
            if (_naval) delta.y = 0f;
            _description.text = (ready ? "" : "<color=#FF8080>" + VehicleShop.Describe(quote.Status, definition as VehicleDefinition) + "</color>\n")
                + UnitConverter.DistanceReading(delta.magnitude) + " from " + _point.Name + " · Sell radius " + radius + "\n" + definition.description;
            _priceValue.text = "+" + UnitConverter.ValueReading(quote.Refund);
            _typeValue.text = UnitTypeName(definition);
            _remainingValue.text = UnitConverter.ValueReading(player.Allocation + quote.Refund);
            _infoValue1.text = quote.Hull + "%";
            _infoValue2.text = quote.Ammo + "%";
            if (ready && _noticeText != null && Time.unscaledTime < _noticeUntil)
                _description.text = "<color=#FFCC80>" + _noticeText + "</color>\n" + _description.text;
            _deploy.interactable = ready && !PurchaseClient.SalePending;
            _deployText.text = PurchaseClient.SalePending ? "SELLING..." : ready ? "SELL >" : "UNAVAILABLE";
        }

        private static void Sell()
        {
            Unit vehicle = _selected?.Vehicle;
            if (PurchaseClient.SalePending || vehicle == null || vehicle.disabled || _selected.Quote.Status != VehicleShop.Result.ReadyToSell ||
                !GameManager.GetLocalPlayer(out Player player)) return;
            _sellTarget = vehicle;
            _confirmedRefund = _selected.Price;
            _confirmTitle.text = "Sell " + _selected.Definition.unitName + " ?";
            _confirmValues.text = UnitConverter.ValueReading(player.Allocation) + " \n+" + UnitConverter.ValueReading(_confirmedRefund)
                + " \n\n" + UnitConverter.ValueReading(player.Allocation + _confirmedRefund);
            _confirm.SetActive(true);
            _confirm.transform.SetAsLastSibling();
        }

        private static void ConfirmOk()
        {
            if (!_confirm.activeSelf) return;
            if (!_sellMode)
            {
                ConfirmDeploy();
                return;
            }
            Unit vehicle = _sellTarget;
            HideConfirm();
            if (vehicle != null && !vehicle.disabled && _selected?.Vehicle == vehicle)
                PurchaseClient.Sell(_point, vehicle, _confirmedRefund);
            Refresh();
        }

        private static void HideConfirm()
        {
            _sellTarget = null;
            if (_confirm != null) _confirm.SetActive(false);
        }

        private static string Availability(Player player, Entry entry, out bool restricted)
        {
            restricted = true;
            if (SaleRoster.Full) return "Vehicle limit reached. Sell a vehicle in GRD or a ship in NVL.";
            if (entry.Definition is ShipDefinition ship)
            {
                if (!ShipShop.IsNavalBase(_point != null ? _point.Airbase : null, player.HQ)) return "Ships cannot be purchased at this base";
                VehicleShop.Result shipRestriction = ShipShop.Restriction(player, ship);
                if (shipRestriction != VehicleShop.Result.Purchased) return ShipShop.RestrictionText(shipRestriction, ship);
                float shipCooldown = PurchaseClient.ShipCooldownRemaining(_point);
                if (shipCooldown > 0f) return string.Format("Unavailable for {0:F0}s", Mathf.Ceil(shipCooldown));
                if (entry == _selected)
                {
                    if (entry.CheckedBase != _point.Airbase || Time.unscaledTime >= entry.CheckAgain)
                    {
                        entry.CheckedBase = _point.Airbase;
                        entry.CheckAgain = Time.unscaledTime + 2f;
                        bool found = NavalSpots.TryFind(_point.Airbase, ship, out Vector3 spot, out Quaternion rotation);
                        if (found && (_preview == null ||
                            (_preview.transform.position - (spot + Vector3.up * ship.spawnOffset.y)).sqrMagnitude > 1f))
                        {
                            DestroyPreview();
                            CreatePreview(ship, spot, rotation);
                        }
                        else if (!found && entry.WaterAvailable) FocusBase();
                        entry.WaterAvailable = found;
                    }
                    if (!entry.WaterAvailable) return "No clear deep water near this base";
                }
                restricted = false;
                if (player.Allocation < entry.Price) return "Insufficient funds";
                return null;
            }

            var vehicle = entry.Definition as VehicleDefinition;
            if (vehicle == null) return "Unavailable";
            if (player.HQ.preventDonation && (_point == null || !_point.IsAirbase)) return "Purchasing vehicles is disabled in this mission";
            VehicleShop.Result restriction = VehicleShop.Restriction(player, vehicle);
            if (restriction != VehicleShop.Result.Purchased) return VehicleShop.RestrictionText(restriction, vehicle);
            float cooldown = PurchaseClient.CooldownRemaining(_point, vehicle);
            if (cooldown > 0f) return string.Format("Unavailable for {0:F0}s", Mathf.Ceil(cooldown));
            restricted = false;
            if (player.Allocation < entry.Price) return "Insufficient funds";
            return null;
        }

        private static void UpdateDetails(Player player)
        {
            if (_sellMode)
            {
                UpdateSellDetails(player);
                return;
            }
            if (_selected == null)
            {
                _vehicleName.text = "";
                _description.text = "Nothing Selected";
                _deploy.interactable = false;
                return;
            }

            UnitDefinition definition = _selected.Definition;
            VehicleDefinition vehicleDef = definition as VehicleDefinition;
            ShipDefinition shipDef = definition as ShipDefinition;
            string reason = Availability(player, _selected, out bool restricted);
            _vehicleName.text = definition.unitName;
            bool isStatic = vehicleDef != null && VehicleDriver.IsStaticDefinition(vehicleDef);
            string staticNote = isStatic
                ? "<color=#C8C8C8>Static emplacement: turret control only" + (vehicleDef.CanSlingLoad ? ", transported by helicopter sling" : "") + "</color>\n"
                : "";
            string notice = reason ?? (_noticeText != null && Time.unscaledTime < _noticeUntil ? _noticeText : null);
            _description.text = (notice != null ? "<color=#FF8080>" + notice + "</color>\n" : "") + staticNote + definition.description;

            _priceValue.text = UnitConverter.ValueReading(_selected.Price);
            _typeValue.text = UnitTypeName(definition) + (isStatic ? " (STATIC)" : "");
            _remainingValue.text = UnitConverter.ValueReading(player.Allocation - _selected.Price);
            _infoValue1.text = UnitConverter.DistanceReading(MaxWeaponRange(definition));
            _infoValue2.text = string.Format("{0:F0}s", shipDef != null ? ShipShop.Cooldown : VehicleShop.Cooldown(vehicleDef));

            bool unaffordable = player.Allocation < _selected.Price;
            if (_unaffordable != null) _unaffordable.SetActive(unaffordable);
            if (_insufficientFunds != null) _insufficientFunds.SetActive(unaffordable);
            bool rankRestricted = shipDef != null
                ? ShipShop.Restriction(player, shipDef) == VehicleShop.Result.Rank
                : VehicleShop.Restriction(player, vehicleDef) == VehicleShop.Result.Rank;
            if (_insufficientRank != null) _insufficientRank.SetActive(rankRestricted);

            _deploy.interactable = reason == null && !PurchaseClient.Pending;
            _deployText.text = reason == null ? "DEPLOY >" : (restricted ? "UNAVAILABLE" : "INSUFFICIENT FUNDS");
        }

        private static void UpdateEscalation()
        {
            MissionManager mission = NetworkSceneSingleton<MissionManager>.i;
            if (mission == null || _escalationPointer == null) return;
            float current = mission.currentEscalation;
            Color baseColor = Color.grey, tactical = Color.yellow, strategic = Color.red;
            Vector3 position;
            Color color;
            string text;
            if (current < mission.tacticalThreshold)
            {
                float t = Mathf.InverseLerp(0f, mission.tacticalThreshold, current);
                position = Vector3.Lerp(_conventionalStart.position, _tacticalStart.position, t);
                color = Color.Lerp(baseColor, tactical, t);
                text = "NON-NUCLEAR";
            }
            else if (current < mission.strategicThreshold)
            {
                float t = Mathf.InverseLerp(mission.tacticalThreshold, mission.strategicThreshold, current);
                position = Vector3.Lerp(_tacticalStart.position, _strategicStart.position, t);
                color = Color.Lerp(tactical, strategic, t);
                text = "TACTICAL NUCLEAR";
            }
            else
            {
                float t = Mathf.InverseLerp(mission.strategicThreshold, 2f * mission.strategicThreshold, current);
                position = Vector3.Lerp(_strategicStart.position, _strategicEnd.position, t);
                color = strategic;
                text = "STRATEGIC NUCLEAR";
            }
            _escalationPointer.transform.position = position;
            _escalationPointer.color = color;
            if (_escalationText != null)
            {
                _escalationText.color = color;
                _escalationText.text = text;
            }
            if (_escalationUnderline != null) _escalationUnderline.color = color;
        }

        private static void ShowWeapon(UnitDefinition definition)
        {
            WeaponInfo info = MainWeapon(definition);
            bool show = info != null && info.weaponIcon != null;
            _weaponImageArea.SetActive(show);
            _weaponInfoArea.SetActive(show);
            if (!show) return;

            _weaponImage.sprite = info.weaponIcon;
            Missile missile = info.weaponPrefab != null ? info.weaponPrefab.GetComponent<Missile>() : null;
            MissileSeeker seeker = info.weaponPrefab != null ? info.weaponPrefab.GetComponent<MissileSeeker>() : null;
            _seeker.text = seeker != null ? seeker.GetSeekerType() : (info.energy ? "Laser" : "Gun");
            _range.text = "R: " + UnitConverter.DistanceReading(info.targetRequirements.maxRange);
            _ap.text = missile != null ? string.Format("AP: {0}", missile.GetPierce()) : string.Format("AP: {0}", info.pierceDamage);
            _he.text = "HE: " + UnitConverter.YieldReading(missile != null ? missile.GetYield() : info.blastDamage);
            _rcs.text = missile != null ? string.Format("RCS: {0}", missile.definition.radarSize) : "-";
            _cost.text = missile != null ? "C: " + UnitConverter.ValueReading(info.costPerRound) : "-";
        }

        private static void ShowStats(UnitDefinition definition)
        {
            if (_stats == null) return;
            var sb = new System.Text.StringBuilder();
            VehicleDefinition vehicleDef = definition as VehicleDefinition;
            GroundVehicle vehicle = vehicleDef != null && definition.unitPrefab != null ? definition.unitPrefab.GetComponent<GroundVehicle>() : null;
            bool isStatic = vehicleDef != null && VehicleDriver.IsStaticDefinition(vehicleDef);
            if (isStatic) StatLine(sb, "Mobility", "Static");
            else if (vehicle != null && GameAccess.GroundVehicleTopSpeedOnroad != null && GameAccess.GroundVehicleTopSpeedOffroad != null)
            {
                StatLine(sb, "Road", UnitConverter.SpeedReadingGround(GameAccess.GroundVehicleTopSpeedOnroad(vehicle) / 3.6f));
                StatLine(sb, "Off-road", UnitConverter.SpeedReadingGround(GameAccess.GroundVehicleTopSpeedOffroad(vehicle) / 3.6f));
            }
            else if (definition is ShipDefinition)
            {
                StatLine(sb, "Length", UnitConverter.DistanceReading(definition.length));
                StatLine(sb, "Beam", UnitConverter.DistanceReading(definition.width));
            }
            StatLine(sb, "Mass", UnitConverter.WeightReading(definition.mass));
            StatLine(sb, "Armor", definition.armorTier.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));

            var features = new List<string>();
            if (vehicle != null && VehicleDeploy.CanDeploy(vehicle)) features.Add(isStatic ? "Self-deploying" : "Deployable");
            if (features.Count > 0) sb.Append(string.Join(", ", features)).Append('\n');

            var weapons = new List<string>();
            var ammo = new Dictionary<string, int>();
            if (definition.unitPrefab != null)
            {
                foreach (Weapon weapon in definition.unitPrefab.GetComponentsInChildren<Weapon>(true))
                {
                    WeaponInfo info = weapon != null ? weapon.info : null;
                    if (info == null || info.cargo || info.troops || info.sling || string.IsNullOrEmpty(info.weaponName)) continue;
                    string name = !string.IsNullOrEmpty(info.shortName) ? info.shortName : info.weaponName;
                    if (!ammo.ContainsKey(name))
                    {
                        weapons.Add(name);
                        ammo[name] = 0;
                    }
                    ammo[name] += weapon is Gun gun ? gun.GetFullAmmo() : weapon.ammo;
                }
            }
            foreach (string weapon in weapons)
            {
                int rounds = ammo[weapon];
                sb.Append(weapon).Append(rounds > 0 ? " x" + rounds : "").Append('\n');
            }
            _stats.text = sb.ToString().TrimEnd('\n');
        }

        private static void StatLine(System.Text.StringBuilder sb, string label, string value)
        {
            sb.Append(label).Append(" :<pos=50%>").Append(value).Append('\n');
        }

        private static void BuildSellButton(Transform back)
        {
            if (back == null) return;
            GameObject go = Object.Instantiate(back.gameObject, back.parent, false);
            go.name = "SellButton";
            LayoutElement layout = go.GetComponent<LayoutElement>();
            if (layout == null) layout = go.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            var source = (RectTransform)back;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.sizeDelta = source.sizeDelta;
            rect.anchoredPosition = source.anchoredPosition + new Vector2(0f, source.rect.height + SellButtonGap);
            _sell = go.GetComponent<Button>();
            if (_sell == null) return;
            _sell.onClick = new Button.ButtonClickedEvent();
            _sell.onClick.AddListener(() => SetSellMode(!_sellMode));
            _sellText = go.GetComponentInChildren<TMP_Text>(true);
            if (_sellText != null) _sellText.text = "SELL VEHICLE";

            GameObject packGo = Object.Instantiate(back.gameObject, back.parent);
            packGo.name = "PackFobButton";
            var packRect = (RectTransform)packGo.transform;
            packRect.anchorMin = source.anchorMin;
            packRect.anchorMax = source.anchorMax;
            packRect.pivot = source.pivot;
            packRect.sizeDelta = source.sizeDelta;
            packRect.anchoredPosition = rect.anchoredPosition + new Vector2(0f, source.rect.height + SellButtonGap);
            _packFob = packGo.GetComponent<Button>();
            if (_packFob != null)
            {
                _packFob.onClick = new Button.ButtonClickedEvent();
                _packFob.onClick.AddListener(PackUpFob);
                TMP_Text packText = packGo.GetComponentInChildren<TMP_Text>(true);
                if (packText != null) packText.text = "PACK UP FOB";
                packGo.SetActive(false);
            }
        }

        private static void PackUpFob()
        {
            if (_point == null || !_point.IsFob) return;
            Building fob = _point.Fob;
            Close();
            FobSystem.PackUp(fob);
        }

        private static readonly Vector3[] _corners = new Vector3[4];

        private static void FitStats()
        {
            Button topBtn = _packFob != null && _packFob.gameObject.activeSelf ? _packFob : _sell;
            if (_stats == null || topBtn == null || !(_stats.rectTransform.parent is RectTransform panel)) return;
            ((RectTransform)topBtn.transform).GetWorldCorners(_corners);
            float bottom = panel.InverseTransformPoint(_corners[1]).y - panel.rect.yMin + SellButtonGap;
            RectTransform rect = _stats.rectTransform;
            if (bottom > 0f && Mathf.Abs(rect.offsetMin.y - bottom) > 0.5f) rect.offsetMin = new Vector2(rect.offsetMin.x, bottom);
        }

        private static void BuildStats(Transform root)
        {
            Transform panel = root.Find("LowRow/LeftPanel");
            if (panel == null || _typeLabel == null) return;
            var go = new GameObject("VehicleStats", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(panel, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(12f, 52f);
            rect.offsetMax = new Vector2(-10f, -10f);

            _stats = go.AddComponent<TextMeshProUGUI>();
            _stats.font = _typeLabel.font;
            _stats.fontSharedMaterial = _typeLabel.fontSharedMaterial;
            _stats.color = _typeLabel.color;
            _stats.alignment = TextAlignmentOptions.TopLeft;
            _stats.enableAutoSizing = true;
            _stats.fontSizeMax = _typeLabel.fontSize * 0.8f;
            _stats.fontSizeMin = 8f;
            _stats.raycastTarget = false;
            _stats.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _stats.overflowMode = TextOverflowModes.Overflow;
        }

        private static WeaponInfo MainWeapon(UnitDefinition definition)
        {
            WeaponInfo best = null;
            if (definition.unitPrefab == null) return null;
            foreach (Weapon weapon in definition.unitPrefab.GetComponentsInChildren<Weapon>(true))
            {
                WeaponInfo info = weapon != null ? weapon.info : null;
                if (info == null || info.cargo || info.troops || info.sling) continue;
                if (best == null || info.targetRequirements.maxRange > best.targetRequirements.maxRange) best = info;
            }
            return best;
        }

        private static float MaxWeaponRange(UnitDefinition definition)
        {
            WeaponInfo info = MainWeapon(definition);
            return info != null ? info.targetRequirements.maxRange : 0f;
        }

        private static void Select(Entry entry, bool force = false)
        {
            if (entry == null || (!force && entry == _selected)) return;
            Show(entry, force);
            Refresh();
        }

        private static void Show(Entry entry, bool force)
        {
            if (!force && entry == _selected) return;
            _selected = entry;
            if (entry == null)
            {
                DestroyPreview();
                if (_sellMode) FocusBase();
                _weaponImageArea.SetActive(false);
                _weaponInfoArea.SetActive(false);
                if (_stats != null) _stats.text = "";
                return;
            }
            ShowWeapon(entry.Definition);
            ShowStats(entry.Definition);
            if (_sellMode)
            {
                if (entry.Vehicle != null && entry.Quote.Status == VehicleShop.Result.ReadyToSell) ShowVehicle(entry);
                else FocusBase();
            }
            else ShowPreview(entry.Definition);
        }

        private static void SelectTab(int type)
        {
            if (_sellMode) return;
            _tab = type;
            foreach ((Button button, int tabType) in _tabs) PaintTab(button, tabType == _tab);
            foreach (Entry entry in _entries)
            {
                bool allowed = !VehicleAccess.IsBlacklisted(entry.Definition);
                entry.Root.SetActive(allowed && (_tab < 0 || UnitTypeIndex(entry.Definition) == _tab));
            }
            if (_selected == null || !_selected.Root.activeSelf) Select(FirstVisible());
            RebuildLayout();
        }

        private static void RebuildLayout()
        {
            if (_grid == null || !_grid.gameObject.activeInHierarchy) return;
            RebuildChain();
            if (_gridViewport != null && _gridViewportLayout != null)
            {
                GridLayoutGroup layout = _grid.GetComponent<GridLayoutGroup>();
                float padding = layout != null ? layout.padding.top + layout.padding.bottom : 0f;
                float max = padding + MaxRows * CardSize.y + (MaxRows - 1) * CardSpacing;
                float height = Mathf.Min(LayoutUtility.GetPreferredHeight(_grid), max);
                _gridViewportLayout.minHeight = height;
                _gridViewportLayout.preferredHeight = height;
                _gridViewport.sizeDelta = new Vector2(_gridViewport.sizeDelta.x, height);
                _grid.anchoredPosition = Vector2.zero;
                RebuildChain();
            }
        }

        private static void RebuildChain()
        {
            foreach (RectTransform rect in _layoutChain)
            {
                if (rect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            }
        }

        private static Entry FirstVisible()
        {
            foreach (Entry entry in _entries)
            {
                if (entry.Root.activeSelf) return entry;
            }
            return _entries.Count > 0 ? _entries[0] : null;
        }

        private static void CycleDepot(int step)
        {
            if (!GameManager.GetLocalHQ(out FactionHQ hq)) return;
            List<PurchasePoint> points = _naval ? ShipShop.AllOwnBases(hq) : PurchasePoint.AllOwn(hq);
            if (points.Count == 0) return;
            int index = points.IndexOf(_point);
            _point = points[((index < 0 ? 0 : index + step) % points.Count + points.Count) % points.Count];
            SaleRoster.Reset();
            HideConfirm();
            if (!_sellMode && _selected != null) ShowPreview(_selected.Definition);
            Refresh();
        }

        private static void Deploy()
        {
            if (_sellMode)
            {
                Sell();
                return;
            }
            if (_selected == null || !GameManager.GetLocalPlayer(out Player player)) return;
            _sellTarget = null;
            _confirmTitle.text = "Deploy " + _selected.Definition.unitName + " ?";
            _confirmValues.text = UnitConverter.ValueReading(player.Allocation) + " \n-" + UnitConverter.ValueReading(_selected.Price)
                + " \n\n" + UnitConverter.ValueReading(player.Allocation - _selected.Price);
            _confirm.SetActive(true);
            _confirm.transform.SetAsLastSibling();
        }

        private static void ConfirmDeploy()
        {
            _confirm.SetActive(false);
            if (_sellMode || _selected == null || _point == null || !_deploy.interactable) return;
            PurchasePoint point = _point;
            UnitDefinition definition = _selected.Definition;
            if (definition is ShipDefinition ship) PurchaseClient.RequestShip(point, ship, true);
            else if (definition is VehicleDefinition vehicle) PurchaseClient.Request(point, vehicle, true);
        }

        private static void ShowPreview(UnitDefinition definition)
        {
            DestroyPreview();
            if (_point == null || _point.Anchor == null) return;

            Transform anchor = _point.Anchor;
            Vector3 point = anchor.position;
            Quaternion rotation = Quaternion.identity;
            if (definition is ShipDefinition ship)
            {
                bool found = NavalSpots.TryFind(_point.Airbase, ship, out Vector3 shipSpot, out Quaternion shipRot);
                if (_selected != null && _selected.Definition == definition)
                {
                    _selected.CheckedBase = _point.Airbase;
                    _selected.WaterAvailable = found;
                    _selected.CheckAgain = Time.unscaledTime + 2f;
                }
                if (!found)
                {
                    FocusBase();
                    return;
                }
                point = shipSpot;
                rotation = shipRot;
            }
            else if (definition is VehicleDefinition vehicleDef && _point.IsAirbase
                && AirbaseSpots.TryFind(_point.Airbase, anchor, vehicleDef, out Vector3 spot, out Quaternion spotRotation))
            {
                point = spot;
                rotation = spotRotation;
            }
            else if (definition is VehicleDefinition fobVehicle && _point.IsFob
                && FobSystem.TryFindSpawnSpot(_point.Fob, fobVehicle, out Vector3 fobSpot, out Quaternion fobRot))
            {
                point = fobSpot;
                rotation = fobRot;
            }
            else if (definition is VehicleDefinition lcVehicle && _point.IsShip
                && PurchaseServer.TryFindShipLandingSpot(_point.Ship, lcVehicle, out Vector3 lcSpot, out Quaternion lcRot))
            {
                point = lcSpot;
                rotation = lcRot;
            }
            else
            {
                if (Physics.Raycast(point + Vector3.up * PadProbeHeight, Vector3.down, out RaycastHit hit, PadProbeDepth,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y > Datum.LocalSeaY)
                {
                    point = hit.point;
                }
                Vector3 forward = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
            CreatePreview(definition, point, rotation);
        }

        private static void CreatePreview(UnitDefinition definition, Vector3 point, Quaternion rotation)
        {
            _preview = VehiclePreview.Create(definition, point, rotation);
            if (_preview == null) return;

            float focusHeight = definition is ShipDefinition ? Mathf.Max(2f, definition.height * 0.35f) : 1.75f;
            Focus(point, VehiclePreview.ViewDistance(definition), null, focusHeight);
            if (_light != null)
            {
                float lightHeight = definition is ShipDefinition ? Mathf.Max(40f, definition.height * 2f) : 20f;
                _light.transform.position = point + Vector3.up * lightHeight + Vector3.forward * 10f;
                _light.transform.LookAt(point);
            }
        }

        private static void FocusBase()
        {
            DestroyPreview();
            Transform anchor = _point?.SaleAnchor(_naval);
            if (anchor != null) Focus(anchor.position, 120f, anchor);
        }

        private static void ShowVehicle(Entry entry)
        {
            DestroyPreview();
            Transform target = entry.Vehicle.transform;
            float height = _naval ? Mathf.Max(2f, entry.Definition.height * 0.35f) : 1.75f;
            Focus(target.position, VehiclePreview.ViewDistance(entry.Definition), target, height);
            if (_light != null)
            {
                _light.transform.position = target.position + Vector3.up * 20f + Vector3.forward * 10f;
                _light.transform.LookAt(target.position);
            }
        }

        private static void Focus(Vector3 point, float viewDistance, Transform target = null, float centerHeight = 1.75f)
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            if (cam == null) return;
            CameraSelectionState state = cam.selectionState;
            cam.SetFollowingUnit(null);
            cam.SwitchState(state);

            Vector3 center = point + Vector3.up * centerHeight;
            Transform proxy = GameAccess.SelectionCameraFollowProxy(state);
            if (proxy != null) Object.Destroy(proxy.gameObject);
            _followProxy = new GameObject("CameraFollowProxy").transform;
            _followProxy.SetPositionAndRotation(center, Quaternion.identity);

            GameAccess.SelectionCameraFixedTarget(state) = false;
            GameAccess.SelectionCameraAllowMoveToDropFocus(state) = false;
            GameAccess.SelectionCameraTarget(state) = target != null ? target : _preview.transform;
            GameAccess.SelectionCameraFollowProxy(state) = _followProxy;
            GameAccess.SelectionCameraDistance(state) = viewDistance;
            GameAccess.SelectionCameraViewDistance(state) = viewDistance;
            GameAccess.SelectionCameraOrbitalAngle(state) = 30f;

            cam.cameraPivot.SetPositionAndRotation(center, Quaternion.identity);
            cam.transform.SetPositionAndRotation(center + Vector3.forward * (viewDistance + 8f), Quaternion.LookRotation(Vector3.back, Vector3.up));
        }

        private static void DestroyPreview()
        {
            if (_preview != null) Object.Destroy(_preview);
            _preview = null;
        }

        private static bool Build()
        {
            GameplayUI ui = SceneSingleton<GameplayUI>.i;
            GameObject prefab = ui != null ? GameAccess.GameplayUIAircraftSelectionMenu(ui) : null;
            if (prefab == null || ui.gameplayCanvas == null) return false;

            bool wasActive = prefab.activeSelf;
            GameObject root;
            prefab.SetActive(false);
            try
            {
                root = Object.Instantiate(prefab, ui.gameplayCanvas.transform, false);
            }
            finally
            {
                prefab.SetActive(wasActive);
            }
            root.name = "PlayableVehicles_VehicleSelectionMenu";

            try
            {
                if (!Wire(root.transform))
                {
                    Object.Destroy(root);
                    ModLog.Warning("Vehicle selection menu: vanilla menu layout changed, using the simple purchase panel");
                    return false;
                }
            }
            catch (System.Exception e)
            {
                Object.Destroy(root);
                ModLog.Warning("Vehicle selection menu failed to build: " + e);
                return false;
            }
            _root = root;
            return true;
        }

        private static bool Wire(Transform t)
        {
            var inventory = t.GetComponentInChildren<AircraftInventoryMenu>(true);
            GameObject buttonPrefab = inventory != null ? inventory.buttonPrefab : null;
            if (buttonPrefab == null) return false;
            _buttonPrefab = buttonPrefab;

            foreach (MonoBehaviour behaviour in t.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is AircraftSelectionMenu || behaviour is AircraftInventoryMenu || behaviour is LoadoutSelector || behaviour is ContributeToFaction)
                {
                    Object.DestroyImmediate(behaviour);
                }
            }
            foreach (string path in new[] { "ReserveNotice", "ReserveConfirmation", "ReturnConfirmation", "ContributePanel", "noHangarsPanel",
                "LowRow/LeftPanel/LiverySelector", "LowRow/BottomPanel/LoadoutSelector", "LowRow/RightPanel/InfoPanel/Container/FuelSelector",
                "TopPanel/TopMiddlePanel/AirbaseInfoRow/AirbaseWarheads", "TopPanel/TopRightPanel/FactionStatsPanel/ContributeButton" })
            {
                Transform part = t.Find(path);
                if (part != null) part.gameObject.SetActive(false);
            }

            string top = "TopPanel/TopMiddlePanel/";
            _playerName = Text(t, top + "PlayerInfoRow/PilotName/PlayerName");
            _rank = Text(t, top + "PlayerInfoRow/PilotRank/RankDisplay");
            _funds = Text(t, top + "PlayerInfoRow/PilotFunds/AllocationDisplay");
            _insufficientRank = t.Find(top + "PlayerInfoRow/PilotRank/InsufficientRank")?.gameObject;
            _insufficientFunds = t.Find(top + "PlayerInfoRow/PilotFunds/InsufficientFunds")?.gameObject;
            _depotName = Text(t, top + "AirbaseInfoRow/AirbaseName");
            _vehicleName = Text(t, top + "AircraftInfoRow/AircraftName");
            SetButton(t, top + "AirbaseInfoRow/previousAirbase", () => CycleDepot(-1));
            SetButton(t, top + "AirbaseInfoRow/nextAirbase", () => CycleDepot(1));

            string escalation = "TopPanel/TopRightPanel/EscalationPanel/";
            _conventionalStart = t.Find(escalation + "Thresholds/conventionalStart");
            _tacticalStart = t.Find(escalation + "Thresholds/tacticalStart");
            _strategicStart = t.Find(escalation + "Thresholds/strategicStart");
            _strategicEnd = t.Find(escalation + "Thresholds/strategicEnd");
            _escalationPointer = t.Find(escalation + "Thresholds/escalationPointer")?.GetComponent<Image>();
            _escalationText = Text(t, escalation + "Thresholds/escalationPointer/Text (TMP)");
            _escalationUnderline = t.Find(escalation + "Thresholds/escalationPointer/Text (TMP)/underline")?.GetComponent<Image>();
            _factionLogo = t.Find(escalation + "FactionLogo")?.GetComponent<Image>();
            string stats = "TopPanel/TopRightPanel/FactionStatsPanel/";
            _factionLabel = Text(t, stats + "FactionLabel");
            _factionScore = Text(t, stats + "FactionScoreRow/FactionScore");
            _factionFunds = Text(t, stats + "FactionFundsRow/FactionFunds");
            _warheads = Text(t, stats + "WarheadsRow/Warheads");

            string bottom = "LowRow/BottomPanel/Center/Darkener/";
            _weaponImageArea = t.Find(bottom + "WeaponImage")?.gameObject;
            _weaponImage = _weaponImageArea != null ? _weaponImageArea.GetComponent<Image>() : null;
            _weaponInfoArea = t.Find(bottom + "WeaponInfo")?.gameObject;
            _seeker = Text(t, bottom + "WeaponInfo/weaponRange/seeker_value");
            _range = Text(t, bottom + "WeaponInfo/weaponRange/range_value");
            _ap = Text(t, bottom + "WeaponInfo/weaponWarhead/ap_value");
            _he = Text(t, bottom + "WeaponInfo/weaponWarhead/he_value");
            _rcs = Text(t, bottom + "WeaponInfo/weaponCost/rcs_value");
            _cost = Text(t, bottom + "WeaponInfo/weaponCost/cost_value");
            _description = Text(t, bottom + "Description");
            SetButton(t, "LowRow/LeftPanel/ReturnButton", Back);
            BuildSellButton(t.Find("LowRow/LeftPanel/ReturnButton"));

            string info = "LowRow/RightPanel/InfoPanel/Container/";
            _priceLabel = SetText(t, info + "LoadoutValue", "Price :\n\n");
            _priceValue = Text(t, info + "LoadoutValue/LoadoutValue");
            _unaffordable = t.Find(info + "LoadoutValue/LoadoutUnaffordable")?.gameObject;
            _typeLabel = SetText(t, info + "LoadoutWeight", "Type :\n\n");
            _typeValue = Text(t, info + "LoadoutWeight/LoadoutWeight");
            _remainingLabel = SetText(t, info + "TotalWeight", "Remaining :\n\n");
            _remainingValue = Text(t, info + "TotalWeight/GrossWeight");
            Transform overWeight = t.Find(info + "TotalWeight/OverWeight");
            if (overWeight != null) overWeight.gameObject.SetActive(false);
            _infoLabel1 = SetText(t, info + "Info/TWRLabel", "Range :\n\n");
            _infoValue1 = Text(t, info + "Info/TWRLabel/TWR");
            _infoLabel2 = SetText(t, info + "Info/RCSLabel", "Cooldown :\n\n");
            _infoValue2 = Text(t, info + "Info/RCSLabel/RCS");
            _deploy = SetButton(t, "LowRow/RightPanel/InfoPanel/FlyButton", Deploy);
            BuildStats(t);
            _deployText = _deploy != null ? _deploy.GetComponentInChildren<TMP_Text>(true) : null;

            _confirm = t.Find("BuyConfirmation")?.gameObject;
            _confirmTitle = Text(t, "BuyConfirmation/BuyText");
            _confirmValues = Text(t, "BuyConfirmation/BuyText (1)");
            SetButton(t, "BuyConfirmation/OKButton", ConfirmOk);
            SetButton(t, "BuyConfirmation/CancelButton", HideConfirm);

            _light = t.Find("SelectionLight")?.GetComponent<Light>();

            _hover = t.Find("SelectionHoverText")?.GetComponent<HoverText>();
            foreach (ShowHoverText show in t.GetComponentsInChildren<ShowHoverText>(true))
            {
                if (_hover != null) show.SetHover(_hover);
                else Object.DestroyImmediate(show);
            }

            if (_playerName == null || _rank == null || _funds == null || _depotName == null || _vehicleName == null
                || _factionLabel == null || _factionScore == null || _factionFunds == null || _warheads == null
                || _weaponImageArea == null || _weaponImage == null || _weaponInfoArea == null || _seeker == null || _range == null
                || _ap == null || _he == null || _rcs == null || _cost == null || _description == null
                || _priceValue == null || _typeValue == null || _remainingValue == null || _infoValue1 == null || _infoValue2 == null
                || _deploy == null || _deployText == null || _confirm == null || _confirmTitle == null || _confirmValues == null
                || _conventionalStart == null || _tacticalStart == null || _strategicStart == null || _strategicEnd == null)
            {
                return false;
            }
            _description.richText = true;

            return BuildTabs(t, top) && BuildGrid(t, top, buttonPrefab);
        }

        private static bool BuildTabs(Transform t, string top)
        {
            Transform row = t.Find(top + "InventoryMenu/ActionsButtonsRow");
            Transform template = row != null ? row.Find("BUYButton") : null;
            if (template == null) return false;
            _tabsRow = row.gameObject;
            _tabsTemplate = template;
            for (int i = 0; i < row.childCount; i++) row.GetChild(i).gameObject.SetActive(false);
            Transform expand = t.Find(top + "InventoryMenu/ExpandButton");
            if (expand != null) expand.gameObject.SetActive(false);

            PopulateTabs(template, row);
            return true;
        }

        private static void PopulateTabs(Transform template, Transform row)
        {
            var types = new SortedSet<int>();
            var names = new Dictionary<int, string>();
            foreach (UnitDefinition definition in Catalog())
            {
                int typeIndex = UnitTypeIndex(definition);
                if (typeIndex < 0) continue;
                types.Add(typeIndex);
                if (!names.ContainsKey(typeIndex)) names[typeIndex] = UnitTypeName(definition).ToUpperInvariant();
            }

            _tabs.Clear();
            AddTab(template, row, "ALL", -1);
            foreach (int type in types) AddTab(template, row, names[type], type);
        }

        private static void AddTab(Transform template, Transform row, string text, int type)
        {
            GameObject go = Object.Instantiate(template.gameObject, row, false);
            go.SetActive(true);
            go.name = "Tab_" + text;
            TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = text;
                label.enableAutoSizing = true;
                label.fontSizeMin = 10f;
                label.fontSizeMax = TabFontSize;
                var labelRect = label.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.sizeDelta = new Vector2(-4f, 0f);
            }
            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => SelectTab(type));
            go.GetComponent<ShowHoverText>()?.SetText(text);
            _tabs.Add((button, type));
            PaintTab(button, type == _tab);
        }

        private static void PaintTab(Button button, bool selected)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = selected ? new Color32(0x40, 0x80, 0x40, 0xFF) : new Color32(0x65, 0x69, 0x6E, 0xCC);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
        }

        private static bool BuildGrid(Transform t, string top, GameObject buttonPrefab)
        {
            Transform grid = t.Find(top + "InventoryMenu/AircraftButtons");
            if (grid == null) return false;
            grid.gameObject.SetActive(true);

            _grid = (RectTransform)grid;
            _grid.pivot = new Vector2(_grid.pivot.x, 1f);
            WrapGridInScroll(t, grid);
            _layoutChain.Clear();
            for (Transform part = grid; part != null && part != t; part = part.parent)
            {
                if (part is RectTransform rect) _layoutChain.Add(rect);
            }

            PopulateGrid(buttonPrefab, grid);
            _builtNaval = _naval;
            return _entries.Count > 0;
        }

        private static void PopulateGrid(GameObject buttonPrefab, Transform grid)
        {
            _entries.Clear();
            var definitions = Catalog();
            foreach (UnitDefinition definition in definitions) VehicleThumbnails.Get(definition);
            definitions.Sort((a, b) => UnitPrice(a).CompareTo(UnitPrice(b)));
            foreach (UnitDefinition definition in definitions)
            {
                try
                {
                    Entry entry = CreateButton(buttonPrefab, grid, definition);
                    if (entry != null) _entries.Add(entry);
                }
                catch (System.Exception e)
                {
                    ModLog.Warning("Skipped unit card " + (definition != null ? definition.unitName : "?") + ": " + e.Message);
                }
            }
        }

        private static void RebuildModeCatalog()
        {
            foreach ((Button button, int _) in _tabs)
            {
                if (button != null) Object.Destroy(button.gameObject);
            }
            _tabs.Clear();
            foreach (Entry entry in _entries)
            {
                if (entry.Root != null) Object.Destroy(entry.Root);
            }
            _entries.Clear();
            _tab = -1;
            _selected = null;
            _buySelected = null;

            if (_tabsTemplate != null && _tabsRow != null) PopulateTabs(_tabsTemplate, _tabsRow.transform);
            if (_buttonPrefab != null && _grid != null) PopulateGrid(_buttonPrefab, _grid);
            _builtNaval = _naval;
        }

        private static void WrapGridInScroll(Transform root, Transform grid)
        {
            GridLayoutGroup layout = grid.GetComponent<GridLayoutGroup>();
            if (layout != null)
            {
                layout.cellSize = CardSize;
                layout.spacing = new Vector2(CardSpacing, CardSpacing);
                layout.childAlignment = TextAnchor.UpperCenter;
            }
            ContentSizeFitter fitter = grid.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            Transform parent = grid.parent;
            int index = grid.GetSiblingIndex();
            var viewportGo = new GameObject("GridViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(LayoutElement));
            var viewport = (RectTransform)viewportGo.transform;
            viewport.SetParent(parent, false);
            viewport.SetSiblingIndex(index);
            viewport.anchorMin = new Vector2(0f, 1f);
            viewport.anchorMax = new Vector2(1f, 1f);
            viewport.pivot = new Vector2(0.5f, 1f);
            viewport.sizeDelta = new Vector2(0f, CardSize.y);
            viewportGo.GetComponent<Image>().color = Color.clear;
            _gridViewport = viewport;
            _gridViewportLayout = viewportGo.GetComponent<LayoutElement>();

            grid.SetParent(viewport, false);
            _grid.anchorMin = new Vector2(0f, 1f);
            _grid.anchorMax = new Vector2(1f, 1f);
            _grid.pivot = new Vector2(0.5f, 1f);
            _grid.anchoredPosition = Vector2.zero;
            _grid.sizeDelta = new Vector2(-ScrollbarWidth, 0f);

            var scroll = viewportGo.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = _grid;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = CardSize.y * 0.5f;

            Transform source = root.Find("LowRow/LeftPanel/LiverySelector/LiveryDropdown/Template/Scrollbar");
            if (source != null)
            {
                GameObject barGo = Object.Instantiate(source.gameObject, viewport, false);
                barGo.SetActive(true);
                var bar = (RectTransform)barGo.transform;
                bar.anchorMin = new Vector2(1f, 0f);
                bar.anchorMax = new Vector2(1f, 1f);
                bar.pivot = new Vector2(1f, 0.5f);
                bar.offsetMin = new Vector2(-ScrollbarWidth, 0f);
                bar.offsetMax = Vector2.zero;
                scroll.verticalScrollbar = barGo.GetComponent<Scrollbar>();
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
        }

        private static Entry CreateButton(GameObject prefab, Transform parent, UnitDefinition definition)
        {
            GameObject go = Object.Instantiate(prefab, parent, false);
            Object.DestroyImmediate(go.GetComponent<AircraftSelectionButton>());
            go.name = "VehicleButton_" + definition.unitName;

            var entry = new Entry
            {
                Definition = definition,
                Price = UnitPrice(definition),
                Root = go,
                Icon = go.transform.Find("Icon")?.GetComponent<Image>(),
                Border = go.transform.Find("Square")?.GetComponent<Image>(),
                Background = go.GetComponent<Image>(),
                Label = go.transform.Find("Label")?.GetComponent<Text>(),
                PriceText = go.transform.Find("NumberOwned")?.GetComponent<Text>(),
                Hover = go.GetComponent<ShowHoverText>(),
            };
            if (entry.Icon == null) return null;
            LayoutCard(go, entry, definition);
            if (entry.Hover != null)
            {
                if (_hover != null)
                {
                    entry.Hover.SetHover(_hover);
                    entry.Hover.SetText(definition.unitName + "\n" + UnitConverter.ValueReading(entry.Price));
                }
                else Object.DestroyImmediate(entry.Hover);
            }

            Button button = go.GetComponent<Button>();
            if (button != null)
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => Select(entry));
                button.interactable = true;
                Behaviour animator = go.GetComponent("Animator") as Behaviour;
                if (animator != null) animator.enabled = false;
                if (entry.Background != null) entry.Background.material = null;
                button.transition = Selectable.Transition.ColorTint;
                ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                colors.colorMultiplier = 1f;
                button.colors = colors;
            }
            return entry;
        }

        private static void LayoutCard(GameObject go, Entry entry, UnitDefinition definition)
        {
            if (entry.Border != null) Stretch(entry.Border.rectTransform, Vector2.zero, Vector2.zero);

            entry.Icon.sprite = definition.mapIcon != null ? definition.mapIcon : definition.friendlyIcon;
            entry.Icon.rectTransform.anchoredPosition = new Vector2(0f, 8f);

            var thumbGo = new GameObject("Thumbnail", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var thumbRect = (RectTransform)thumbGo.transform;
            thumbRect.SetParent(go.transform, false);
            thumbRect.SetSiblingIndex(entry.Icon.transform.GetSiblingIndex());
            Stretch(thumbRect, new Vector2(3f, 18f), new Vector2(-3f, -3f));
            entry.Thumbnail = thumbGo.GetComponent<RawImage>();
            entry.Thumbnail.raycastTarget = false;
            entry.Thumbnail.enabled = false;

            if (entry.Label != null)
            {
                RectTransform label = entry.Label.rectTransform;
                label.anchorMin = new Vector2(0f, 0f);
                label.anchorMax = new Vector2(1f, 0f);
                label.pivot = new Vector2(0.5f, 0f);
                label.anchoredPosition = new Vector2(0f, 1f);
                label.sizeDelta = new Vector2(-6f, 17f);
                entry.Label.text = definition.unitName;
                entry.Label.alignment = TextAnchor.MiddleCenter;
                entry.Label.resizeTextForBestFit = true;
                entry.Label.resizeTextMinSize = 8;
                entry.Label.resizeTextMaxSize = 13;
                entry.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
                entry.Label.verticalOverflow = VerticalWrapMode.Truncate;
                AddShadow(entry.Label);
            }
            if (entry.PriceText != null)
            {
                RectTransform price = entry.PriceText.rectTransform;
                price.anchorMin = price.anchorMax = new Vector2(0f, 1f);
                price.pivot = new Vector2(0f, 1f);
                price.anchoredPosition = new Vector2(5f, -3f);
                price.sizeDelta = new Vector2(CardSize.x - 10f, 14f);
                entry.PriceText.text = UnitConverter.ValueReading(entry.Price);
                entry.PriceText.alignment = TextAnchor.UpperLeft;
                entry.PriceText.fontSize = 12;
                entry.PriceText.resizeTextForBestFit = false;
                entry.PriceText.enabled = true;
                entry.PriceText.gameObject.SetActive(true);
                AddShadow(entry.PriceText);
            }
            Transform supply = go.transform.Find("NumberSupply");
            if (supply != null) supply.gameObject.SetActive(false);
        }

        private static void AddShadow(Graphic text)
        {
            if (text.GetComponent<Shadow>() != null) return;
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static List<UnitDefinition> Catalog()
        {
            var list = new List<UnitDefinition>();
            if (_naval)
            {
                List<ShipDefinition> ships = ShipShop.Catalog;
                for (int i = 0; ships != null && i < ships.Count; i++)
                {
                    if (ShipShop.TryGet(i, out ShipDefinition ship) && !VehicleAccess.IsBlacklisted(ship)) list.Add(ship);
                }
                return list;
            }
            List<VehicleDefinition> catalog = VehicleShop.Catalog;
            for (int i = 0; catalog != null && i < catalog.Count; i++)
            {
                if (VehicleShop.TryGet(i, out VehicleDefinition definition) && !VehicleAccess.IsBlacklisted(definition)) list.Add(definition);
            }
            return list;
        }

        private static float UnitPrice(UnitDefinition definition)
        {
            if (definition is ShipDefinition ship) return ShipShop.Price(ship);
            if (definition is VehicleDefinition vehicle) return VehicleShop.Price(vehicle);
            return 0f;
        }

        private static int UnitTypeIndex(UnitDefinition definition)
        {
            if (definition is ShipDefinition ship) return (int)ship.shipType;
            if (definition is VehicleDefinition vehicle) return (int)vehicle.vehicleType;
            return -1;
        }

        private static string UnitTypeName(UnitDefinition definition)
        {
            if (definition is ShipDefinition ship) return ship.shipType.ToString().Replace('_', ' ');
            if (definition is VehicleDefinition vehicle) return TypeName(vehicle.vehicleType);
            return "";
        }

        private static string TypeName(VehicleType type)
        {
            List<Encyclopedia.UnitType> types = Encyclopedia.i != null ? Encyclopedia.i.vehicleTypes : null;
            int index = (int)type;
            if (types != null && types.Count == System.Enum.GetValues(typeof(VehicleType)).Length && types[index] != null
                && !string.IsNullOrEmpty(types[index].typeName))
            {
                return types[index].typeName;
            }
            switch (type)
            {
                case VehicleType.LCV: return "Light Vehicle";
                case VehicleType.ART: return "Artillery";
                case VehicleType.IR_SAM: return "IR SAM";
                case VehicleType.R_SAM: return "Radar SAM";
                case VehicleType.RDR: return "Radar";
                case VehicleType.TRUCK: return "Truck";
                default: return type.ToString();
            }
        }

        private static string DepotName(PurchasePoint point)
        {
            return point != null ? point.Name.ToUpperInvariant() : "";
        }

        private static TMP_Text Text(Transform root, string path)
        {
            Transform t = root.Find(path);
            return t != null ? t.GetComponent<TMP_Text>() : null;
        }

        private static TMP_Text SetText(Transform root, string path, string text)
        {
            TMP_Text label = Text(root, path);
            if (label != null) label.text = text;
            return label;
        }

        private static Button SetButton(Transform root, string path, UnityAction onClick)
        {
            Transform t = root.Find(path);
            Button button = t != null ? t.GetComponent<Button>() : null;
            if (button == null) return null;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
            button.interactable = true;
            return button;
        }
    }
}
