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
    /// A custom property drawer for game data types typically contained in registries and lists.
    /// Lays out children vertically (a foldout headed by the entry's name or index) or horizontally (one column per child),
    /// as specified by <see cref="GameDataDrawerAttribute"/>. Children with their own layout attribute are laid out recursively.
    /// </summary>
    /// <remarks>
    /// The UI Toolkit path builds its elements once and keeps no state, so one drawer instance can safely serve every element of a list.
    /// <see cref="OnGUI"/> is a plain vertical fallback for IMGUI-only inspectors.
    /// </remarks>
    [CustomPropertyDrawer(typeof(IUseGameDataDrawer), true)]
    public class GameDataPropertyDrawer : PropertyDrawer
    {
        private const float COLUMN_SPACING = 4f;

        private const float BOOL_COLUMN_WIDTH = 40f;

        /// <summary>Room for the expand arrow of a list entry.</summary>
        private const float ENTRY_INDENT = 15f;

        #region UI Toolkit

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            Type type = ResolveRootType(property, fieldInfo);
            GameDataLayout layout = GetLayout(type);

            // Types that opt into this drawer without specifying a layout are drawn vertically
            if (layout == GameDataLayout.None)
                layout = GameDataLayout.Vertical;

            return Build(property, type, layout, preferredLabel);
        }

        private static VisualElement Build(SerializedProperty property, Type type, GameDataLayout layout, string label)
        {
            List<SerializedProperty> children = new(VisibleChildren(property));

            // A wrapper around a single field (e.g. EnumData) is drawn as that field
            if (children.Count == 1 && !IsComposite(children[0]))
                return CreateField(children[0], label);

            if (IsListElement(property) && children.Count > 1)
                return BuildListEntry(property, type, layout, children);

            return layout == GameDataLayout.Horizontal
                ? BuildHorizontal(property, type, children, label)
                : BuildVertical(property, type, children, label);
        }

        /// <summary>
        /// A list entry: an expand arrow beside the field that identifies the entry (its index or data), always on the first row.
        /// The remaining fields follow from the second row when expanded, laid out as columns or stacked as the type specifies.
        /// The state is remembered in the property's expanded flag.
        /// </summary>
        private static VisualElement BuildListEntry(SerializedProperty property, Type type, GameDataLayout layout, List<SerializedProperty> children)
        {
            // The foldout itself shows and hides the following rows, so they always match the arrow however it is toggled
            // (mouse, keyboard, or the list view acting on it without sending a change event)
            var entry = new Foldout { text = string.Empty, value = property.isExpanded };

            // The arrow is lifted out of the flow so the identifying field can sit beside it, outside the foldout's content
            Toggle toggle = entry.Q<Toggle>();
            if (toggle != null)
            {
                toggle.style.position = Position.Absolute;
                toggle.style.left = 0f;
                toggle.style.top = 0f;
                toggle.style.marginLeft = 0f;
                toggle.style.marginTop = 0f;
            }

            // First row: the identifying field, unlabelled and indented like the content below
            VisualElement head = BuildChild(type, children[0], string.Empty);
            head.tooltip = children[0].tooltip;
            head.style.marginLeft = ENTRY_INDENT;
            entry.hierarchy.Insert(entry.hierarchy.IndexOf(entry.contentContainer), head);

            // Following rows: everything else, inside the foldout's content
            List<SerializedProperty> rest = children.GetRange(1, children.Count - 1);
            VisualElement body = layout == GameDataLayout.Horizontal ? BuildColumns(type, rest) : BuildStack(type, rest);
            entry.contentContainer.style.marginLeft = ENTRY_INDENT;
            entry.Add(body);

            // Bool fields in the entry also send ChangeEvents that bubble up here: read the foldout's own state
            entry.RegisterValueChangedCallback(_ =>
            {
                if (IsAlive(property.serializedObject) && property.isExpanded != entry.value)
                    property.isExpanded = entry.value;
            });

            return entry;
        }

        private static VisualElement BuildVertical(SerializedProperty property, Type type, List<SerializedProperty> children, string label)
        {
            // Unlabelled (e.g. a cell of a horizontal layout, whose column already names it): show the children inline
            if (label == string.Empty)
                return BuildStack(type, children);

            Foldout foldout = CreateHeaderFoldout(property, label);

            foreach (SerializedProperty child in children)
                foldout.Add(BuildChild(type, child, null));

            return foldout;
        }

        private static VisualElement BuildStack(Type type, List<SerializedProperty> children)
        {
            var stack = new VisualElement();
            foreach (SerializedProperty child in children)
                stack.Add(BuildChild(type, child, null));

            return stack;
        }

        /// <summary>A collapsible header named after the entry, remembering its state in the property's expanded flag.</summary>
        private static Foldout CreateHeaderFoldout(SerializedProperty property, string label)
        {
            var foldout = new Foldout
            {
                text = VerticalHeader(property, label),
                value = property.isExpanded,
            };

            // ChangeEvents from child fields bubble up: only react to the foldout's own toggle
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout && IsAlive(property.serializedObject))
                    property.isExpanded = evt.newValue;
            });

            string path = property.propertyPath;
            foldout.TrackPropertyValue(property, changed =>
            {
                if (changed.propertyPath == path)
                    foldout.text = VerticalHeader(changed, label);
            });

            return foldout;
        }

        private static VisualElement BuildHorizontal(SerializedProperty property, Type type, List<SerializedProperty> children, string label)
        {
            var container = new VisualElement();

            if (!string.IsNullOrEmpty(label))
                container.Add(CreateHeading(label, property.tooltip));

            container.Add(BuildColumns(type, children));
            return container;
        }

        /// <summary>One column per child, each headed by the child's name.</summary>
        private static VisualElement BuildColumns(Type type, List<SerializedProperty> children)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };

            // PropertyFields create their inner fields when bound, so compact them once they exist
            row.RegisterCallback<GeometryChangedEvent>(_ => CompactFields(row));

            for (int i = 0; i < children.Count; i++)
            {
                SerializedProperty child = children[i];
                bool isBool = child.propertyType == SerializedPropertyType.Boolean;

                var column = new VisualElement
                {
                    style =
                    {
                        flexGrow = isBool ? 0f : 1f,
                        flexShrink = 1f,
                        flexBasis = isBool ? BOOL_COLUMN_WIDTH : 0f,
                        minWidth = isBool ? BOOL_COLUMN_WIDTH : 0f,
                        marginRight = i < children.Count - 1 ? COLUMN_SPACING : 0f,
                    }
                };

                column.Add(CreateHeading(child.displayName, child.tooltip));

                column.Add(BuildChild(type, child, string.Empty));
                row.Add(column);
            }

            return row;
        }

        /// <summary>Builds a child: types with their own layout attribute are laid out recursively, everything else uses its default (or custom) drawer.</summary>
        private static VisualElement BuildChild(Type parentType, SerializedProperty child, string label)
        {
            Type childType = ResolveChildType(parentType, child);

            // Managed references can change type at any time, lists manage their own elements, and types with a drawer
            // of their own (e.g. registries) know best how to draw themselves: leave all of these to their drawers
            if (child.propertyType == SerializedPropertyType.Generic && !child.isArray && childType != null && !HasCustomDrawer(childType))
            {
                // A wrapper around a single field (e.g. EnumData) is drawn as that field
                SerializedProperty single = SingleFieldOf(child);
                if (single != null)
                    return CreateField(single, label ?? child.displayName);

                if (GetLayout(childType) == GameDataLayout.Horizontal)
                    return Build(child, childType, GameDataLayout.Horizontal, label ?? child.displayName);

                // Everything else is named by a plain heading (none in a column, whose header already names it) and never collapses:
                // its fields follow right below, without extra indent
                return WithHeading(label ?? child.displayName, child.tooltip, BuildFlattened(childType, child));
            }

            // The index of a runtime instance: show it by the name of the asset it refers to
            VisualElement indexField = GameDataIndexField.TryCreate(parentType, child, label);
            if (indexField != null)
                return indexField;

            return CreateField(child, label);
        }

        private const string COMPACT_CLASS = "antunity-gamedata-compact";

        /// <summary>
        /// Fits labelled fields into narrow columns: the inspector's fixed label width and minimum input width are dropped,
        /// so the label and input share the cell and both shrink. Truncated labels show their full text as a tooltip.
        /// </summary>
        private static void CompactFields(VisualElement root)
        {
            root.Query(className: BaseField<int>.ussClassName).ForEach(field =>
            {
                if (field.ClassListContains(COMPACT_CLASS))
                    return;

                field.AddToClassList(COMPACT_CLASS);
                field.RemoveFromClassList(BaseField<int>.alignedFieldUssClassName);
                field.style.minWidth = 0f;

                Label label = field.Q<Label>(className: BaseField<int>.labelUssClassName);
                if (label != null)
                {
                    label.style.minWidth = 0f;
                    label.style.width = Length.Percent(50f);
                    label.style.flexShrink = 1f;
                    label.style.overflow = Overflow.Hidden;
                    label.style.textOverflow = TextOverflow.Ellipsis;

                    if (string.IsNullOrEmpty(label.tooltip))
                        label.tooltip = label.text;
                }

                VisualElement input = field.Q(className: BaseField<int>.inputUssClassName);
                if (input != null)
                {
                    input.style.minWidth = 0f;
                    input.style.flexShrink = 1f;
                }
            });
        }

        private static VisualElement WithHeading(string heading, string tooltip, VisualElement content)
        {
            if (string.IsNullOrEmpty(heading))
                return content;

            var container = new VisualElement();
            container.Add(CreateHeading(heading, tooltip));
            container.Add(content);
            return container;
        }

        private static Label CreateHeading(string text, string tooltip) => new(text)
        {
            tooltip = tooltip,
            style = { unityFontStyleAndWeight = FontStyle.Bold, marginLeft = 3f, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis }
        };

        private static VisualElement BuildFlattened(Type type, SerializedProperty property) => BuildStack(type, new List<SerializedProperty>(VisibleChildren(property)));

        private static PropertyField CreateField(SerializedProperty property, string label)
        {
            // Bound by the inspector together with the rest of the drawer's elements
            return label == null ? new PropertyField(property) : new PropertyField(property, label);
        }

        private static SerializedProperty SingleFieldOf(SerializedProperty property)
        {
            SerializedProperty single = null;
            foreach (SerializedProperty child in VisibleChildren(property))
            {
                if (single != null)
                    return null;

                single = child;
            }

            return single != null && !IsComposite(single) ? single : null;
        }

        private static bool IsComposite(SerializedProperty property) =>
            property.propertyType is SerializedPropertyType.Generic or SerializedPropertyType.ManagedReference || property.isArray && property.propertyType != SerializedPropertyType.String;

        private static string VerticalHeader(SerializedProperty property, string label)
        {
            string entry = DescribeEntry(property);
            string name = string.IsNullOrEmpty(label) ? null : label;

            // List elements and unlabelled entries (e.g. inside a horizontal column, which has its own header) are named by their content
            if (IsListElement(property) || name == null)
                return entry ?? name ?? property.displayName;

            return entry != null ? $"{name}: {entry}" : name;
        }

        #endregion UI Toolkit

        #region IMGUI fallback

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect row = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            property.isExpanded = EditorGUI.Foldout(row, property.isExpanded, new GUIContent(VerticalHeader(property, label.text), label.tooltip), true);

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = row.yMax + EditorGUIUtility.standardVerticalSpacing;

                foreach (SerializedProperty child in VisibleChildren(property))
                {
                    float height = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, height), child, true);
                    y += height + EditorGUIUtility.standardVerticalSpacing;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;

            if (property.isExpanded)
                foreach (SerializedProperty child in VisibleChildren(property))
                    height += EditorGUI.GetPropertyHeight(child, true) + EditorGUIUtility.standardVerticalSpacing;

            return height;
        }

        #endregion IMGUI fallback
    }
}
