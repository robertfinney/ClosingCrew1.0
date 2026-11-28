#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ClosingCrew
{
    /// <summary>
    /// Editor only (LEV-46, N4): makes an existing hierarchy (a loaded prefab) match a freshly generated one without
    /// recreating it, so every object keeps its fileID and a rebuild with no changes saves the same file. Children are
    /// matched by name and, among siblings of the same name, by order; components by type and order. Missing objects
    /// and components are added, stale ones removed, and every serialized value is copied across with references into
    /// the generated hierarchy pointed at their counterparts. Objects flagged DontSave (voxel chunks) are ignored.
    /// </summary>
    public static class HierarchySync
    {
        /// <summary>Properties that tie an object to its own file or GameObject and must not be copied.</summary>
        static readonly HashSet<string> Skip = new HashSet<string>
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
            "m_Script", "m_EditorHideFlags", "m_EditorClassIdentifier",
        };

        /// <summary>Array element types with no object references inside (not walked when remapping references).</summary>
        static readonly HashSet<string> Plain = new HashSet<string>
        {
            "UInt8", "SInt8", "char", "bool", "short", "SInt16", "UInt16", "int", "SInt32", "UInt32", "unsigned int",
            "SInt64", "UInt64", "long", "float", "double", "Vector2", "Vector3", "Vector4", "Vector2f", "Vector3f",
            "Vector4f", "Quaternionf", "ColorRGBA", "Color", "Vector2Int", "Vector3Int", "string",
        };

        /// <summary>Makes target match source (same names, components and values). Returns source -> target objects.</summary>
        public static Dictionary<Object, Object> Sync(GameObject source, GameObject target)
        {
            Dictionary<Object, Object> map = new Dictionary<Object, Object>();
            List<KeyValuePair<Component, Component>> components = new List<KeyValuePair<Component, Component>>();
            List<KeyValuePair<GameObject, GameObject>> objects = new List<KeyValuePair<GameObject, GameObject>>();
            Match(source, target, map, objects, components);
            foreach (KeyValuePair<Component, Component> kv in components) CopyValues(kv.Key, kv.Value, map);
            foreach (KeyValuePair<GameObject, GameObject> kv in objects)
            {
                GameObject s = kv.Key, t = kv.Value;
                if (t.name != s.name) t.name = s.name;
                if (t.layer != s.layer) t.layer = s.layer;
                if (!t.CompareTag(s.tag)) t.tag = s.tag;
                if (GameObjectUtility.GetStaticEditorFlags(t) != GameObjectUtility.GetStaticEditorFlags(s))
                    GameObjectUtility.SetStaticEditorFlags(t, GameObjectUtility.GetStaticEditorFlags(s));
                Transform st = s.transform, tt = t.transform;
                tt.localPosition = st.localPosition;
                tt.localRotation = st.localRotation;
                tt.localScale = st.localScale;
                if (t.activeSelf != s.activeSelf) t.SetActive(s.activeSelf);
            }
            return map;
        }

        static bool Saved(Transform t) { return (t.hideFlags & HideFlags.DontSaveInEditor) == 0; }

        static void Match(GameObject s, GameObject t, Dictionary<Object, Object> map,
            List<KeyValuePair<GameObject, GameObject>> objects, List<KeyValuePair<Component, Component>> components)
        {
            map[s] = t;
            map[s.transform] = t.transform;
            objects.Add(new KeyValuePair<GameObject, GameObject>(s, t));

            // Components: the n-th of a type matches the n-th of that type; extras on the target are removed (last
            // first, so a component another one requires goes after it).
            HashSet<Component> used = new HashSet<Component>();
            foreach (Component sc in s.GetComponents<Component>())
            {
                if (sc == null || sc is Transform) continue;
                Type type = sc.GetType();
                Component tc = null;
                foreach (Component c in t.GetComponents(type))
                    if (c != null && c.GetType() == type && !used.Contains(c)) { tc = c; break; }
                if (tc == null) tc = t.AddComponent(type);
                if (tc == null) throw new InvalidOperationException("Could not add " + type.Name + " to " + t.name);
                used.Add(tc);
                map[sc] = tc;
                components.Add(new KeyValuePair<Component, Component>(sc, tc));
            }
            Component[] all = t.GetComponents<Component>();
            for (int i = all.Length - 1; i >= 0; i--)
                if (all[i] != null && !(all[i] is Transform) && !used.Contains(all[i])) Object.DestroyImmediate(all[i]);

            // Children: matched by name, then by order among siblings of that name; put in the source's order.
            Dictionary<string, Queue<Transform>> byName = new Dictionary<string, Queue<Transform>>();
            foreach (Transform c in t.transform)
            {
                if (!Saved(c)) continue;
                Queue<Transform> q;
                if (!byName.TryGetValue(c.name, out q)) byName[c.name] = q = new Queue<Transform>();
                q.Enqueue(c);
            }
            List<KeyValuePair<Transform, Transform>> children = new List<KeyValuePair<Transform, Transform>>();
            foreach (Transform sc in s.transform)
            {
                if (!Saved(sc)) continue;
                Queue<Transform> q;
                Transform tc = byName.TryGetValue(sc.name, out q) && q.Count > 0 ? q.Dequeue() : null;
                if (tc == null)
                {
                    tc = new GameObject(sc.name).transform;
                    tc.SetParent(t.transform, false);
                }
                children.Add(new KeyValuePair<Transform, Transform>(sc, tc));
            }
            foreach (Queue<Transform> q in byName.Values)
                foreach (Transform stale in q) Object.DestroyImmediate(stale.gameObject);
            for (int i = 0; i < children.Count; i++)
            {
                if (children[i].Value.GetSiblingIndex() != i) children[i].Value.SetSiblingIndex(i);
                Match(children[i].Key.gameObject, children[i].Value.gameObject, map, objects, components);
            }
        }

        /// <summary>Copies every serialized value of s onto t; references to generated objects are swapped for the
        /// matching target objects before anything is applied.</summary>
        static void CopyValues(Component s, Component t, Dictionary<Object, Object> map)
        {
            SerializedObject src = new SerializedObject(s), dst = new SerializedObject(t);
            SerializedProperty p = src.GetIterator();
            if (p.Next(true))
            {
                do
                {
                    if (!Skip.Contains(p.name)) dst.CopyFromSerializedProperty(p);
                } while (p.Next(false));
            }
            SerializedProperty q = dst.GetIterator();
            bool enter = true;
            while (q.Next(enter))
            {
                enter = q.propertyType == SerializedPropertyType.Generic && !(q.isArray && Plain.Contains(q.arrayElementType));
                if (q.propertyType != SerializedPropertyType.ObjectReference || Skip.Contains(q.name)) continue;
                Object o = q.objectReferenceValue, mapped;
                if (o != null && map.TryGetValue(o, out mapped)) q.objectReferenceValue = mapped;
            }
            dst.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
