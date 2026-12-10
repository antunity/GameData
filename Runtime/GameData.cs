using System;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    /// <summary>A type-agnostic contract for game data with a unique index.</summary>
    public interface IGameDataBase
    {
        /// <summary>Returns the index as a C# object.</summary>
        object GetIndex();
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
    public abstract class GameData<TIndex> : IGameData<TIndex>, IUseGameDataDrawer where TIndex : struct
    {
        [NonSerialized] private object boxedIndex;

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
        object IGameDataBase.GetIndex() => BoxedIndex.Get(ref boxedIndex, index);

        public GameData(TIndex index) => this.index = index;
    }

    /// <summary>Caches the boxed form of an index without going stale when Unity writes the serialized index directly.</summary>
    internal static class BoxedIndex
    {
        public static object Get<TIndex>(ref object cache, TIndex index)
        {
            if (cache is not TIndex cached || !EqualityComparer<TIndex>.Default.Equals(cached, index))
                cache = index;

            return cache;
        }
    }

    /// <summary>A contract for game data structs which must be copied during instantiation.</summary>
    /// <typeparam name="TValue">the type of the game data struct</typeparam>
    public interface ICopyable<TValue>
    {
        TValue Copy();
    }

    /// <summary>
    /// An implementation of an instance of game data with a struct that holds relevant game data.
    /// The provided struct represents a template for the game data instance.
    /// This class caches pairs of index and game data during first instantiation unless disabled in GameDataCacheManager.
    /// </summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    /// <typeparam name="TValue">the type of the data struct</typeparam>
    public class GameData<TIndex, TValue> : GameData<TIndex> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        // Not serialized: Unity creates deserialized copies (Instantiate, inspector edits) without calling the constructor.
        [NonSerialized] private GameDataDefinition<TIndex, TValue> definition = default;

        /// <summary>Returns the template struct for this instance of game data.</summary>
        public TValue Template => Definition.Template;

        private GameDataDefinition<TIndex, TValue> Definition
        {
            get
            {
                if (definition == null && !GameDataCache<TIndex, TValue>.TryGetDefinition(Index, out definition))
                    throw new KeyNotFoundException($"No template registered for index `{Index}` of `{GetType().Name}`. Instances deserialized by Unity recover their template from {nameof(GameDataCache<TIndex, TValue>)}, which requires {nameof(GameDataCacheManager)} to be enabled.");

                return definition;
            }
        }

        public GameData(TIndex index, TValue? template = null) : base(index) 
        {
            if (GameDataCacheManager.Enabled)
            {
                if (template.HasValue)
                    GameDataCache<TIndex, TValue>.RegisterTemplate(index, template.Value);

                if (!GameDataCache<TIndex, TValue>.TryGetDefinition(index, out definition))
                    throw new KeyNotFoundException($"No template registered for index `{index}` of `{GetType().Name}`.");
            }
            else
            {
                if (template.HasValue)
                    definition = new GameDataDefinition<TIndex, TValue>(index, template.Value);
                else
                    throw new NullReferenceException($"{nameof(template)} cannot be null. Did you accidentally disable GameDataCacheManager?");
            }
        }
    }
}