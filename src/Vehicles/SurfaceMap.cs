using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlayableVehicles
{
    internal enum Surface : byte
    {
        Paved,
        Sand,
        Fields,
        Grass,
        Lush,
        Rock,
        Snow,
    }

    internal static class SurfaceMap
    {
        private const int MaskSize = 2048;
        internal const byte Covered = 128;

        private static readonly (Surface surface, string[] keys)[] Layers =
        {
            (Surface.Fields, new[] { "fields" }),
            (Surface.Grass, new[] { "grassy", "grass" }),
            (Surface.Lush, new[] { "lush" }),
            (Surface.Rock, new[] { "rocky", "rock" }),
        };

        private static MapSettings _map;
        private static bool _tried;
        private static bool _usesTiles;
        private static Vector2 _mapSize;
        private static byte[][] _masks;
        private static TiledSurfaceMap _tiled;

        public static bool Available => _masks != null || _tiled != null;

        internal static bool AllowsDust(Surface surface) => surface != Surface.Snow && surface != Surface.Paved;

        internal static bool AllowsTerrainDust(Vector3 point)
            => !EnsureLoaded(tilesOnly: true) || _tiled == null || AllowsDust(Sample(point.ToGlobalPosition()));

        public static Surface At(Vector3 point, Collider collider)
            => AtContact(point, collider, out _);

        internal static Surface AtContact(Vector3 point, Collider collider, out float snow)
        {
            snow = 0f;
            if (collider != null && GameAssets.i != null && collider.sharedMaterial != GameAssets.i.terrainMaterial) return Surface.Paved;
            return EnsureLoaded() ? SampleContact(point.ToGlobalPosition(), out snow) : Surface.Grass;
        }

        public static Surface Terrain(GlobalPosition position)
        {
            return EnsureLoaded() ? Sample(position) : Surface.Grass;
        }

        private static Surface Sample(GlobalPosition position)
            => SampleContact(position, out _);

        private static Surface SampleContact(GlobalPosition position, out float snow)
        {
            snow = 0f;
            if (!Available) return Surface.Grass;
            float u = (position.x + _mapSize.x * 0.5f) / _mapSize.x;
            float v = (position.z + _mapSize.y * 0.5f) / _mapSize.y;
            if (!float.IsFinite(u) || !float.IsFinite(v)) return Surface.Grass;
            if (_tiled != null) return _tiled.Sample(u, v, out snow);
            if (u < 0f || u >= 1f || v < 0f || v >= 1f) return Surface.Sand;
            int index = (int)(v * MaskSize) * MaskSize + (int)(u * MaskSize);
            Surface result = Surface.Sand;
            for (int i = 0; i < Layers.Length; i++)
            {
                byte[] mask = _masks[i];
                if (mask != null && mask[index] >= Covered) result = Layers[i].surface;
            }
            return result;
        }

        public static void Reset()
        {
            _map = null;
            _mapSize = default;
            _masks = null;
            _tiled = null;
            _tried = false;
            _usesTiles = false;
        }

        private static bool EnsureLoaded(bool tilesOnly = false)
        {
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
            MapSettings map = level != null ? level.LoadedMapSettings : null;
            if (map == null) return false;
            if (map != _map)
            {
                Reset();
                _map = map;
                string name = map.name;
                _usesTiles = name == "Terrain_inland1" || name == "Terrain1";
            }
            if (tilesOnly && !_usesTiles) return false;
            if (Available) return true;
            if (_tried) return false;
            _tried = true;
            try
            {
                Load(map);
            }
            catch (Exception e)
            {
                _masks = null;
                _tiled = null;
                ModLog.Error("Surface map: failed to read terrain layers: " + e.Message);
            }
            return Available;
        }

        private static void Load(MapSettings map)
        {
            Vector2 size = map.MapSize;
            if (!(size.x > 0 && size.y > 0) || float.IsInfinity(size.x) || float.IsInfinity(size.y))
            {
                ModLog.Warning("Surface map: invalid MapSize for " + map.name + " - using grass");
                return;
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                ModLog.Warning("Surface map: no graphics device for " + map.name + " - using grass");
                return;
            }
            if (_usesTiles)
            {
                _mapSize = size;
                _tiled = TiledSurfaceMap.Find(map);
                if (_tiled != null || map.name == "Terrain_inland1") return;
            }
            Material terrain = FindTerrainMaterial();
            if (terrain == null)
            {
                ModLog.Warning("Surface map: no supported terrain masks for " + map.name + " - using grass");
                return;
            }
            var masks = new byte[Layers.Length][];
            var found = new List<string>();
            foreach (string property in terrain.GetTexturePropertyNames())
            {
                Texture texture = terrain.GetTexture(property);
                if (texture == null) continue;
                int i = LayerIndex(texture.name);
                if (i < 0 || masks[i] != null) continue;
                masks[i] = ReadMask(texture);
                int covered = 0;
                foreach (byte value in masks[i])
                {
                    if (value >= Covered) covered++;
                }
                found.Add(Layers[i].surface + "=" + texture.name + " " + (100f * covered / masks[i].Length).ToString("0") + "%");
            }
            if (!SetMasks(size, masks))
            {
                ModLog.Warning("Surface map: no layers read for " + map.name + " - using grass");
                return;
            }
            ModLog.Info("Surface map: " + map.name + " " + _mapSize.x.ToString("0") + "x" + _mapSize.y.ToString("0") + " m, layers "
                + string.Join(", ", found));
        }

        private static bool SetMasks(Vector2 size, byte[][] masks)
        {
            _masks = null;
            foreach (byte[] mask in masks)
            {
                if (mask == null) continue;
                _mapSize = size;
                _masks = masks;
                return true;
            }
            return false;
        }

        private static int LayerIndex(string name)
        {
            if (string.IsNullOrEmpty(name) || name.IndexOf("splat", StringComparison.OrdinalIgnoreCase) < 0) return -1;
            for (int i = 0; i < Layers.Length; i++)
            {
                foreach (string key in Layers[i].keys)
                {
                    int at = name.LastIndexOf(key, StringComparison.OrdinalIgnoreCase);
                    if (at >= 0 && (at == 0 || !char.IsLetter(name[at - 1]))
                        && (at + key.Length == name.Length || !char.IsLetter(name[at + key.Length]))) return i;
                }
            }
            return -1;
        }

        private static Material FindTerrainMaterial()
        {
            var visited = new HashSet<Material>();
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
            {
                Material material = renderer.sharedMaterial;
                if (material == null || !visited.Add(material) || !material.name.StartsWith("Terrain", StringComparison.Ordinal)) continue;
                foreach (string property in material.GetTexturePropertyNames())
                {
                    Texture texture = material.GetTexture(property);
                    if (texture != null && LayerIndex(texture.name) >= 0) return material;
                }
            }
            return null;
        }

        internal static byte[] ReadMask(Texture texture, int size = MaskSize)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D copy = null;
            try
            {
                copy = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                var pixels = copy.GetPixelData<Color32>(0);
                var mask = new byte[pixels.Length];
                for (int i = 0; i < pixels.Length; i++) mask[i] = pixels[i].r;
                return mask;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null) Object.Destroy(copy);
            }
        }
    }
}
