using System;
using System.Collections;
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
    public class GameDataValues<TGameData, TValue> : IEnumerable<DataValuePair<TGameData, TValue>>, ICopyable<GameDataValues<TGameData, TValue>>, ISerializationCallbackReceiver where TGameData : IGameDataBase
    {
        #region IEnumerable

        public IEnumerator<DataValuePair<TGameData, TValue>> GetEnumerator()
        {
            return IndexedPairs().GetEnumerator();
        }
        
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion IEnumerable

        #region ICopyable

        public GameDataValues<TGameData, TValue> Copy()
        {
            var copy = new GameDataValues<TGameData, TValue>();
            copy.dataValuePairs = new List<DataValuePair<TGameData, TValue>>(dataValuePairs);
            copy.EnsureInitialised();
            return copy;
        }

        #endregion ICopyable

        #region ISerializationCallbackReceiver

        public void OnBeforeSerialize() { }

        /// <summary>Rebuilds the index lookup on next use: Unity (inspector edits, Undo, reloads) may deserialize into this instance.</summary>
        public void OnAfterDeserialize() => isInitialised = false;

        #endregion ISerializationCallbackReceiver

        [NonSerialized] private bool isInitialised = false;

        [SerializeField] protected List<DataValuePair<TGameData, TValue>> dataValuePairs = new();

        protected readonly Dictionary<object, int> itemsIndex = new();

        /// <summary>Can be used to get or set values in the list by index.</summary>
        /// <param name="index">the index</param>
        /// <returns>the associated value</returns>
        /// <exception cref="Exception">thrown if the index is of invalid type or when the index is not found in the registry</exception>
        public TValue this[object index]
        {
            get
            {
                if (!TryGetPosition(index, out int i))
                    throw new Exception($"Index `{index}` not found in list `{typeof(TGameData)}`");

                return dataValuePairs[i].Value;
            }
            set
            {
                if (!TryGetPosition(index, out int i))
                    throw new Exception($"Index `{index}` not found in list `{typeof(TGameData)}`");

                dataValuePairs[i] = new DataValuePair<TGameData, TValue>(dataValuePairs[i].Data, value);
            }
        }

        /// <summary>Can be used to get or set values in the list. Setting adds the entry if it is not found.</summary>
        /// <param name="asset">the game data</param>
        /// <returns>the associated value</returns>
        public TValue this[TGameData asset]
        {
            get => this[asset.GetIndex()];
            set => AddOrUpdate(asset, value);
        }

        /// <summary>The number of items in the list.</summary>
        public int Count
        {
            get
            {
                EnsureInitialised();
                return itemsIndex.Count;
            }
        }

        /// <summary>A list of game data in the list.</summary>
        public IReadOnlyList<TGameData> Data => IndexedPairs().ConvertAll(item => item.Data).AsReadOnly();

        /// <summary>A list of the unique keys in the list.</summary>
        public IReadOnlyList<object> Keys => IndexedPairs().ConvertAll(item => item.Data.GetIndex()).AsReadOnly();

        /// <summary>A list of the values in the list.</summary>
        public IReadOnlyList<TValue> Values => IndexedPairs().ConvertAll(item => item.Value).AsReadOnly();

        /// <summary>Adds an entry to the list.</summary>
        /// <param name="item">the game data</param>
        /// <param name="value">the value associated with the game data</param>
        /// <exception cref="Exception">thrown when a duplicate index is found in the list</exception>
        public void Add(TGameData item, TValue value)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var pair = new DataValuePair<TGameData, TValue>(item, value);
            if (!TryAdd(pair))
                throw new Exception($"Index `{item.GetIndex()}` already exists in list `{typeof(TGameData)}`");
        }

        /// <summary>Clears all entries from the list.</summary>
        public void Clear()
        {
            dataValuePairs.Clear();
            itemsIndex.Clear();
        }

        /// <summary>Checks whether the provided data is found in the list.</summary>
        /// <param name="data">the game data</param>
        /// <returns>true if the data is found</returns>
        public bool ContainsData(TGameData data) => data != null && ContainsIndex(data.GetIndex());

        /// <summary>Checks if a specific index key is found in the list.</summary>
        /// <param name="index">the index</param>
        /// <returns>true if the index is found</returns>
        public bool ContainsIndex(object index) => TryGetPosition(index, out _);

        /// <summary>Attempts to get game data by the specified index.</summary>
        /// <param name="index">the index</param>
        /// <param name="data">the returned data</param>
        /// <returns>true of the data is found</returns>
        public bool TryGetData(object index, out TGameData data)
        {
            if (TryGetPosition(index, out int i))
            {
                data = dataValuePairs[i].Data;
                return true;
            }

            data = default;
            return false;
        }

        /// <summary>Attempts to get a value by the specified index.</summary>
        /// <param name="index">the index</param>
        /// <param name="value">the returned value</param>
        /// <returns>true if the index was found</returns>
        public bool TryGetValue(object index, out TValue value)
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
            if (item != null)
                return TryGetValue(item.GetIndex(), out value);

            value = default;
            return false;
        }

        /// <summary>Removes the value entry associated with the specified index.</summary>
        /// <param name="index">the index</param>
        public void Remove(object index)
        {
            if (!TryGetPosition(index, out int i))
                return;

            dataValuePairs.RemoveAt(i);
            Validate();
        }

        /// <summary>Removes the value entry associated with the specified game data.</summary>
        /// <param name="item">the game data</param>
        public void Remove(TGameData item)
        {
            if (item != null)
                Remove(item.GetIndex());
        }

        protected void AddOrUpdate(TGameData data, TValue value)
        {
            var pair = new DataValuePair<TGameData, TValue>(data, value);
            if (!TryAdd(pair))
                dataValuePairs[itemsIndex[data.GetIndex()]] = pair;
        }

        private bool TryGetPosition(object index, out int position)
        {
            EnsureInitialised();

            if (index is TGameData)
                throw new Exception($"Use {nameof(ContainsData)} to check for data items in list `{typeof(TGameData)}`");

            position = -1;
            return index != null && itemsIndex.TryGetValue(index, out position);
        }

        private bool TryAdd(DataValuePair<TGameData, TValue> pair)
        {
            EnsureInitialised();

            object index = pair.Data.GetIndex();

            if (itemsIndex.ContainsKey(index))
                return false;

            dataValuePairs.Add(pair);
            itemsIndex.Add(index, dataValuePairs.Count - 1);

            return true;
        }

        protected void EnsureInitialised()
        {
            if (isInitialised)
                return;

            isInitialised = true;
            Validate();
        }

        /// <summary>A snapshot of the pairs that are reachable by index, in list order (skips pairs without data and duplicate indices).</summary>
        private List<DataValuePair<TGameData, TValue>> IndexedPairs()
        {
            EnsureInitialised();

            var result = new List<DataValuePair<TGameData, TValue>>(itemsIndex.Count);
            for (int i = 0; i < dataValuePairs.Count; i++)
            {
                object index = GetIndexAt(i);
                if (index != null && itemsIndex.TryGetValue(index, out int indexed) && indexed == i)
                    result.Add(dataValuePairs[i]);
            }

            return result;
        }

        private object GetIndexAt(int i)
        {
            var data = dataValuePairs[i].Data;

            // Unity-null check: a destroyed or missing asset reference compares equal to null as UnityEngine.Object
            if (data == null || (data is UnityEngine.Object unityObject && !unityObject))
                return null;

            return data.GetIndex();
        }

        /// <summary>
        /// Rebuilds the index lookup from the serialized list. Pairs without data and duplicate indices are skipped (the first entry wins)
        /// but left in the list: the list is serialized data that the inspector may be in the middle of editing.
        /// </summary>
        private void Validate()
        {
            itemsIndex.Clear();

            for (int i = 0; i < dataValuePairs.Count; i++)
            {
                object index = GetIndexAt(i);

                if (index == null)
                    continue;

                if (!itemsIndex.TryAdd(index, i))
                    Debug.LogWarning($"Ignored entry with duplicate index [{index}] at position {i} in {nameof(GameDataValues<TGameData, TValue>)}<{typeof(TGameData).Name}, {typeof(TValue).Name}>");
            }
        }
    }
}