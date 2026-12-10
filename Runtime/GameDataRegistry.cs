using System;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    /// <summary>
    /// A serializable dictionary-style registry for serializing game data by their unique index.
    /// This structure is Unity inspector-friendly.
    /// </summary>
    /// <typeparam name="TGameData">the type of the serialized game data</typeparam>
    [Serializable]
    public class GameDataRegistry<TGameData> : GameDataCollection<TGameData, TGameData>, ICopyable<GameDataRegistry<TGameData>> where TGameData : class, IGameDataBase
    {
        #region ICopyable

        public GameDataRegistry<TGameData> Copy()
        {
            var copy = new GameDataRegistry<TGameData>();
            copy.CopyEntriesFrom(this);
            return copy;
        }

        #endregion ICopyable

        #region Indexers

        // Indexers cannot be generic: one per integral key type. Setting adds the data, or replaces the data with the same index.
        public TGameData this[byte index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[sbyte index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[ushort index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[short index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[uint index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[int index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[ulong index] { get => GetData(index); set => SetData(index, value); }
        public TGameData this[long index] { get => GetData(index); set => SetData(index, value); }

        #endregion Indexers

        [SerializeField] private List<TGameData> items = new();

        protected override List<TGameData> Entries => items;

        protected override TGameData DataOf(TGameData entry) => entry;

        /// <summary>Gets game data by index.</summary>
        /// <param name="index">the index</param>
        /// <returns>the game data</returns>
        /// <exception cref="KeyNotFoundException">thrown when the index is not found in the registry</exception>
        public TGameData GetData<TKey>(TKey index) where TKey : struct =>
            TryGetData(index, out TGameData data) ? data : throw new KeyNotFoundException($"Index `{index}` not found in registry of `{typeof(TGameData).Name}`");

        /// <summary>Adds the game data, or replaces the data with the same index.</summary>
        /// <param name="index">the index, which must be the index of the data</param>
        /// <param name="data">the game data</param>
        /// <exception cref="ArgumentException">thrown when the index is not the index of the data</exception>
        public void SetData<TKey>(TKey index, TGameData data) where TKey : struct
        {
            ThrowIfIndexMismatch(index, data);
            AddOrUpdate(data);
        }

        /// <summary>Adds the game data, or replaces the data with the same index.</summary>
        /// <param name="data">the game data</param>
        public void Set(TGameData data) => AddOrUpdate(data);

        /// <summary>Adds a game data entry to the registry.</summary>
        /// <param name="data">the game data</param>
        /// <exception cref="ArgumentException">thrown when data with the same index is already in the registry</exception>
        public void Add(TGameData data) => AddOrThrow(data);
    }
}
