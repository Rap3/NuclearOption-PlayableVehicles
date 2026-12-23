using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class VehiclePreview
    {
        public static GameObject Create(UnitDefinition definition, Vector3 groundPoint, Quaternion rotation)
        {
            GameObject prefab = definition != null ? definition.unitPrefab : null;
            if (prefab == null) return null;

            bool wasActive = prefab.activeSelf;
            GameObject clone;
            prefab.SetActive(false);
            try
            {
                clone = Object.Instantiate(prefab, groundPoint + Vector3.up * definition.spawnOffset.y, rotation);
            }
            finally
            {
                prefab.SetActive(wasActive);
            }

            try
            {
                clone.name = "PlayableVehicles_Preview_" + definition.unitName;
                if (HltTbmPose.Matches(prefab.name)) HltTbmPose.StowCopy(clone);
                Strip(clone);
                clone.SetActive(true);
                return clone;
            }
            catch (System.Exception e)
            {
                if (clone != null) Object.DestroyImmediate(clone);
                ModLog.Warning("Vehicle preview for " + definition.unitName + " failed: " + e.Message);
                return null;
            }
        }

        private static void Strip(GameObject root)
        {
            var components = new List<Component>();
            var types = new List<System.Type>();
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == null) continue;
                node.GetComponents(components);
                types.Clear();
                foreach (Component component in components)
                    types.Add(component == null || Keep(component) ? null : component.GetType());

                int remaining;
                do
                {
                    remaining = 0;
                    bool progress = false;
                    for (int i = types.Count - 1; i >= 0; i--)
                    {
                        if (types[i] == null) continue;
                        if (components[i] != null && !PreviewDependencies.Blocked(types, i))
                            Object.DestroyImmediate(components[i]);
                        if (components[i] != null)
                        {
                            remaining++;
                            continue;
                        }
                        types[i] = null;
                        progress = true;
                    }
                    if (remaining > 0 && !progress)
                        throw new System.InvalidOperationException("Cannot strip " + node.name + ": " + types.Find(t => t != null));
                } while (remaining > 0);
            }
        }

        private static bool Keep(Component component)
        {
            return component is Transform || component is MeshFilter || component is MeshRenderer
                || component is SkinnedMeshRenderer || component is LODGroup;
        }

        public static float ViewDistance(UnitDefinition definition)
        {
            float length = Mathf.Max(definition.length, 1f);
            float width = Mathf.Max(definition.width, 1f);
            float distance = (Mathf.Max(length, width * 0.7f) + Mathf.Max(width, length * 0.7f)) * 0.5f;
            float scale = Mathf.Clamp(Mathf.Pow(distance * 0.1f, 0.2f), 0.6f, 1.5f);
            return distance / scale;
        }
    }
}
