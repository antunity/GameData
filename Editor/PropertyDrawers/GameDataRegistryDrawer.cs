using UnityEditor;

namespace antunity.GameData
{
    /// <summary>A custom property drawer for GameDataRegistry&lt;&gt;.</summary>
    [CustomPropertyDrawer(typeof(GameDataRegistry<>), true)]
    public class GameDataRegistryDrawer : GameDataCollectionDrawer
    {
        protected override string ListPropertyName => "items";
    }
}
