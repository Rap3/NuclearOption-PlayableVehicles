using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayableVehicles
{
    internal static class PreviewDependencies
    {
        private static readonly Dictionary<Type, Type[]> Requirements = new Dictionary<Type, Type[]>();

        private static Type[] GetRequirements(Type type)
        {
            if (Requirements.TryGetValue(type, out Type[] known)) return known;
            var required = new List<Type>();
            foreach (RequireComponent attribute in type.GetCustomAttributes(typeof(RequireComponent), true))
            {
                if (attribute.m_Type0 != null) required.Add(attribute.m_Type0);
                if (attribute.m_Type1 != null) required.Add(attribute.m_Type1);
                if (attribute.m_Type2 != null) required.Add(attribute.m_Type2);
            }
            return Requirements[type] = required.ToArray();
        }

        public static bool Blocked(List<Type> types, int index)
        {
            for (int i = 0; i < types.Count; i++)
            {
                if (i == index || types[i] == null) continue;
                foreach (Type required in GetRequirements(types[i]))
                    if (required.IsAssignableFrom(types[index])) return true;
            }
            return false;
        }
    }
}
