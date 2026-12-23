using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class ShipHintWidget : HudWidget
    {
        private const float Width = 280f;
        private const float Height = 84f;
        private const float Gap = 8f;
        private const float StatusHeight = ShipStatusWidget.Height;
        private const float SpeedHeight = 96f;
        private const float HintDuration = 15f;
        private static readonly Vector2 FallbackPosition = new Vector2(40f, 330f + StatusHeight + Gap + SpeedHeight + Gap);

        private RectTransform _area;
        private float _born;

        private const float PlaceInterval = 0.25f;
        private float _nextPlace;
        private int _placedWidth;
        private int _placedHeight;
        private float _placedScale;

        public override void Build(RectTransform root, HudContext context)
        {
            _born = Time.unscaledTime;
            _area = HudStyle.CreateRect("ShipHint", root, Vector2.zero, FallbackPosition, new Vector2(Width, Height));
            _area.pivot = Vector2.zero;
            _area.anchoredPosition = FallbackPosition;

            Image backing = HudStyle.CreateImage("Backing", _area, Vector2.zero, Vector2.zero,
                new Vector2(Width, Height), HudStyle.Panel);
            Stretch(backing.rectTransform);

            string throttle = KeyName(ModConfig.ForwardKey.Value) + "/" + KeyName(ModConfig.ReverseKey.Value);
            string rudder = KeyName(ModConfig.LeftKey.Value) + "/" + KeyName(ModConfig.RightKey.Value);

            Hint(14f, -8f, throttle, "Throttle");
            Hint(148f, -8f, rudder, "Rudder");
            Hint(14f, -26f, "1-9 / 0", "Weapon");
            Hint(148f, -26f, Short(InputGate.KeyLabel(GameActions.NextWeapon)), "Next weapon");
            Hint(14f, -44f, Short(InputGate.KeyLabel(GameActions.TargetSelect)), "Target");
            Hint(148f, -44f, Short(InputGate.KeyLabel(GameActions.TargetCancel)), "Untarget");
            Hint(14f, -62f, Short(InputGate.KeyLabel(GameActions.Fire)), "Fire");
            Hint(148f, -62f, Short(InputGate.KeyLabel(GameActions.TurretControl)), "Turrets");
        }

        public override void Refresh(HudContext context)
        {
            Ship ship = context.Ship;
            bool show = ship != null && Time.unscaledTime - _born < HintDuration;
            if (_area.gameObject.activeSelf != show) _area.gameObject.SetActive(show);
            if (!show) return;

            Place(context);
        }

        private void Hint(float x, float y, string key, string label)
        {
            Text("Key", key, x, y, 48f, 14f, 12f, TextAlignmentOptions.MidlineLeft).color = HudStyle.Normal;
            Text("Label", label, x + 50f, y, 66f, 14f, 11f, TextAlignmentOptions.MidlineLeft).color = HudStyle.Dim;
        }

        private TextMeshProUGUI Text(string name, string text, float x, float y, float width, float height,
            float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = HudStyle.CreateText(name, _area, new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(width, height), size, alignment);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = text;
            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static string KeyName(KeyCode key)
        {
            string s = key.ToString();
            if (s.StartsWith("Alpha")) return s.Substring(5);
            switch (s)
            {
                case "LeftShift": return "LShift";
                case "RightShift": return "RShift";
                case "LeftControl": return "LCtrl";
                case "RightControl": return "RCtrl";
                case "LeftAlt": return "LAlt";
                case "RightAlt": return "RAlt";
                default: return s;
            }
        }

        private static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            switch (name)
            {
                case "Left Control": return "LCtrl";
                case "Right Control": return "RCtrl";
                case "Left Shift": return "LShift";
                case "Right Shift": return "RShift";
                case "Left Alt": return "LAlt";
                case "Right Alt": return "RAlt";
            }
            string n = name.Trim().ToLowerInvariant();
            if (n.Length == 0) return name;
            if (n.Contains("wheel")) return "Wheel";
            bool mouse = n.Contains("mouse") || (n.Contains("button") && !n.Contains("joy"));
            if (mouse)
            {
                if (n.Contains("left") || n.EndsWith("0") || n.EndsWith("button 0")) return "LMB";
                if (n.Contains("right") || n.EndsWith("1") || n.EndsWith("button 1")) return "RMB";
                if (n.Contains("middle") || n.EndsWith("2") || n.EndsWith("button 2")) return "MMB";
            }
            if (n.Contains("ctrl") || n.Contains("control")) return n.Contains("right") ? "RCtrl" : "LCtrl";
            if (n.Contains("shift")) return n.Contains("right") ? "RShift" : "LShift";
            if (n.Contains("alt")) return n.Contains("right") ? "RAlt" : "LAlt";
            return name;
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
                _area.position = new Vector3(map.xMin, map.yMax + (Gap + StatusHeight + Gap + SpeedHeight + Gap) * scale, 0f);
                _area.sizeDelta = new Vector2(map.width / scale, Height);
            }
            else
            {
                _area.anchoredPosition = FallbackPosition;
                _area.sizeDelta = new Vector2(Width, Height);
            }
        }
    }
}
