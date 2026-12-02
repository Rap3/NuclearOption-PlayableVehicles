using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class ShipSilhouette
    {
        public const int Width = 256;
        public const int Height = 96;
        public const int ZoneCount = 4;
        public const int ZoneStern = 0;
        public const int ZoneMid = 1;
        public const int ZoneBow = 2;
        public const int ZoneSuperstructure = 3;

        private const float MaxPartScale = 1.5f;
        private static readonly Vector3 CapturePoint = new Vector3(0f, 9000f, 0f);
        private static readonly string[] ShaderNames =
        {
            "Unlit/Color", "Unlit/Texture", "Sprites/Default", "UI/Default", "Legacy Shaders/Diffuse"
        };

        private static readonly Color[] BaseColors =
        {
            new Color(0.34f, 0.40f, 0.44f, 1f),
            new Color(0.52f, 0.58f, 0.62f, 1f),
            new Color(0.68f, 0.74f, 0.78f, 1f),
            new Color(0.84f, 0.87f, 0.90f, 1f),
        };

        private static readonly Color32 BoundaryColor = new Color32(20, 26, 32, 255);

        private readonly byte[] _zoneOf = new byte[Width * Height];
        private readonly float[] _danger = new float[ZoneCount];
        private Texture2D _texture;
        private string _builtFor;
        private float _minZ, _maxZ, _minY, _maxY, _deck;

        private static Camera _camera;
        private static RenderTexture _target;
        private static Shader _shader;
        private static bool _loggedMissingShader;

        public Texture2D Texture
        {
            get
            {
                if (_texture == null)
                {
                    _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                    {
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear,
                    };
                }
                return _texture;
            }
        }

        public bool NeedsRebuild(Ship ship)
        {
            return ship != null && Key(ship) != _builtFor;
        }

        private static string Key(Ship ship)
        {
            return ship.definition != null ? ship.definition.jsonKey : "";
        }

        public void Build(Ship ship)
        {
            for (int i = 0; i < _zoneOf.Length; i++) _zoneOf[i] = 255;
            _builtFor = ship != null ? Key(ship) : "";
            if (ship == null || ship.definition == null || ship.definition.unitPrefab == null)
            {
                ModLog.Info("Ship silhouette: no definition/prefab for " + (ship != null ? ship.unitName : "null"));
                return;
            }
            if (!EnsureRig()) return;

            GameObject model = VehiclePreview.Create(ship.definition, CapturePoint, Quaternion.identity);
            if (model == null)
            {
                ModLog.Info("Ship silhouette: preview failed for " + ship.unitName);
                return;
            }
            try
            {
                int layer = PhysicsLayers.PreviewRender;
                foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;

                var renderers = new List<Renderer>();
                Bounds total = default;
                bool totalAny = false;
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    renderers.Add(renderer);
                    if (totalAny) total.Encapsulate(renderer.bounds);
                    else total = renderer.bounds;
                    totalAny = true;
                }
                if (!totalAny || renderers.Count == 0)
                {
                    ModLog.Info("Ship silhouette: no visible meshes on " + ship.unitName);
                    return;
                }
                float size = Mathf.Clamp(total.extents.magnitude, 1f, 100000f);

                bool any = false;
                Bounds bounds = default;
                foreach (Renderer renderer in renderers)
                {
                    Bounds part = renderer.bounds;
                    if (part.extents.magnitude > size * MaxPartScale) continue;
                    if (any) bounds.Encapsulate(part);
                    else bounds = part;
                    any = true;
                }
                if (!any) bounds = total;

                _minZ = bounds.min.z;
                _maxZ = bounds.max.z;
                _minY = bounds.min.y - CapturePoint.y;
                _maxY = bounds.max.y - CapturePoint.y;
                _deck = _minY + (_maxY - _minY) * 0.55f;

                float aspect = (float)Width / Height;
                float ortho = Mathf.Max(bounds.extents.y, bounds.extents.z / aspect) * 1.06f;
                Transform cam = _camera.transform;
                cam.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
                cam.position = bounds.center + Vector3.right * (bounds.extents.x + 3f);
                _camera.orthographicSize = ortho;
                _camera.nearClipPlane = 0.1f;
                _camera.farClipPlane = bounds.extents.x * 2f + 40f;

                _camera.gameObject.SetActive(true);
                RenderTexture previous = RenderTexture.active;
                int mapped = 0;
                try
                {
                    _camera.RenderWithShader(_shader, string.Empty);
                    RenderTexture.active = _target;
                    var tmp = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    tmp.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                    tmp.Apply(false, false);
                    try
                    {
                        mapped = MapPixels(tmp.GetPixels32(), bounds);
                    }
                    finally
                    {
                        Object.DestroyImmediate(tmp);
                    }
                }
                finally
                {
                    RenderTexture.active = previous;
                    _camera.gameObject.SetActive(false);
                }
                ModLog.Info("Ship silhouette: " + ship.unitName + " shader=" + (_shader != null ? _shader.name : "null")
                    + " renderers=" + renderers.Count + " mapped=" + mapped + "px");
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        private int MapPixels(Color32[] pixels, Bounds bounds)
        {
            float worldW = _camera.orthographicSize * 2f * ((float)Width / Height);
            float worldH = _camera.orthographicSize * 2f;
            float centerZ = bounds.center.z - CapturePoint.z;
            float centerY = bounds.center.y - CapturePoint.y;
            float spanZ = Mathf.Max(1f, _maxZ - _minZ);
            int mapped = 0;

            for (int y = 0; y < Height; y++)
            {
                float ny = (y + 0.5f) / Height;
                float localY = centerY + (ny - 0.5f) * worldH;
                for (int x = 0; x < Width; x++)
                {
                    int idx = y * Width + x;
                    if (pixels[idx].a < 120) continue;
                    float nx = (x + 0.5f) / Width;
                    float localZ = centerZ + (nx - 0.5f) * worldW;
                    int zone = localY > _deck ? ZoneSuperstructure
                        : localZ < _minZ + spanZ * 0.34f ? ZoneStern
                        : localZ > _minZ + spanZ * 0.66f ? ZoneBow
                        : ZoneMid;
                    _zoneOf[idx] = (byte)zone;
                    mapped++;
                }
            }
            return mapped;
        }

        private static bool EnsureRig()
        {
            if (_shader == null)
            {
                for (int i = 0; i < ShaderNames.Length && _shader == null; i++)
                {
                    _shader = Shader.Find(ShaderNames[i]);
                }
                if (_shader == null)
                {
                    if (!_loggedMissingShader)
                    {
                        _loggedMissingShader = true;
                        ModLog.Warning("Ship silhouette: no unlit shader found");
                    }
                    return false;
                }
            }
            if (_camera != null && _target != null && _target.IsCreated()) return true;
            if (_target == null || !_target.IsCreated())
            {
                if (_target != null) _target.Release();
                _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "PlayableVehicles_ShipSilhouetteTarget" };
                _target.Create();
            }
            if (_camera == null)
            {
                var go = new GameObject("PlayableVehicles_ShipSilhouetteCamera");
                Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                _camera = go.AddComponent<Camera>();
                _camera.orthographic = true;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _camera.cullingMask = 1 << PhysicsLayers.PreviewRender;
                _camera.targetTexture = _target;
                _camera.allowHDR = false;
                _camera.allowMSAA = true;
            }
            return true;
        }

        public Texture2D Update(Ship ship)
        {
            if (ship == null) return Texture;
            if (NeedsRebuild(ship)) Build(ship);
            ComputeDanger(ship);

            var pixels = new Color32[Width * Height];
            for (int i = 0; i < pixels.Length; i++)
            {
                int zone = _zoneOf[i];
                pixels[i] = zone >= ZoneCount ? new Color32(0, 0, 0, 0) : ZoneColor(zone);
            }
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    int zone = _zoneOf[i];
                    if (zone >= ZoneCount) continue;
                    if ((x + 1 < Width && IsOtherZone(_zoneOf[i + 1], zone))
                        || (y + 1 < Height && IsOtherZone(_zoneOf[i + Width], zone)))
                    {
                        pixels[i] = BoundaryColor;
                    }
                }
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false, false);
            return Texture;
        }

        private void ComputeDanger(Ship ship)
        {
            for (int i = 0; i < _danger.Length; i++) _danger[i] = 0f;
            if (ship.parts == null) return;
            float spanZ = Mathf.Max(1f, _maxZ - _minZ);
            for (int i = 0; i < ship.parts.Count; i++)
            {
                ShipPart part = ship.parts[i];
                if (part == null) continue;
                Vector3 local = ship.transform.InverseTransformPoint(part.transform.position);
                int zone = local.y > _deck ? ZoneSuperstructure
                    : local.z < _minZ + spanZ * 0.34f ? ZoneStern
                    : local.z > _minZ + spanZ * 0.66f ? ZoneBow
                    : ZoneMid;
                float severity = Severity(part);
                if (severity > _danger[zone]) _danger[zone] = severity;
            }
        }

        private static float Severity(ShipPart part)
        {
            if (part.IsDetached()) return 1f;
            if (part.IsCriticallyDamaged()) return 0.85f;
            float max = part.GetLeakMax();
            if (max > 0.01f) return Mathf.Clamp01(part.GetLeak() / max) * 0.6f;
            return 0f;
        }

        private static bool IsOtherZone(byte other, int zone)
        {
            return other < ZoneCount && other != zone;
        }

        private Color32 ZoneColor(int zone)
        {
            Color baseColor = BaseColors[zone];
            float danger = _danger[zone];
            if (danger <= 0.01f) return baseColor;
            Color tint = danger < 0.55f
                ? Color.Lerp(baseColor, HudStyle.Warning, danger / 0.55f)
                : Color.Lerp(HudStyle.Warning, HudStyle.Alert, (danger - 0.55f) / 0.45f);
            tint.a = 1f;
            return tint;
        }
    }
}
