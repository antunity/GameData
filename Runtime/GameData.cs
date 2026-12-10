using System;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    /// <summary>A type-agnostic contract for game data with a unique index.</summary>
    public interface IGameDataBase
    {
        /// <summary>Returns the index as the requested type, without boxing.</summary>
        /// <typeparam name="TKey">the index type, or an integral type the index converts to without loss</typeparam>
        /// <exception cref="InvalidCastException">thrown when the index does not convert to the requested type</exception>
        TKey GetIndex<TKey>() where TKey : struct;
    }

    /// <summary>A type-specific contract for game data with a unique index.</summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    public interface IGameData<TIndex> : IGameDataBase
    {
        /// <summary>Returns the index of the game data.</summary>
        TIndex Index { get; }
    }

    /// <summary>An implementation of IGameData for game data with a unique index. Drawn by the game data drawer in the inspector.</summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    [Serializable]
    public abstract class GameData<TIndex> : IGameData<TIndex>, IIndexSource, IUseGameDataDrawer where TIndex : struct
    {
        public override string ToString() => $"[{index}]";

        [SerializeField] private TIndex index = default;

        /// <inheritdoc/>
        /// <remarks>Changing the index of data held in a registry does not re-key the registry.</remarks>
        public TIndex Index
        {
            get => index;
            set => index = value;
        }

        /// <inheritdoc/>
        public TKey GetIndex<TKey>() where TKey : struct => IndexConvert.Convert<TIndex, TKey>(index);

        IndexMap IIndexSource.CreateIndexMap() => new IndexMap<TIndex>();

        public GameData(TIndex index) => this.index = index;
    }

    /// <summary>A contract for game data structs which must be copied during instantiation.</summary>
    /// <typeparam name="TValue">the type of the game data struct</typeparam>
    public interface ICopyable<TValue>
    {
        TValue Copy();
    }

    /// <summary>
    /// An instance of indexed game data whose template is held in <see cref="GameDataCache{TIndex, TValue}"/>, the source of truth for templates.
    /// Only the index is serialized: copies Unity creates without calling a constructor (Instantiate, inspector edits) find their template by index.
    /// Overriding a template in the cache reaches every instance with that index.
    /// </summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    /// <typeparam name="TValue">the type of the data struct</typeparam>
    public class GameData<TIndex, TValue> : GameData<TIndex> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        // Not serialized: resolved from the cache by index
        [NonSerialized] private GameDataDefinition<TIndex, TValue> definition = default;

        /// <summary>Returns the template for this instance of game data, as currently registered in the cache.</summary>
        public TValue Template => Definition.Template;

        private GameDataDefinition<TIndex, TValue> Definition
        {
            get
            {
                // Re-resolve when the index changed since the definition was cached
                if (definition == null || !EqualityComparer<TIndex>.Default.Equals(definition.Index, Index))
                    definition = Resolve(Index);

                return definition;
            }
        }

        /// <summary>Creates an instance of the template registered for the index.</summary>
        /// <param name="index">the index</param>
        /// <exception cref="KeyNotFoundException">thrown when no template is registered for the index</exception>
        public GameData(TIndex index) : base(index) => definition = Resolve(index);

        /// <summary>
        /// Creates an instance from an asset, first registering the asset's template unless its index already has one.
        /// The instance uses the registered template, which is an override if one was set.
        /// </summary>
        /// <param name="asset">the asset providing the index and, unless already registered, the template</param>
        public GameData(GameDataAsset<TIndex, TValue> asset) : base(asset != null ? asset.Index : throw new ArgumentNullException(nameof(asset))) =>
            definition = GameDataCache<TIndex, TValue>.RegisterAsset(asset);

        /// <summary>Registers an asset's template unless its index already has one, and returns the index: lets an asset constructor chain to an index constructor.</summary>
        /// <param name="asset">the asset providing the index and, unless already registered, the template</param>
        protected static TIndex Registered(GameDataAsset<TIndex, TValue> asset) => GameDataCache<TIndex, TValue>.RegisterAsset(asset).Index;

        private GameDataDefinition<TIndex, TValue> Resolve(TIndex index) => GameDataCache<TIndex, TValue>.TryGetDefinition(index, out var found)
            ? found
            : throw new KeyNotFoundException($"No template registered for index `{index}` of `{GetType().Name}`. Register it in {nameof(GameDataCache<TIndex, TValue>)}<{typeof(TIndex).Name}, {typeof(TValue).Name}> (or create the instance from its asset) first.");
    }
}
