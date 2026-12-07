using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace Nytherion.Core.Data
{
    // Copies save DTOs without a JSON round trip. Worker saves never read the live manager/map lists.
    public static class SaveSnapshotCopy
    {
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> fields = new ConcurrentDictionary<Type, FieldInfo[]>();

        public static SaveData Copy(SaveData source)
        {
            return source == null ? new SaveData() : (SaveData)CopyValue(source, new Dictionary<object, object>());
        }

        private static object CopyValue(object source, Dictionary<object, object> copied)
        {
            if (source == null) return null;
            if (source is Vector2IntSaveData tile)
            {
                if (copied.TryGetValue(source, out object previousTile)) return previousTile;
                var tileCopy = new Vector2IntSaveData { x = tile.x, y = tile.y };
                copied.Add(source, tileCopy);
                return tileCopy;
            }
            Type type = source.GetType();
            if (type.IsValueType || source is string) return source;
            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                throw new InvalidOperationException("Save snapshots must not contain live Unity objects.");
            if (copied.TryGetValue(source, out object existing)) return existing;

            if (source is IList list)
            {
                if (type.IsArray)
                {
                    Array array = Array.CreateInstance(type.GetElementType(), list.Count);
                    copied.Add(source, array);
                    for (int i = 0; i < list.Count; i++) array.SetValue(CopyValue(list[i], copied), i);
                    return array;
                }
                IList target = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                    ? (IList)Activator.CreateInstance(type, list.Count)
                    : (IList)Activator.CreateInstance(type);
                copied.Add(source, target);
                foreach (object value in list) target.Add(CopyValue(value, copied));
                return target;
            }

            object result = Activator.CreateInstance(type);
            copied.Add(source, result);
            foreach (FieldInfo field in fields.GetOrAdd(type, key => key.GetFields(BindingFlags.Public | BindingFlags.Instance)))
                field.SetValue(result, CopyValue(field.GetValue(source), copied));
            return result;
        }
    }
}
