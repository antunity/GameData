using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

using static antunity.GameData.GameDataDrawerUtility;

namespace antunity.GameData
{
    /// <summary>
    /// Shows the index of a runtime game data instance by the name of the asset it refers to. An instance of
    /// <c>GameData&lt;TIndex, TValue&gt;</c> only keeps its index; its assets are the <c>GameDataAsset&lt;TIndex, TValue&gt;</c>
    /// subclasses with the same index. The field is a dropdown of those assets that reads and writes the plain index.
    /// </summary>
    internal static class GameDataIndexField
    {
        private readonly struct Entry
        {
            public readonly object Index;
            public readonly string Label;
            public readonly string Path;

            public Entry(object index, string label, string path)
            {
                Index = index;
                Label = label;
                Path = path;
            }
        }

        private static readonly Dictionary<Type, Type> assetTypeCache = new();

        private static readonly Dictionary<Type, List<Entry>> catalogCache = new();

        static GameDataIndexField()
        {
            // Assets may be added, renamed or re-indexed at any time
            EditorApplication.projectChanged += catalogCache.Clear;
        }

        /// <summary>Creates a dropdown for the index field of a game data instance, or returns null if its assets cannot be determined.</summary>
        public static VisualElement TryCreate(Type instanceType, SerializedProperty indexProperty, string label)
        {
            if (indexProperty == null || indexProperty.name != "index" || indexProperty.propertyType == SerializedPropertyType.Enum)
                return null;

            Type assetType = AssetTypeOf(instanceType);
            if (assetType == null)
                return null;

            List<Entry> catalog = Catalog(assetType);
            if (catalog.Count == 0)
                return null;

            var dropdown = new DropdownField(string.IsNullOrEmpty(label) ? null : label) { tooltip = indexProperty.tooltip };
            dropdown.style.flexGrow = 1f;
            dropdown.style.minWidth = 0f;

            void Refresh(SerializedProperty current)
            {
                object value = current.boxedValue;
                var choices = new List<string>(catalog.Count + 1);
                string selected = null;
                string path = null;

                foreach (Entry entry in catalog)
                {
                    choices.Add(entry.Label);
                    if (Equals(entry.Index, value))
                    {
                        selected = entry.Label;
                        path = entry.Path;
                    }
                }

                // An index without an asset is still shown (and kept) as is
                if (selected == null)
                {
                    selected = $"{value}: (no asset)";
                    choices.Insert(0, selected);
                }

                dropdown.choices = choices;
                dropdown.SetValueWithoutNotify(selected);
                dropdown.tooltip = path ?? indexProperty.tooltip;
            }

            Refresh(indexProperty);

            SerializedObject serializedObject = indexProperty.serializedObject;
            string propertyPath = indexProperty.propertyPath;

            dropdown.RegisterValueChangedCallback(evt =>
            {
                if (!IsAlive(serializedObject))
                    return;

                int i = dropdown.choices.IndexOf(evt.newValue);
                int offset = dropdown.choices.Count - catalog.Count;
                if (i < offset)
                    return; // the "(no asset)" placeholder

                SerializedProperty current = serializedObject.FindProperty(propertyPath);
                if (current == null)
                    return;

                current.boxedValue = catalog[i - offset].Index;
                serializedObject.ApplyModifiedProperties();
            });

            // Keep in step with changes made elsewhere (undo, scripts at runtime)
            dropdown.TrackPropertyValue(indexProperty, Refresh);

            return dropdown;
        }

        /// <summary>The <c>GameDataAsset&lt;TIndex, TValue&gt;</c> type matching an instance's <c>GameData&lt;TIndex, TValue&gt;</c> base, if any.</summary>
        private static Type AssetTypeOf(Type instanceType)
        {
            if (instanceType == null)
                return null;

            if (assetTypeCache.TryGetValue(instanceType, out Type cached))
                return cached;

            Type result = null;
            for (Type type = instanceType; type != null; type = type.BaseType)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(GameData<,>))
                {
                    result = typeof(GameDataAsset<,>).MakeGenericType(type.GetGenericArguments());
                    break;
                }
            }

            assetTypeCache[instanceType] = result;
            return result;
        }

        /// <summary>All assets deriving from the given asset type, sorted by index. Cached until the project changes.</summary>
        private static List<Entry> Catalog(Type assetType)
        {
            if (catalogCache.TryGetValue(assetType, out List<Entry> cached))
                return cached;

            var entries = new List<Entry>();
            var seenPaths = new HashSet<string>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom(assetType))
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition)
                    continue;

                foreach (string guid in AssetDatabase.FindAssets($"t:{type.Name}"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!seenPaths.Add(path))
                        continue;

                    // FindAssets matches by type name only: check the actual type
                    foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (asset is IGameDataBase && assetType.IsInstanceOfType(asset) && GameDataDrawerUtility.ReadIndex(asset) is object index)
                            entries.Add(new Entry(index, $"{index}: {asset.name}", path));
                    }
                }
            }

            entries.Sort((a, b) => Comparer<object>.Default.Compare(a.Index, b.Index));
            catalogCache[assetType] = entries;
            return entries;
        }
    }
}
