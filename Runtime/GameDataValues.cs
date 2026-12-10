using System;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    /// <summary>A struct pairing game data with a value, similar to key-value-pairs in dictionaries. Used as the building block in GameDataValues.</summary>
    /// <typeparam name="TGameData">the game data type</typeparam>
    /// <typeparam name="TValue">the value type</typeparam>
    [Serializable]
    public struct DataValuePair<TGameData, TValue> : IUseGameDataDrawer where TGameData : IGameDataBase
    {
        [Tooltip("An indexed data entry associated with a value.")]
        [SerializeField] private TGameData data;

        [Tooltip("A value associated with this data entry.")]
        [SerializeField] private TValue value;

        /// <summary>Use to access the data.</summary>
        public TGameData Data
        {
            get => data;
            set => data = value;
        }

        /// <summary>Use to access the value.</summary>
        public TValue Value
        {
            get => value;
            set => this.value = value;
        }

        public DataValuePair(TGameData data, TValue value = default)
        {
            this.data = data;
            this.value = value;
        }
    }

    /// <summary>A serializable dictionary-style list of data-value-pairs. This structure is Unity inspector-friendly.</summary>
    /// <typeparam name="TGameData">the type of the serialized game data</typeparam>
    /// <typeparam name="TValue">the type of the value associated with the game data</typeparam>
    [Serializable]
    public class GameDataValues<TGameData, TValue> : GameDataCollection<DataValuePair<TGameData, TValue>, TGameData>, ICopyable<GameDataValues<TGameData, TValue>> where TGameData : IGameDataBase
    {
        #region ICopyable

        public GameDataValues<TGameData, TValue> Copy()
        {
            var copy = new GameDataValues<TGameData, TValue>();
            copy.CopyEntriesFrom(this);
            return copy;
        }

        #endregion ICopyable

        #region Indexers

        // Indexers cannot be generic: one per integral key type. Setting changes the value of an existing entry.
        public TValue this[byte index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[sbyte index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[ushort index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[short index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[uint index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[int index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[ulong index] { get => GetValue(index); set => SetValue(index, value); }
        public TValue this[long index] { get => GetValue(index); set => SetValue(index, value); }

        #endregion Indexers

        [SerializeField] protected List<DataValuePair<TGameData, TValue>> dataValuePairs = new();

        protected override List<DataValuePair<TGameData, TValue>> Entries => dataValuePairs;

        protected override TGameData DataOf(DataValuePair<TGameData, TValue> entry) => entry.Data;

        /// <summary>Can be used to get or set values in the list. Setting adds the entry if it is not found.</summary>
        /// <param name="asset">the game data</param>
        /// <returns>the associated value</returns>
        public TValue this[TGameData asset]
        {
            get => TryGetValue(asset, out TValue value) ? value : throw new KeyNotFoundException($"{asset} not found in list of `{typeof(TGameData).Name}`");
            set => AddOrUpdate(new DataValuePair<TGameData, TValue>(asset, value));
        }

        /// <summary>A snapshot of the values in the list.</summary>
        public IReadOnlyList<TValue> Values
        {
            get
            {
                var values = new List<TValue>(Count);
                foreach (var pair in this)
                    values.Add(pair.Value);

                return values.AsReadOnly();
            }
        }

        /// <summary>Gets the value associated with an index.</summary>
        /// <exception cref="KeyNotFoundException">thrown when the index is not found in the list</exception>
        public TValue GetValue<TKey>(TKey index) where TKey : struct =>
            TryGetValue(index, out TValue value) ? value : throw new KeyNotFoundException($"Index `{index}` not found in list of `{typeof(TGameData).Name}`");

        /// <summary>Changes the value associated with an index.</summary>
        /// <exception cref="KeyNotFoundException">thrown when the index is not found in the list</exception>
        public void SetValue<TKey>(TKey index, TValue value) where TKey : struct
        {
            if (!TryGetPosition(index, out int i))
                throw new KeyNotFoundException($"Index `{index}` not found in list of `{typeof(TGameData).Name}`");

            dataValuePairs[i] = new DataValuePair<TGameData, TValue>(dataValuePairs[i].Data, value);
        }

        /// <summary>Adds an entry to the list.</summary>
        /// <param name="item">the game data</param>
        /// <param name="value">the value associated with the game data</param>
        /// <exception cref="ArgumentException">thrown when data with the same index is already in the list</exception>
        public void Add(TGameData item, TValue value) => AddOrThrow(new DataValuePair<TGameData, TValue>(item, value));

        /// <summary>Attempts to get a value by the specified index.</summary>
        /// <param name="index">the index</param>
        /// <param name="value">the returned value</param>
        /// <returns>true if the index was found</returns>
        public bool TryGetValue<TKey>(TKey index, out TValue value) where TKey : struct
        {
            if (TryGetPosition(index, out int i))
            {
                value = dataValuePairs[i].Value;
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>Attempts to get a value by the specified game data entry.</summary>
        /// <param name="item">the game data</param>
        /// <param name="value">the returned value</param>
        /// <returns>true if the game data was found</returns>
        public bool TryGetValue(TGameData item, out TValue value)
        {
            if (TryFind(item, out int i))
            {
                value = dataValuePairs[i].Value;
                return true;
            }

            value = default;
            return false;
        }
    }
}
