using UnityEditor;
using UnityEngine;

namespace antunity.GameData
{
    internal static class LAYOUT
    {
        public const float BASE_PADDING = 2.0f;

        public const float BASE_COLUMN_INSET = 9f;

        public const float BASE_ROW_HEIGHT = 18f;
    }

    /// <summary>IMGUI helpers for laying out fields in columns or rows inside custom property drawers.</summary>
    public static class PropertyDrawerExtensions
    {
        public static Rect HorizontalFieldPosition(this PropertyDrawer propertyDrawer, Rect origin, int i, int numItems)
        {
            float widthPerProperty = origin.width / numItems;

            float spacer = 0.05f * widthPerProperty;
            float propertyWidth = widthPerProperty - (1f - 1f / numItems) * spacer;
            return new Rect(origin.x + i * (propertyWidth + spacer), origin.y, propertyWidth, origin.height);
        }

        public static void HorizontalPropertyField(this PropertyDrawer propertyDrawer, Rect origin, SerializedProperty property, GUIContent label, int i, int numItems)
        {
            Rect fieldPosition = HorizontalFieldPosition(propertyDrawer, origin, i, numItems);

            using (new LabelWidthScope(GUI.skin.box.CalcSize(label).x))
                EditorGUI.PropertyField(fieldPosition, property, label);
        }

        public static void HorizontalSlider(this PropertyDrawer propertyDrawer, Rect origin, SerializedProperty property, float valueMin, float valueMax, GUIContent label, int i, int numItems)
        {
            Rect fieldPosition = HorizontalFieldPosition(propertyDrawer, origin, i, numItems);

            using (new LabelWidthScope(GUI.skin.box.CalcSize(label).x))
                EditorGUI.Slider(fieldPosition, property, valueMin, valueMax, label);
        }

        public static Rect VerticalFieldPosition(this PropertyDrawer propertyDrawer, Rect origin, int i, int numItems, float offsetY)
        {
            float propertyHeight = LAYOUT.BASE_ROW_HEIGHT - (1f - 1f / numItems) * LAYOUT.BASE_PADDING;
            return new Rect(origin.x, origin.y + i * (propertyHeight + LAYOUT.BASE_PADDING) + offsetY, origin.width, propertyHeight);
        }

        public static void VerticalPropertyField(this PropertyDrawer propertyDrawer, Rect origin, SerializedProperty property, GUIContent label, int i, int numItems, float labelWidth, float offsetY)
        {
            Rect fieldPosition = VerticalFieldPosition(propertyDrawer, origin, i, numItems, offsetY);

            using (new LabelWidthScope(labelWidth))
                EditorGUI.PropertyField(fieldPosition, property, label);
        }

        /// <summary>Sets EditorGUIUtility.labelWidth for a scope and restores it afterwards, so it does not leak into later fields.</summary>
        private readonly struct LabelWidthScope : System.IDisposable
        {
            private readonly float previous;

            public LabelWidthScope(float width)
            {
                previous = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = width;
            }

            public void Dispose() => EditorGUIUtility.labelWidth = previous;
        }
    }
}
