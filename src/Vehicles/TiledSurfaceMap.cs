using System;
using UnityEngine;

namespace PlayableVehicles
{
    internal sealed class TiledSurfaceMap
    {
        private const int Resolution = 2048;
        private readonly int _grid;
        private readonly int _size;
        private readonly bool _hasGrassMask;
        private readonly Material[] _pending;
        private readonly byte[][] _tiles;

        internal TiledSurfaceMap(bool heartland)
        {
            _grid = heartland ? 2 : 4;
            _hasGrassMask = heartland;
            _size = Resolution / _grid;
            _pending = new Material[_grid * _grid];
            _tiles = new byte[_pending.Length][];
        }

        internal static TiledSurfaceMap Find(MapSettings map)
        {
            var result = new TiledSurfaceMap(map.name == "Terrain1");
            string prefix = map.name + "_";
            int count = 0;
            foreach (MeshRenderer renderer in map.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material == null) continue;
                string name = material.name;
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                int index = result.TileIndex(name.Substring(prefix.Length));
                if (index < 0 || result._pending[index] != null) continue;
                if (!material.HasTexture("_snowmask")
                    || !material.HasTexture("_rocky_splat") || !material.HasTexture("_layer1_splat")) continue;
                result._pending[index] = material;
                count++;
            }
            string summary = "Surface map: " + map.name + " " + count + "/" + result._tiles.Length + " tiles";
            if (count != result._tiles.Length) ModLog.Warning(summary + " - using grass on missing tiles");
            else ModLog.Info(summary);
            return count == 0 ? null : result;
        }

        private int TileIndex(string name)
        {
            const string suffix = " (Instance)";
            if (name == null) return -1;
            if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name.Substring(0, name.Length - suffix.Length);
            if (name.Length != 4 || name[0] != 'x' || name[2] != 'y') return -1;
            int x = name[1] - '0';
            int y = name[3] - '0';
            if (x < 0 || x >= _grid || y < 0 || y >= _grid) return -1;
            return (_grid - 1 - y) * _grid + x;
        }

        internal Surface Sample(float u, float v, out float snow)
        {
            snow = 0f;
            if (!(u >= 0f && u < 1f && v >= 0f && v < 1f)) return Surface.Grass;
            int x = (int)(u * Resolution);
            int z = (int)(v * Resolution);
            int index = (z / _size) * _grid + x / _size;
            byte[] tile = _tiles[index];
            if (tile == null && !ReferenceEquals(_pending[index], null)) tile = Load(index);
            if (tile == null) return Surface.Grass;
            byte code = tile[(z % _size) * _size + x % _size];
            if (code < SurfaceMap.Covered) return (Surface)code;
            snow = Mathf.InverseLerp(153f, 204f, code);
            return Surface.Snow;
        }

        private byte[] Load(int index)
        {
            Material material = _pending[index];
            _pending[index] = null;
            string name = "x" + (index % _grid) + "y" + (_grid - 1 - index / _grid);
            try
            {
                Texture snow = material.GetTexture("_snowmask");
                Texture rock = material.GetTexture("_rocky_splat");
                Texture veg = material.GetTexture("_layer1_splat");
                Texture grass = _hasGrassMask && material.HasTexture("_grass_splat") ? material.GetTexture("_grass_splat") : null;
                if (snow == null || rock == null || veg == null || (_hasGrassMask && grass == null))
                {
                    ModLog.Warning("Surface map: incomplete masks on " + name + " - using grass");
                    return null;
                }
                byte[] tile = Combine(SurfaceMap.ReadMask(snow, _size), SurfaceMap.ReadMask(rock, _size),
                    SurfaceMap.ReadMask(veg, _size), grass == null ? null : SurfaceMap.ReadMask(grass, _size));
                _tiles[index] = tile;
                return tile;
            }
            catch (Exception e)
            {
                ModLog.Error("Surface map: " + name + " - using grass: " + e.Message);
                return null;
            }
        }

        private static byte[] Combine(byte[] snow, byte[] rock, byte[] veg, byte[] grass)
        {
            var result = new byte[snow.Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = snow[i] >= SurfaceMap.Covered ? snow[i]
                    : (byte)(rock[i] >= SurfaceMap.Covered ? Surface.Rock
                    : veg[i] >= SurfaceMap.Covered ? Surface.Lush
                    : grass == null || grass[i] >= SurfaceMap.Covered ? Surface.Grass : Surface.Sand);
            }
            return result;
        }
    }
}
