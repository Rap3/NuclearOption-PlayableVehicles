using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class ShipStatusWidget : HudWidget
    {
        internal const float Height = 172f;
        private const float GapAboveMap = 8f;
        private const float Width = 280f;
        private static readonly Vector2 FallbackPosition = new Vector2(40f, 330f);

        private RectTransform _area;
        private Image _backing;
        private RawImage _silhouette;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _mode;
        private TextMeshProUGUI _hull;
        private TextMeshProUGUI _flood;
        private TextMeshProUGUI _dc;
        private readonly ShipSilhouette _shape = new ShipSilhouette();

        private const float PlaceInterval = 0.25f;
        private float _nextPlace;
        private int _placedWidth;
        private int _placedHeight;
        private float _placedScale;

        private const float DamageInterval = 0.35f;
        private float _nextDamage;
        private int _hullShown = -1;
        private int _floodShown = -1;

        public override void Build(RectTransform root, HudContext context)
        {
            _area = HudStyle.CreateRect("ShipStatus", root, Vector2.zero, FallbackPosition, new Vector2(Width, Height));
            _area.pivot = Vector2.zero;
            _area.anchoredPosition = FallbackPosition;

            _backing = HudStyle.CreateImage("Backing", _area, Vector2.zero, Vector2.zero, new Vector2(Width, Height), HudStyle.Panel);
            Stretch(_backing.rectTransform);

            _title = HudStyle.CreateText("Title", _area, new Vector2(0f, 1f), new Vector2(12f, -12f),
                new Vector2(140f, 16f), 11f, TextAlignmentOptions.MidlineLeft);
            _title.text = "SHIP STATUS";
            _title.rectTransform.pivot = new Vector2(0f, 1f);
            _mode = HudStyle.CreateText("Mode", _area, new Vector2(1f, 1f), new Vector2(-12f, -12f),
                new Vector2(160f, 16f), 10f, TextAlignmentOptions.MidlineRight);
            _mode.rectTransform.pivot = new Vector2(1f, 1f);

            var silhouetteRect = HudStyle.CreateRect("Silhouette", _area, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 16f), new Vector2(Width - 24f, 76f));
            _silhouette = silhouetteRect.gameObject.AddComponent<RawImage>();
            _silhouette.raycastTarget = false;
            _silhouette.texture = _shape.Texture;

            Legend("Ok", 12f, "OK", HudStyle.Normal);
            Legend("Dmg", 84f, "DMG", HudStyle.Warning);
            Legend("Lost", 164f, "LOST", HudStyle.Alert);

            _hull = HudStyle.CreateText("Hull", _area, new Vector2(0f, 0f), new Vector2(12f, 34f),
                new Vector2(140f, 18f), 14f, TextAlignmentOptions.MidlineLeft);
            _hull.rectTransform.pivot = new Vector2(0f, 0f);
            _flood = HudStyle.CreateText("Flood", _area, new Vector2(1f, 0f), new Vector2(-12f, 34f),
                new Vector2(140f, 18f), 13f, TextAlignmentOptions.MidlineRight);
            _flood.rectTransform.pivot = new Vector2(1f, 0f);
            _dc = HudStyle.CreateText("DamageControl", _area, new Vector2(0f, 0f), new Vector2(12f, 10f),
                new Vector2(Width - 24f, 18f), 11f, TextAlignmentOptions.MidlineLeft);
            _dc.rectTransform.pivot = new Vector2(0f, 0f);
        }

        private TextMeshProUGUI Label(string name, string text, float size, Vector2 position, Vector2 rect,
            TextAlignmentOptions alignment, out Image unused)
        {
            unused = null;
            TextMeshProUGUI label = HudStyle.CreateText(name, _area, new Vector2(0f, 1f), position, rect, size, alignment);
            label.text = text;
            return label;
        }

        private void Legend(string name, float x, string text, Color color)
        {
            HudStyle.CreateImage("Chip" + name, _area, new Vector2(0f, 0f), new Vector2(x, 66f),
                new Vector2(8f, 8f), color);
            TextMeshProUGUI label = HudStyle.CreateText("Legend" + name, _area, new Vector2(0f, 0f),
                new Vector2(x + 8f, 66f), new Vector2(60f, 14f), 9f, TextAlignmentOptions.MidlineLeft);
            label.text = text;
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public override void Dispose() => _shape.Dispose();

        public override void Refresh(HudContext context)
        {
            Ship ship = context.Ship;
            bool show = ship != null;
            if (_area.gameObject.activeSelf != show) _area.gameObject.SetActive(show);
            if (!show) return;

            Place(context);
            if (Time.unscaledTime < _nextDamage) return;
            _nextDamage = Time.unscaledTime + DamageInterval;

            _silhouette.texture = _shape.Update(ship);

            ShipDamageControl.View dc = ShipDamageControl.GetView(ship);
            float hull = 100f;
            float flood = 0f;
            if (!NetBridge.IsServer && ShipSession.IsClientDriver && dc.HasServerStats)
            {
                hull = dc.HullPercent;
                flood = dc.FloodPercent * 0.01f;
            }
            else
            {
                int count = 0;
                float sum = 0f;
                if (ship.parts != null)
                {
                    for (int i = 0; i < ship.parts.Count; i++)
                    {
                        ShipPart part = ship.parts[i];
                        if (part == null) continue;
                        sum += part.hitPoints;
                        count++;
                        float max = part.GetLeakMax();
                        if (max > 0.01f) flood = Mathf.Max(flood, Mathf.Clamp01(part.GetLeak() / max));
                    }
                }
                if (count > 0) hull = Mathf.Clamp(sum / count, 0f, 100f);
            }

            Color hullColor = hull > 60f ? HudStyle.Normal : hull > 30f ? HudStyle.Warning : HudStyle.Alert;
            int hullPercent = Mathf.RoundToInt(hull);
            if (hullPercent != _hullShown)
            {
                _hullShown = hullPercent;
                _hull.text = "HULL " + hullPercent + "%";
            }
            _hull.color = hullColor;
            int floodPercent = Mathf.RoundToInt(flood * 100f);
            if (floodPercent != _floodShown)
            {
                _floodShown = floodPercent;
                _flood.text = "FLOOD " + floodPercent + "%";
            }
            _flood.color = flood > 0.5f ? HudStyle.Alert : flood > 0.2f ? HudStyle.Warning : HudStyle.Dim;

            bool autoStop = ShipSession.Throttle != null && ShipSession.Throttle.AutoStop;
            ShipWeapons weapons = ShipSession.Weapons;
            ShipWeapons.Mode turretMode = weapons != null ? weapons.TurretMode : ShipWeapons.Mode.Engage;
            string mode = autoStop
                ? "AUTOSTOP"
                : turretMode == ShipWeapons.Mode.Hold ? "TURRETS HOLD"
                : turretMode == ShipWeapons.Mode.Defense ? "TURRETS DEFENSE" : "TURRETS ENGAGE";
            if (_mode.text != mode) _mode.text = mode;
            _mode.color = autoStop ? HudStyle.Warning
                : turretMode == ShipWeapons.Mode.Hold ? HudStyle.Dim
                : turretMode == ShipWeapons.Mode.Defense ? HudStyle.Warning
                : HudStyle.Normal;

            if (_dc != null)
            {
                string keyName = ModConfig.ShipDamageControlKey != null ? ModConfig.ShipDamageControlKey.Value.ToString().ToUpperInvariant() : "H";
                string dcText;
                Color dcColor;
                if (dc.PoolPercent == 0)
                {
                    dcText = "DC 0%  DEPLETED";
                    dcColor = HudStyle.Alert;
                }
                else if (dc.ActiveMode == ShipDamageControl.Mode.Pump)
                {
                    dcText = "DC " + dc.PoolPercent + "%  PUMP " + dc.PumpSeconds + "s";
                    dcColor = dc.PoolPercent < 30 ? HudStyle.Warning : HudStyle.Normal;
                }
                else if (dc.ActiveMode == ShipDamageControl.Mode.Repair)
                {
                    dcText = "DC " + dc.PoolPercent + "%  REP " + dc.RepairSeconds + "s";
                    dcColor = dc.PoolPercent < 30 ? HudStyle.Warning : HudStyle.Normal;
                }
                else if (dc.ActiveMode == ShipDamageControl.Mode.Both)
                {
                    dcText = "DC " + dc.PoolPercent + "%  PUMP " + dc.PumpSeconds + "s / REP " + dc.RepairSeconds + "s (60%)";
                    dcColor = HudStyle.Warning;
                }
                else
                {
                    dcText = "DC " + dc.PoolPercent + "%  OFF [" + keyName + "]";
                    dcColor = (dc.HasFlood || dc.HasDamage) ? HudStyle.Warning : HudStyle.Dim;
                }
                if (_dc.text != dcText) _dc.text = dcText;
                _dc.color = dcColor;
            }
        }

        private void Place(HudContext context)
        {
            float now = Time.unscaledTime;
            if (now < _nextPlace && Screen.width == _placedWidth && Screen.height == _placedHeight && context.ScaleFactor == _placedScale) return;
            _nextPlace = now + PlaceInterval;
            _placedWidth = Screen.width;
            _placedHeight = Screen.height;
            _placedScale = context.ScaleFactor;

            if (GameUiLinks.TryGetScreenRect(GameUiLinks.MinimapFrame(), out Rect map))
            {
                float scale = context.ScaleFactor;
                _area.position = new Vector3(map.xMin, map.yMax + GapAboveMap * scale, 0f);
                _area.sizeDelta = new Vector2(map.width / scale, Height);
                _silhouette.rectTransform.sizeDelta = new Vector2(_area.sizeDelta.x - 24f, 76f);
            }
            else
            {
                _area.anchoredPosition = FallbackPosition;
                _area.sizeDelta = new Vector2(Width, Height);
            }
        }
    }
}
