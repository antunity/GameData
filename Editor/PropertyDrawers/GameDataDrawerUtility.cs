using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;

namespace antunity.GameData
{
    /// <summary>Stateless helpers shared by the game data drawers. All caches are keyed by type and safe to share.</summary>
    internal static class GameDataDrawerUtility
    {
        /// <summary>
        /// Whether a serialized object can still be used. Inspectors rebuild often (especially in play mode) and dispose their
        /// serialized objects, while callbacks registered by a drawer can still fire on the elements built for the old one.
        /// </summary>
        public static bool IsAlive(SerializedObject serializedObject)
        {
            if (serializedObject == null)
                return false;

            try
            {
                return serializedObject.targetObject != null;
            }
            catch (Exception)
            {
                // A disposed serialized object throws from every native call
                return false;
            }
        }

        /// <summary>Unity picks property drawers by type, so the layout attribute only takes effect on types that also opt into the drawer.</summary>
        [InitializeOnLoadMethod]
        private static void WarnAboutLayoutsWithoutDrawer()
        {
            foreach (Type type in TypeCache.GetTypesWithAttribute<GameDataDrawerAttribute>())
            {
                if (!typeof(IUseGameDataDrawer).IsAssignableFrom(type))
                    UnityEngine.Debug.LogWarning($"{type.FullName} has [{nameof(GameDataDrawerAttribute).Replace("Attribute", string.Empty)}] but does not implement {nameof(IUseGameDataDrawer)}: its layout only applies where it is nested in another game data type.");
            }
        }

        private static Dictionary<Type, bool> drawerTypes;

        private static readonly Dictionary<Type, bool> hasDrawerCache = new();

        /// <summary>Whether a type has a custom property drawer other than the game data drawer (directly, or via a base type or interface the drawer applies to).</summary>
        public static bool HasCustomDrawer(Type type)
        {
            if (type == null)
                return false;

            if (hasDrawerCache.TryGetValue(type, out bool cached))
                return cached;

            drawerTypes ??= CollectDrawerTypes();

            bool result = false;
            if (drawerTypes == null)
                result = true; // Unknown: be conservative and leave the type to Unity
            else
            {
                foreach (var (drawnType, useForChildren) in drawerTypes)
                {
                    if (drawnType == type || drawnType.IsGenericTypeDefinition && IsGenericOf(type, drawnType, useForChildren))
                        result = true;
                    else if (useForChildren && drawnType.IsAssignableFrom(type))
                        result = true;

                    if (result)
                        break;
                }
            }

            hasDrawerCache[type] = result;
            return result;
        }

        /// <summary>Whether a type is a closed form of a generic definition, or (if children count) derives from one.</summary>
        private static bool IsGenericOf(Type type, Type definition, bool includeBaseTypes)
        {
            for (Type current = type; current != null; current = includeBaseTypes ? current.BaseType : null)
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == definition)
                    return true;
            }

