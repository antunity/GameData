using UnityEngine;

namespace antunity.GameData
{
    /// <summary>A serialized form of indexed game data using ScriptableObject and implementing IGameData.</summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    public abstract class GameDataAsset<TIndex> : ScriptableObject, IGameData<TIndex>, IIndexSource where TIndex : struct
    {
        public override string ToString() => name;

        [Tooltip("A unique index associated with this game data entry.")]
        [SerializeField] protected TIndex index = default;

        /// <inheritdoc/>
        public TIndex Index => index;

        /// <inheritdoc/>
        public TKey GetIndex<TKey>() where TKey : struct => IndexConvert.Convert<TIndex, TKey>(index);

        IndexMap IIndexSource.CreateIndexMap() => new IndexMap<TIndex>();
    }

    /// <summary>A serialized form of an indexed game data instance with a struct to hold relevant game data.</summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    /// <typeparam name="TValue">the type of the data struct</typeparam>
    public abstract class GameDataAsset<TIndex, TValue> : GameDataAsset<TIndex> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        [Tooltip("A template for this game data entry.")]
        [SerializeField] protected TValue template = default;

        /// <summary>Returns the template struct of this asset. The asset is the template's original: the game-wide template is the one registered in <see cref="GameDataCache{TIndex, TValue}"/>.</summary>
        public TValue Template => template;

        /// <summary>Registers this asset's template in the cache unless its index already has one.</summary>
        /// <returns>true if the template was registered, false if the index already had one</returns>
        public bool Register() => GameDataCache<TIndex, TValue>.Register(this);
    }
}
