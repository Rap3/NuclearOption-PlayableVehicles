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
        private TextMeshProUGUI _speed, _motion, _course;
        private TextMeshProUGUI _knots;
        private Image _throttleFill;
        private TextMeshProUGUI _throttleValue;
        private Image _rudderFill;
        private TextMeshProUGUI _rudderValue;
        private int _lastPercent = int.MinValue;
        private int _lastRudder = int.MinValue;
        private int _lastSpeed = -1, _lastKnots = -1, _lastCourse = int.MinValue;
        private bool _astern;
        private bool _lastAutoStop;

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

            _motion = Text("Label", "SOG", 14f, -11f, 112f, 14f, 11f, TextAlignmentOptions.MidlineLeft);
            _course = Text("Course", "", 128f, -11f, 136f, 14f, 11f, TextAlignmentOptions.MidlineRight);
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
            _rudderFill.rectTransform.anchorMin = _rudderFill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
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

        public static int RudderPercent(float steering)
            => Mathf.RoundToInt(-Mathf.Clamp(steering, -1f, 1f) * 100f);

        public static int Heading(float target) => Mathf.RoundToInt(Mathf.Repeat(target, 360f)) % 360;

        public override void Refresh(HudContext context)
        {
            Ship ship = context.Ship;
            bool show = ship != null;
            if (_area.gameObject.activeSelf != show) _area.gameObject.SetActive(show);
            if (!show) return;

            Place(context);

            ShipHelm helm = ShipSession.Helm;
            Vector3 velocity = ship.rb != null ? ship.rb.linearVelocity : Vector3.zero;
            float speed = ship.rb != null ? ShipThrottle.GroundSpeed(velocity) : ship.speed;
            float along = ShipThrottle.AlongHull(velocity, ship.transform.forward);
            bool astern = along < (_astern ? -0.15f : -0.35f);
            if (astern != _astern)
            {
                _astern = astern;
                _motion.text = astern ? "SOG  ASTERN" : "SOG";
                _motion.color = astern ? HudStyle.Warning : HudStyle.Normal;
            }
            ShipCourse course = ShipSession.Course;
            int mode = course.Manual ? -2 : course.Holding ? Heading(course.Target) : -1;
            if (_lastCourse != mode)
            {
                _lastCourse = mode;
                _course.text = mode == -2 ? "MANUAL" : mode == -1 ? "STANDBY" : "HOLD " + mode.ToString("D3") + "°";
            }
            float throttle = helm.Throttle;
            float steering = helm.Rudder;

            int tenths = Mathf.RoundToInt(speed * 10f);
            int knots = Mathf.RoundToInt(speed * 19.438f);
            if (tenths != _lastSpeed)
            {
                _lastSpeed = tenths;
                _speed.text = (tenths / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " <size=55%>m/s</size>";
            }
            if (knots != _lastKnots)
            {
                _lastKnots = knots;
                _knots.text = (knots / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " kn";
            }

            float throttleWidth = BarWidth * Mathf.Clamp01(Mathf.Abs(throttle));
            _throttleFill.rectTransform.sizeDelta = new Vector2(throttleWidth, 7f);
            _throttleFill.color = throttle >= 0f ? HudStyle.Normal : HudStyle.Warning;
            bool autoStop = helm.AutoStop;
            int percent = Mathf.RoundToInt(throttle * 100f);
            if (autoStop != _lastAutoStop || (!autoStop && percent != _lastPercent))
            {
                _lastAutoStop = autoStop;
                _lastPercent = percent;
                _throttleValue.text = autoStop ? "AUTO" : percent.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
            }
            _throttleValue.color = autoStop ? HudStyle.Warning : HudStyle.Normal;

            int rudder = RudderPercent(steering);
            if (_lastRudder != rudder)
            {
                _lastRudder = rudder;
                RectTransform fill = _rudderFill.rectTransform;
                fill.pivot = new Vector2(rudder < 0 ? 1f : 0f, 0.5f);
                fill.anchoredPosition = Vector2.zero;
                fill.sizeDelta = new Vector2(BarWidth * Mathf.Abs(rudder) / 200f, 7f);
                string side = rudder < 0 ? "P " : rudder > 0 ? "S " : "";
                _rudderValue.text = side + Mathf.Abs(rudder) + "%";
            }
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