            return false;
        }

        private static Dictionary<Type, bool> CollectDrawerTypes()
        {
            FieldInfo typeField = typeof(CustomPropertyDrawer).GetField("m_Type", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo childrenField = typeof(CustomPropertyDrawer).GetField("m_UseForChildren", BindingFlags.Instance | BindingFlags.NonPublic);
            if (typeField == null || childrenField == null)
                return null;

            var result = new Dictionary<Type, bool>();
            foreach (Type drawer in TypeCache.GetTypesWithAttribute<CustomPropertyDrawer>())
            {
                // The game data drawer itself does not count: only drawers made for specific types do
                if (drawer == typeof(GameDataPropertyDrawer))
                    continue;

                foreach (CustomPropertyDrawer attribute in drawer.GetCustomAttributes<CustomPropertyDrawer>(false))
                {
                    if (typeField.GetValue(attribute) is Type drawnType && !typeof(UnityEngine.PropertyAttribute).IsAssignableFrom(drawnType))
                        result[drawnType] = (result.TryGetValue(drawnType, out bool existing) && existing) || (bool)childrenField.GetValue(attribute);
                }
            }

            return result;
        }

        private const BindingFlags FIELD_FLAGS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly Dictionary<(Type, string), Type> fieldTypeCache = new();

        private static readonly Dictionary<Type, GameDataLayout> layoutCache = new();

        /// <summary>Enumerates the visible direct children of a property.</summary>
        public static IEnumerable<SerializedProperty> VisibleChildren(SerializedProperty property)
        {
            SerializedProperty iterator = property.Copy();
            SerializedProperty end = property.GetEndProperty();

            if (!iterator.NextVisible(true))
                yield break;

            while (!SerializedProperty.EqualContents(iterator, end))
            {
                yield return iterator.Copy();

                if (!iterator.NextVisible(false))
                    yield break;
            }
        }

        /// <summary>Resolves the type a drawer was created for: managed references use their live value, list elements their element type.</summary>
        public static Type ResolveRootType(SerializedProperty property, FieldInfo fieldInfo)
        {
            if (property.propertyType == SerializedPropertyType.ManagedReference)
                return property.managedReferenceValue?.GetType();

            Type type = fieldInfo?.FieldType;
            if (type != null && property.propertyPath.EndsWith("]"))
                type = ElementType(type);

            return type;
        }

        /// <summary>Resolves the type of a child property from its parent's type, without reading the property's value.</summary>
        public static Type ResolveChildType(Type parentType, SerializedProperty child)
        {
            if (child.propertyType == SerializedPropertyType.ManagedReference)
                return child.managedReferenceValue?.GetType();

            if (parentType == null)
                return null;

            var key = (parentType, child.name);
            if (fieldTypeCache.TryGetValue(key, out Type cached))
                return cached;

            Type result = null;
            for (Type type = parentType; type != null && result == null; type = type.BaseType)
                result = type.GetField(child.name, FIELD_FLAGS)?.FieldType;

            fieldTypeCache[key] = result;
            return result;
        }

        public static GameDataLayout GetLayout(Type type)
        {
            if (type == null)
                return GameDataLayout.None;

            if (layoutCache.TryGetValue(type, out GameDataLayout cached))
                return cached;

            var attribute = type.GetCustomAttribute<GameDataDrawerAttribute>(inherit: true);
            GameDataLayout layout = attribute?.Layout ?? GameDataLayout.None;

            layoutCache[type] = layout;
            return layout;
        }

        public static bool IsListElement(SerializedProperty property) => property.propertyPath.EndsWith("]");

        /// <summary>Attempts to read the game data index stored in a property (an asset reference, a managed reference or an inline struct/class with an index field).</summary>
        public static bool TryGetIndex(SerializedProperty property, out object index)
        {
            index = null;

            if (property == null)
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    var obj = property.objectReferenceValue;
                    if (obj && obj is IGameDataBase)
                        index = ReadIndex(obj);
                    break;

                case SerializedPropertyType.ManagedReference:
                case SerializedPropertyType.Generic:
                    index = IndexValueOf(property.FindPropertyRelative(INDEX_FIELD));
                    break;
            }

            return index != null;
        }

        /// <summary>The serialized index of a game data asset, boxed for display and comparison in the editor.</summary>
        public static object ReadIndex(UnityEngine.Object asset)
        {
            if (!asset)
                return null;

            using var serializedObject = new SerializedObject(asset);
            return IndexValueOf(serializedObject.FindProperty(INDEX_FIELD));
        }

        // The serialized name of the index field in GameData and GameDataAsset
        private const string INDEX_FIELD = "index";

        private static object IndexValueOf(SerializedProperty indexProperty) =>
            indexProperty != null && indexProperty.propertyType != SerializedPropertyType.Generic ? indexProperty.boxedValue : null;

        /// <summary>A short label identifying a game data entry, e.g. an asset's name or its index.</summary>
        public static string DescribeEntry(SerializedProperty property, int depth = 0)
        {
            if (property == null || depth > 2)
                return null;

            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    var obj = property.objectReferenceValue;
                    return obj ? obj.name : null;

                case SerializedPropertyType.Enum:
                    int i = property.enumValueIndex;
                    return i >= 0 && i < property.enumDisplayNames.Length ? property.enumDisplayNames[i] : property.intValue.ToString();

                case SerializedPropertyType.Generic:
                case SerializedPropertyType.ManagedReference:
                    foreach (SerializedProperty child in VisibleChildren(property))
                    {
                        if (child.name == "index" && child.propertyType != SerializedPropertyType.Generic)
                            return $"{DescribeValue(child)}";

                        // Only the first child identifies the entry (e.g. the data of a data-value pair)
                        return DescribeEntry(child, depth + 1);
                    }
                    return null;

                default:
                    return null;
            }
        }

        private static string DescribeValue(SerializedProperty property) => property.propertyType == SerializedPropertyType.Enum
            ? DescribeEntry(property)
            : $"[{property.boxedValue}]";

        private static Type ElementType(Type type)
        {
            if (type.IsArray)
                return type.GetElementType();

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
                return type.GetGenericArguments()[0];

            return type;
        }
    }
}
