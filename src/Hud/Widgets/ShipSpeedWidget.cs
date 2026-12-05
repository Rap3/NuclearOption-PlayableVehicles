using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class ShipSpeedWidget : HudWidget
    {
        private const float Width = 280f;
        private const float Height = 96f;
        private const float Gap = 8f;
        private const float StatusHeight = ShipStatusWidget.Height;
        private const float BarWidth = 160f;
        private static readonly Vector2 FallbackPosition = new Vector2(40f, 330f + StatusHeight + Gap);

        private RectTransform _area;
        private Image _backing;
        private TextMeshProUGUI _speed;
        private TextMeshProUGUI _knots;
        private Image _throttleFill;
        private TextMeshProUGUI _throttleValue;
        private Image _rudderFill;
        private TextMeshProUGUI _rudderValue;

        private const float PlaceInterval = 0.25f;
        private float _nextPlace;
        private int _placedWidth;
        private int _placedHeight;
        private float _placedScale;

        public override void Build(RectTransform root, HudContext context)
        {
            _area = HudStyle.CreateRect("ShipSpeed", root, Vector2.zero, FallbackPosition, new Vector2(Width, Height));
            _area.pivot = Vector2.zero;
            _area.anchoredPosition = FallbackPosition;

            _backing = HudStyle.CreateImage("Backing", _area, Vector2.zero, Vector2.zero, new Vector2(Width, Height), HudStyle.Panel);
            Stretch(_backing.rectTransform);

            Text("Label", "SPEED", 14f, -10f, 80f, 14f, 11f, TextAlignmentOptions.MidlineLeft);
            _speed = Text("Value", "0.0", 14f, -36f, 130f, 34f, 30f, TextAlignmentOptions.MidlineLeft);
            _knots = Text("Knots", "", 150f, -30f, 120f, 16f, 12f, TextAlignmentOptions.MidlineLeft);

            Text("ThrLabel", "THR", 14f, -66f, 34f, 14f, 11f, TextAlignmentOptions.MidlineLeft);
            Image throttleBack = BarBack("ThrBack", -66f);
            _throttleFill = Fill(throttleBack, "ThrFill");
            _throttleValue = Text("ThrValue", "", 218f, -66f, 60f, 16f, 12f, TextAlignmentOptions.MidlineLeft);

            Text("RudLabel", "RUD", 14f, -84f, 34f, 14f, 11f, TextAlignmentOptions.MidlineLeft);
            Image rudderBack = BarBack("RudBack", -84f);
            HudStyle.CreateImage("RudCenter", rudderBack.transform, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(2f, 15f), HudStyle.WithAlpha(HudStyle.Normal, 0.5f));
            _rudderFill = Fill(rudderBack, "RudFill");
            _rudderValue = Text("RudValue", "", 218f, -84f, 60f, 16f, 12f, TextAlignmentOptions.MidlineLeft);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private TextMeshProUGUI Text(string name, string text, float x, float y, float width, float height,
            float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = HudStyle.CreateText(name, _area, new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(width, height), size, alignment);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.text = text;
            return label;
        }

        private Image BarBack(string name, float y)
        {
            var rect = HudStyle.CreateRect(name, _area, new Vector2(0f, 1f), new Vector2(52f, y),
                new Vector2(BarWidth, 7f));
            rect.pivot = new Vector2(0f, 0.5f);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = new Color(0f, 0f, 0f, 0.45f);
            return image;
        }

        private static Image Fill(Image back, string name)
        {
            var rect = HudStyle.CreateRect(name, back.transform, new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(0f, 7f));
            rect.pivot = new Vector2(0f, 0.5f);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = HudStyle.Normal;
            return image;
        }

        public override void Refresh(HudContext context)
        {
            Ship ship = context.Ship;
            bool show = ship != null;
            if (_area.gameObject.activeSelf != show) _area.gameObject.SetActive(show);
            if (!show) return;

            Place(context);

            ShipInputs inputs = ship.GetInputs();
            float speed = ship.rb != null ? ship.rb.velocity.magnitude : ship.speed;
            float throttle = inputs != null ? inputs.throttle : 0f;
            float steering = inputs != null ? inputs.steering : 0f;

            string speedText = speed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + " <size=55%>m/s</size>";
            if (_speed.text != speedText) _speed.text = speedText;
            string knots = (speed * 1.9438f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " kn";
            if (_knots.text != knots) _knots.text = knots;

            float throttleWidth = BarWidth * Mathf.Clamp01(Mathf.Abs(throttle));
            _throttleFill.rectTransform.sizeDelta = new Vector2(throttleWidth, 7f);
            _throttleFill.color = throttle >= 0f ? HudStyle.Normal : HudStyle.Warning;
            bool autoStop = ShipSession.Throttle != null && ShipSession.Throttle.AutoStop;
            _throttleValue.text = autoStop
                ? "AUTO"
                : (throttle * 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%";
            _throttleValue.color = autoStop ? HudStyle.Warning : HudStyle.Normal;

            float half = BarWidth * 0.5f * Mathf.Clamp01(Mathf.Abs(steering));
            RectTransform rudder = _rudderFill.rectTransform;
            rudder.anchorMin = rudder.anchorMax = new Vector2(0.5f, 0.5f);
            rudder.pivot = new Vector2(steering >= 0f ? 0f : 1f, 0.5f);
            rudder.anchoredPosition = Vector2.zero;
            rudder.sizeDelta = new Vector2(half, 7f);
            _rudderValue.text = (steering * 35f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "\u00b0";
            _rudderValue.color = HudStyle.Normal;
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
                _area.position = new Vector3(map.xMin, map.yMax + (Gap + StatusHeight + Gap) * scale, 0f);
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
