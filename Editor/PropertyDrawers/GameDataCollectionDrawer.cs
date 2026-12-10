using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

using static antunity.GameData.GameDataDrawerUtility;

namespace antunity.GameData
{
    /// <summary>
    /// Base drawer for the dictionary-style collections: draws the serialized list as a virtualized, reorderable list and reports
    /// entries the runtime lookup ignores (empty or duplicate indices). Holds no state, so one instance can serve any number of properties.
    /// </summary>
    public abstract class GameDataCollectionDrawer : PropertyDrawer
    {
        private const int MAX_REPORTED_ISSUES = 5;

        /// <summary>The name of the serialized list field.</summary>
        protected abstract string ListPropertyName { get; }

        /// <summary>The property of a list element that holds its game data.</summary>
        protected virtual SerializedProperty GetDataProperty(SerializedProperty element) => element;

        #region UI Toolkit

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty list = property.FindPropertyRelative(ListPropertyName);
            if (list == null)
                return new PropertyField(property);

            SerializedObject serializedObject = property.serializedObject;
            string listPath = list.propertyPath;

            var root = new VisualElement();

            var listView = new ListView
            {
                bindingPath = listPath,
                headerTitle = preferredLabel,
                tooltip = property.tooltip,
                showFoldoutHeader = true,
                showBoundCollectionSize = true,
                showAddRemoveFooter = true,
                showBorder = true,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
            };

            // Unity fills a new element with a copy of the last one, which would duplicate its index: clear asset references instead
            listView.itemsAdded += indices =>
            {
                if (!IsAlive(serializedObject))
                    return;

                serializedObject.Update();
                SerializedProperty current = serializedObject.FindProperty(listPath);

                foreach (int i in indices)
                {
                    if (i >= 0 && i < current.arraySize)
                    {
                        SerializedProperty data = GetDataProperty(current.GetArrayElementAtIndex(i));
                        if (data != null && data.propertyType == SerializedPropertyType.ObjectReference)
                            data.objectReferenceValue = null;
                    }
                }

                serializedObject.ApplyModifiedProperties();
            };

            var issues = new HelpBox(string.Empty, HelpBoxMessageType.Warning) { style = { display = DisplayStyle.None } };

            void Refresh(SerializedProperty current)
            {
                string report = Report(current);
                issues.text = report ?? string.Empty;
                issues.style.display = report == null ? DisplayStyle.None : DisplayStyle.Flex;
            }

            root.TrackPropertyValue(list, Refresh);
            root.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (!IsAlive(serializedObject))
                    return;

                SerializedProperty current = serializedObject.FindProperty(listPath);
                if (current != null)
                    Refresh(current);
            });

            // Keep the header foldout in step with the property's expanded state
            bool headerHooked = false;
            listView.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                Foldout header = listView.Q<Foldout>();
                if (header == null || headerHooked || !IsAlive(serializedObject))
                    return;

                headerHooked = true;

                header.value = property.isExpanded;
                header.RegisterValueChangedCallback(evt =>
                {
                    if (evt.target == header && IsAlive(serializedObject))
                        property.isExpanded = evt.newValue;
                });
            });

            root.Add(listView);
            root.Add(issues);
            return root;
        }

        /// <summary>Describes the entries ignored by the runtime lookup, or returns null if there are none.</summary>
        private string Report(SerializedProperty list)
        {
            var seen = new Dictionary<object, int>();
            var report = new StringBuilder();
            int issueCount = 0;

            for (int i = 0; i < list.arraySize; i++)
            {
                string issue = null;

                if (!TryGetIndex(GetDataProperty(list.GetArrayElementAtIndex(i)), out object index))
                    issue = $"Element {i} has no game data.";
                else if (seen.TryGetValue(index, out int first))
                    issue = $"Element {i} duplicates index {index} of element {first}.";
                else
                    seen.Add(index, i);

                if (issue == null)
                    continue;

                if (issueCount++ < MAX_REPORTED_ISSUES)
                    report.AppendLine(issue);
            }

            if (issueCount == 0)
                return null;

            if (issueCount > MAX_REPORTED_ISSUES)
                report.AppendLine($"...and {issueCount - MAX_REPORTED_ISSUES} more.");

            report.Append("These elements are ignored at runtime.");
            return report.ToString();
        }

        #endregion UI Toolkit

        #region IMGUI fallback

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty list = property.FindPropertyRelative(ListPropertyName);

            EditorGUI.BeginProperty(position, label, property);
            EditorGUI.PropertyField(position, list ?? property, label, true);
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            SerializedProperty list = property.FindPropertyRelative(ListPropertyName);
            return list != null ? EditorGUI.GetPropertyHeight(list, label, true) : base.GetPropertyHeight(property, label);
        }

        #endregion IMGUI fallback
    }
}
