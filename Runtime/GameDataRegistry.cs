using System;
using System.Collections;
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
    public class GameDataRegistry<TGameData> : IEnumerable<TGameData>, ICopyable<GameDataRegistry<TGameData>>, ISerializationCallbackReceiver where TGameData : class, IGameDataBase
    {
        #region IEnumerable

        public IEnumerator<TGameData> GetEnumerator()
        {
            return IndexedItems().GetEnumerator();
        }
        
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion IEnumerable

        #region ICopyable

        public GameDataRegistry<TGameData> Copy()
        {
            var copy = new GameDataRegistry<TGameData>();
            copy.items = new List<TGameData>(items);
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

        [SerializeField] private List<TGameData> items = new();

        private readonly Dictionary<object, int> itemsIndex = new();

        /// <summary>Can be used to get or set game data in the registry.</summary>
        /// <param name="index">the index</param>
        /// <returns>the game data</returns>
        /// <exception cref="Exception">thrown if the index is of invalid type or when the index is not found in the registry</exception>
        public TGameData this[object index]
        {
            get
            {
                if (!TryGetData(index, out TGameData data))
                    throw new Exception($"Index `{index}` not found in list `{typeof(TGameData)}`");

                return data;
            }
            set
            {
                ThrowIfDataUsedAsIndex(index);

                if (value == null)
                    throw new ArgumentNullException(nameof(value));

                if (!Equals(index, value.GetIndex()))
                    throw new Exception($"Index mismatch: {index} != {value.GetIndex()}");

                AddOrUpdate(value);
            }
        }

        /// <summary>The number of items in the registry.</summary>
        public int Count
        {
            get
            {
                EnsureInitialised();
                return itemsIndex.Count;
            }
        }

        /// <summary>A list of game data in the registry.</summary>
        public IReadOnlyList<TGameData> Data => IndexedItems().AsReadOnly();

        /// <summary>A list of the unique keys in the registry.</summary>
        public IReadOnlyList<object> Keys => IndexedItems().ConvertAll(item => item.GetIndex()).AsReadOnly();

        /// <summary>Adds a game data entry to the registry.</summary>
        /// <param name="data">the game data</param>
        /// <exception cref="Exception">thrown when data with a duplicate index key is found</exception>
        public void Add(TGameData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            if (!TryAdd(data))
                throw new Exception($"Index `{data.GetIndex()}` already exists in list `{typeof(TGameData)}`");
        }

        /// <summary>Clears all items from the registry.</summary>
        public void Clear()
        {
            itemsIndex.Clear();
            items.Clear();
        }

        /// <summary>Checks whether the provided data is found in the registry.</summary>
        /// <param name="data">the game data</param>
        /// <returns>true if the data is found</returns>
        public bool ContainsData(TGameData data) => data != null && ContainsIndex(data.GetIndex());

        /// <summary>Checks if a specific index key is found in the registry.</summary>
        /// <param name="index">the index</param>
        /// <returns>true if the index is found</returns>
        public bool ContainsIndex(object index)
        {
            EnsureInitialised();

            if (index == null)
                return false;

            ThrowIfDataUsedAsIndex(index);

            return itemsIndex.ContainsKey(index);
        }

        /// <summary>Attempts to get game data by the specified index.</summary>
        /// <param name="index">the index</param>
        /// <param name="data">the returned data</param>
        /// <returns>true of the data is found</returns>
        /// <exception cref="Exception">thrown when an index of invalid type is used</exception>
        public bool TryGetData(object index, out TGameData data)
        {
            EnsureInitialised();
            ThrowIfDataUsedAsIndex(index);

            if (index != null && itemsIndex.TryGetValue(index, out int i))
            {
                data = items[i];
                return true;
            }

            data = default;
            return false;
        }

        /// <summary>Removes game data associated with a specific index.</summary>
        /// <param name="index">the index</param>
        /// <exception cref="Exception">thrown if the index is of type IGameDataBase</exception>
        public void Remove(object index)
        {
            if (!ContainsIndex(index))
            {
                Debug.LogWarning($"Index `{index}` not found in list `{typeof(TGameData)}`");
                return;
            }

            items.RemoveAt(itemsIndex[index]);
            Validate();
        }

        protected void EnsureInitialised()
        {
            if (isInitialised)
                return;

            isInitialised = true;
            Validate();
        }

        /// <summary>A snapshot of the entries that are reachable by index, in list order (skips null and duplicate entries).</summary>
        private List<TGameData> IndexedItems()
        {
            EnsureInitialised();

            var result = new List<TGameData>(itemsIndex.Count);
            for (int i = 0; i < items.Count; i++)
            {
                object index = GetIndexAt(i);
                if (index != null && itemsIndex.TryGetValue(index, out int indexed) && indexed == i)
                    result.Add(items[i]);
            }

            return result;
        }

        private object GetIndexAt(int i)
        {
            var data = items[i];

            // Unity-null check: a destroyed or missing asset reference compares equal to null as UnityEngine.Object
            if (data == null || (data is UnityEngine.Object unityObject && !unityObject))
                return null;

            return data.GetIndex();
        }

        private static void ThrowIfDataUsedAsIndex(object index)
        {
            if (index is IGameDataBase)
                throw new Exception($"`{nameof(IGameDataBase)}` cannot be used as an index. Use '{nameof(IGameDataBase.GetIndex)}' to perform a lookup in the registry of type `{typeof(TGameData)}`");
        }

        private void AddOrUpdate(TGameData data)
        {
            if (!TryAdd(data))
                items[itemsIndex[data.GetIndex()]] = data;
        }

        private bool TryAdd(TGameData data)
        {
            EnsureInitialised();

            object index = data.GetIndex();

            if (itemsIndex.ContainsKey(index))
                return false;

            items.Add(data);
            itemsIndex.Add(index, items.Count - 1);

            return true;
        }

        /// <summary>
        /// Rebuilds the index lookup from the serialized list. Null entries and duplicate indices are skipped (the first entry wins)
        /// but left in the list: the list is serialized data that the inspector may be in the middle of editing.
        /// </summary>
        private void Validate()
        {
            itemsIndex.Clear();

            for (int i = 0; i < items.Count; i++)
            {
                object index = GetIndexAt(i);

                if (index == null)
                    continue;

                if (!itemsIndex.TryAdd(index, i))
                    Debug.LogWarning($"Ignored item with duplicate index [{index}] at position {i} in {nameof(GameDataRegistry<TGameData>)}<{typeof(TGameData).Name}>");
            }
        }
    }
}