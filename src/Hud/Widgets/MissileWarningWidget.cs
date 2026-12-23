using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal sealed class MissileWarningWidget : HudWidget
    {
        private const float CheckInterval = 0.2f;
        private const float DetectionRange = 5000f;
        private const float ListRight = -24f;
        private const float ListTop = -24f;
        private const float RowHeight = 24f;
        private const int MaxVisibleRows = 5;
        private const float AlertOneShotCooldown = 1.5f;
        private const float MarkerSize = 36f;
        private const float EdgeFraction = 0.85f;

        public override bool VisibleInProjectileCam => true;

        private sealed class Threat
        {
            public Missile Missile;
            public GameObject Row;
            public Text Text;
            public Image Marker;
            public string Line;
            public string LineType;
            public long LineKey;
        }

        private sealed class Alarm
        {
            public AudioClip[] Clips;
            public AudioClip Alert;
        }

        private readonly List<Threat> _threats = new List<Threat>();
        private readonly List<Missile> _unknown = new List<Missile>();
        private readonly Dictionary<string, Alarm> _alarms = new Dictionary<string, Alarm>();
        private RectTransform _list;
        private RectTransform _markers;
        private GameObject _rowPrefab;
        private Material _markerMaterial;
        private GameObject _audio;
        private AudioSource _alarmSource;
        private bool _alarmPaused;
        private TMPro.TextMeshProUGUI _overflowText;
        private float _nextCheck;
        private float _nextOneShotAt;

        public override void Build(RectTransform root, HudContext context)
        {
            _list = HudStyle.CreateRect("MissileThreats", root, new Vector2(1f, 1f), new Vector2(ListRight, ListTop), new Vector2(360f, 10f));
            _list.pivot = new Vector2(1f, 1f);
            _markers = HudStyle.CreateFill("MissileMarkers", root);

            CombatHUD combatHud = SceneSingleton<CombatHUD>.i;
            ThreatList threatList = combatHud != null && GameAccess.CombatHudThreatList != null ? GameAccess.CombatHudThreatList(combatHud) : null;
            _rowPrefab = threatList != null && GameAccess.ThreatListItemPrefab != null ? GameAccess.ThreatListItemPrefab(threatList) : null;
            GameObject markerPrefab = combatHud != null && GameAccess.CombatHudUnitMarkerPrefab != null ? GameAccess.CombatHudUnitMarkerPrefab(combatHud) : null;
            Image markerImage = markerPrefab != null ? markerPrefab.GetComponent<Image>() : null;
            _markerMaterial = markerImage != null ? markerImage.material : null;

            _overflowText = HudStyle.CreateText("MissileOverflow", _list, new Vector2(1f, 1f), Vector2.zero,
                new Vector2(360f, RowHeight), 18f, TMPro.TextAlignmentOptions.Right);
            _overflowText.color = HudStyle.Alert;
            _overflowText.gameObject.SetActive(false);

            _audio = new GameObject("PlayableVehiclesMissileAlarm");
            _alarmSource = _audio.AddComponent<AudioSource>();
            _alarmSource.playOnAwake = false;
            _alarmSource.loop = true;
            _alarmSource.volume = 0.8f;
            _alarmSource.spatialBlend = 0f;
            _alarmSource.dopplerLevel = 0f;
            if (SoundManager.i != null) _alarmSource.outputAudioMixerGroup = SoundManager.i.MissileAlertMixer;

            foreach (GameAccess.ThreatAlarm type in GameAccess.ThreatAlarms(threatList))
            {
                if (string.IsNullOrEmpty(type.SeekerType) || type.Clips == null || type.Clips.Length == 0 || _alarms.ContainsKey(type.SeekerType)) continue;
                _alarms[type.SeekerType] = new Alarm { Clips = type.Clips, Alert = type.Alert };
            }
        }

        public override void Tick(HudContext context)
        {
            bool paused = GameplayUI.GameIsPaused;
            if (_alarmSource != null && _alarmSource.isActiveAndEnabled)
            {
                if (paused && !_alarmPaused && _alarmSource.isPlaying)
                {
                    _alarmSource.Pause();
                    _alarmPaused = true;
                }
                else if (!paused && _alarmPaused)
                {
                    _alarmSource.UnPause();
                    _alarmPaused = false;
                }
            }
            if (paused || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;

            Unit unit = context.Unit;
            DropFinished(unit);
            FindNew(unit);
            UpdateAlarms();
        }

        private void DropFinished(Unit unit)
        {
            if (unit == null) return;
            for (int i = _threats.Count - 1; i >= 0; i--)
            {
                Missile missile = _threats[i].Missile;
                if (missile != null && !missile.disabled && missile.targetID == unit.persistentID) continue;
                Remove(_threats[i]);
                _threats.RemoveAt(i);
            }
            _unknown.RemoveAll(m => m == null || m.disabled || m.targetID != unit.persistentID);
        }

        private void FindNew(Unit unit)
        {
            if (unit == null) return;
            List<Unit> units = UnitRegistry.allUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (!(units[i] is Missile missile) || missile.disabled || missile.targetID != unit.persistentID) continue;
                if (IsTracked(missile) || _unknown.Contains(missile)) continue;
                MissileSeeker seeker = GameAccess.MissileSeeker != null ? GameAccess.MissileSeeker(missile) : null;
                if (seeker != null && !seeker.triggerMissileWarning) continue;
                _unknown.Add(missile);
            }

            FactionHQ hq = unit.NetworkHQ;
            for (int i = _unknown.Count - 1; i >= 0; i--)
            {
                Missile missile = _unknown[i];
                bool seen = FastMath.InRange(missile.transform.position, unit.transform.position, DetectionRange)
                    && missile.LineOfSight(unit.transform.position, 1000f);
                bool announced = missile.seekerMode < Missile.SeekerMode.passive
                    && hq != null && (hq.GetTrackingData(missile.persistentID) != null || missile.NetworkHQ == hq);
                if (!seen && !announced) continue;
                _unknown.RemoveAt(i);
                Add(missile);
            }
        }

        private bool IsTracked(Missile missile)
        {
            foreach (Threat threat in _threats)
            {
                if (threat.Missile == missile) return true;
            }
            return false;
        }

        private void Add(Missile missile)
        {
            var threat = new Threat { Missile = missile };
            if (_rowPrefab != null && GameAccess.ThreatItemText != null)
            {
                threat.Row = Object.Instantiate(_rowPrefab, _list, false);
                ThreatItem item = threat.Row.GetComponent<ThreatItem>();
                threat.Text = item != null ? GameAccess.ThreatItemText(item) : threat.Row.GetComponentInChildren<Text>(true);
                if (item != null) Object.Destroy(item);
                if (threat.Text != null) threat.Text.alignment = TextAnchor.MiddleRight;
                threat.Row.SetActive(true);
                foreach (Graphic graphic in threat.Row.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            }
            Sprite sprite = GameAssets.i != null ? GameAssets.i.missileWarningSprite : null;
            if (sprite != null)
            {
                threat.Marker = HudStyle.CreateImage("MissileMarker", _markers, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MarkerSize, MarkerSize), HudStyle.Alert);
                threat.Marker.sprite = sprite;
                threat.Marker.preserveAspect = true;
                if (_markerMaterial != null) threat.Marker.material = _markerMaterial;
            }
            _threats.Add(threat);
            { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.FlagIncomingMissile(missile); }

            if (Time.unscaledTime >= _nextOneShotAt && _alarms.TryGetValue(SeekerType(missile), out Alarm alarm) && alarm.Alert != null)
            {
                _nextOneShotAt = Time.unscaledTime + AlertOneShotCooldown;
                SoundManager.PlayInterfaceOneShot(alarm.Alert);
            }
        }

        private void Remove(Threat threat)
        {
            if (threat.Row != null) Object.Destroy(threat.Row);
            if (threat.Marker != null) Object.Destroy(threat.Marker.gameObject);
            if (threat.Missile != null) { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.ClearIncomingMissile(threat.Missile); }
        }

        private void UpdateAlarms()
        {
            if (_alarmSource == null || !_alarmSource.isActiveAndEnabled) return;
            AudioClip bestClip = null;
            int bestIndex = int.MaxValue;
            foreach (Threat threat in _threats)
            {
                if (threat.Missile == null) continue;
                if (!_alarms.TryGetValue(SeekerType(threat.Missile), out Alarm alarm) || alarm.Clips == null || alarm.Clips.Length == 0) continue;
                int index = Mathf.Clamp((int)(threat.Missile.seekerMode - Missile.SeekerMode.activeLock), 0, alarm.Clips.Length - 1);
                if (index < bestIndex)
                {
                    bestIndex = index;
                    bestClip = alarm.Clips[index];
                }
            }
            if (bestClip == null)
            {
                if (_alarmSource.isPlaying) _alarmSource.Stop();
                return;
            }
            if (_alarmSource.clip != bestClip)
            {
                _alarmSource.Stop();
                _alarmSource.clip = bestClip;
                _alarmSource.Play();
            }
            else if (!_alarmSource.isPlaying)
            {
                _alarmSource.Play();
            }
        }

        private static string SeekerType(Missile missile)
        {
            try
            {
                return missile != null ? missile.GetSeekerType() ?? "" : "";
            }
            catch (System.NullReferenceException)
            {
                return "";
            }
        }

        public override void Refresh(HudContext context)
        {
            Camera camera = context.Camera;
            Unit unit = context.Unit;
            if (camera == null || unit == null) return;
            Vector3 vehiclePosition = unit.transform.position;
            float y = 0f;
            int shown = 0;
            int hidden = 0;
            foreach (Threat threat in _threats)
            {
                Missile missile = threat.Missile;
                if (missile == null) continue;
                bool searching = missile.seekerMode == Missile.SeekerMode.activeSearch;
                Color color = searching ? HudStyle.Warning : HudStyle.Alert + HudStyle.Normal * Mathf.Sin(Time.realtimeSinceStartup * 20f);

                if (threat.Row != null && threat.Text != null)
                {
                    if (shown < MaxVisibleRows)
                    {
                        if (!threat.Row.activeSelf) threat.Row.SetActive(true);
                        float range = Vector3.Distance(vehiclePosition, missile.transform.position);
                        string type = SeekerType(missile);
                        long key = HudReadings.DistanceKey(range);
                        if (threat.Line == null || key != threat.LineKey || type != threat.LineType)
                        {
                            threat.LineKey = key;
                            threat.LineType = type;
                            threat.Line = "Missile [" + type + "] " + UnitConverter.DistanceReading(range);
                            threat.Text.text = threat.Line;
                        }
                        threat.Text.color = color;
                        var row = (RectTransform)threat.Row.transform;
                        row.anchorMin = row.anchorMax = new Vector2(1f, 1f);
                        row.pivot = new Vector2(1f, 1f);
                        row.anchoredPosition = new Vector2(0f, -y);
                        y += Mathf.Max(row.rect.height, RowHeight);
                        shown++;
                    }
                    else
                    {
                        if (threat.Row.activeSelf) threat.Row.SetActive(false);
                        hidden++;
                    }
                }
                if (threat.Marker != null) PlaceMarker(threat.Marker, camera, missile.transform.position, color);
            }
            if (_overflowText != null)
            {
                bool showOverflow = hidden > 0;
                if (_overflowText.gameObject.activeSelf != showOverflow) _overflowText.gameObject.SetActive(showOverflow);
                if (showOverflow)
                {
                    _overflowText.text = "+" + hidden + " more";
                    _overflowText.rectTransform.anchoredPosition = new Vector2(0f, -y);
                }
            }
        }

        private static void PlaceMarker(Image marker, Camera camera, Vector3 position, Color color)
        {
            marker.color = HudStyle.WithAlpha(color, 1f);
            Vector3 screen = camera.WorldToScreenPoint(position);
            bool onScreen = screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
            if (!onScreen)
            {
                Vector3 local = camera.transform.InverseTransformPoint(position);
                var direction = new Vector2(local.x, local.y);
                if (direction.sqrMagnitude < 1e-4f) direction = Vector2.down;
                direction.Normalize();
                screen = new Vector3(Screen.width * 0.5f * (1f + direction.x * EdgeFraction), Screen.height * 0.5f * (1f + direction.y * EdgeFraction), 0f);
            }
            marker.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
        }

        public override void Dispose()
        {
            foreach (Threat threat in _threats) Remove(threat);
            _threats.Clear();
            _unknown.Clear();
            _alarms.Clear();
            _alarmPaused = false;
            if (_audio != null) Object.Destroy(_audio);
        }
    }
}
