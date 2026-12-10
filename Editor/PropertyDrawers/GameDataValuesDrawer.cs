using UnityEditor;

namespace antunity.GameData
{
    /// <summary>A custom property drawer for GameDataValues&lt;,&gt; and its subclasses (e.g. EnumDataValues&lt;,&gt;).</summary>
    [CustomPropertyDrawer(typeof(GameDataValues<,>), true)]
    [CustomPropertyDrawer(typeof(EnumDataValues<,>))]
    public class GameDataValuesDrawer : GameDataCollectionDrawer
    {
        protected override string ListPropertyName => "dataValuePairs";

        protected override SerializedProperty GetDataProperty(SerializedProperty element) => element.FindPropertyRelative("data");
    }
}
