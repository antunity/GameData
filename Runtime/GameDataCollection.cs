using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    /// <summary>
    /// The shared core of the inspector-friendly game data collections: a serialized list of entries, each holding game data,
    /// with a lookup by the data's index. Lookups are generic on the key type, so index keys are never boxed.
    /// </summary>
    /// <remarks>
    /// Null entries and duplicate indices are skipped (the first entry wins) but left in the serialized list,
    /// which the inspector may be in the middle of editing.
    /// </remarks>
    /// <typeparam name="TEntry">the type of the serialized entries</typeparam>
    /// <typeparam name="TGameData">the type of the game data held by each entry</typeparam>
    [Serializable]
    public abstract class GameDataCollection<TEntry, TGameData> : IEnumerable<TEntry>, ISerializationCallbackReceiver where TGameData : IGameDataBase
    {
        #region IEnumerable

        /// <summary>Enumerates the entries reachable by index, in list order, without allocating.</summary>
        /// <exception cref="InvalidOperationException">thrown on moving next after an entry was added, removed or replaced</exception>
        public Enumerator GetEnumerator() => new(this);

        IEnumerator<TEntry> IEnumerable<TEntry>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Enumerates the entries reachable by index, in list order. Like a list's enumerator, it throws if the collection's entries change
        /// during enumeration; changing a value of an entry in place is allowed. To change the entries in a loop, enumerate <see cref="Data"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<TEntry>
        {
            private readonly GameDataCollection<TEntry, TGameData> collection;

            private readonly int version;

            private int position;

            private TEntry current;

            internal Enumerator(GameDataCollection<TEntry, TGameData> collection)
            {
                collection.EnsureInitialised();

                this.collection = collection;
                version = collection.version;
                position = -1;
                current = default;
            }

            public TEntry Current => current;

            object IEnumerator.Current => current;

            public bool MoveNext()
            {
                if (collection == null)
                    return false;

                if (version != collection.version)
                    throw new InvalidOperationException($"{collection.GetType().Name.Split('`')[0]} was modified during enumeration: enumerate its Data snapshot to change it in a loop.");

                var entries = collection.Entries;
                while (++position < entries.Count)
                {
                    TGameData data = collection.DataOf(entries[position]);
                    if (!IsMissing(data) && collection.indexMap.IsAt(data, position))
                    {
                        current = entries[position];
                        return true;
                    }
                }

                current = default;
                return false;
            }

            public void Reset()
            {
                position = -1;
                current = default;
            }

            public void Dispose() { }
        }

        #endregion IEnumerable

        #region ISerializationCallbackReceiver

        public void OnBeforeSerialize() { }

        /// <summary>Rebuilds the index lookup on next use: Unity (inspector edits, Undo, reloads) may deserialize into this instance.</summary>
        public void OnAfterDeserialize() => isInitialised = false;

        #endregion ISerializationCallbackReceiver

        [NonSerialized] private bool isInitialised = false;

        // Created from the first entry, which knows its own index type
        [NonSerialized] private IndexMap indexMap;

        // Changed whenever an entry is added, removed or replaced, or the lookup is rebuilt: stops enumerators and refreshes the data snapshot
        [NonSerialized] private int version;

        [NonSerialized] private IReadOnlyList<TGameData> dataSnapshot;

        [NonSerialized] private int dataSnapshotVersion;

        /// <summary>The serialized list of entries. Declared by each collection to keep its serialized field name.</summary>
        protected abstract List<TEntry> Entries { get; }

        /// <summary>The game data held by an entry.</summary>
        protected abstract TGameData DataOf(TEntry entry);

        /// <summary>The number of entries reachable by index.</summary>
        public int Count
        {
            get
            {
                EnsureInitialised();
                return indexMap?.Count ?? 0;
            }
        }

        /// <summary>
        /// A snapshot of the game data in the collection, rebuilt only after the entries change. A snapshot already handed out is never
        /// changed, so the collection can be changed while enumerating it.
        /// </summary>
        public IReadOnlyList<TGameData> Data
        {
            get
            {
                EnsureInitialised();

                if (dataSnapshot == null || dataSnapshotVersion != version)
                {
                    var data = new List<TGameData>(Count);
                    foreach (var entry in this)
                        data.Add(DataOf(entry));

                    dataSnapshot = data.AsReadOnly();
                    dataSnapshotVersion = version;
                }

                return dataSnapshot;
            }
        }

        /// <summary>A snapshot of the unique indices in the collection.</summary>
        /// <typeparam name="TKey">the index type, or an integral type the indices convert to without loss</typeparam>
        public IReadOnlyList<TKey> GetKeys<TKey>() where TKey : struct
        {
            var keys = new List<TKey>(Count);
            foreach (var entry in this)
                keys.Add(DataOf(entry).GetIndex<TKey>());

            return keys.AsReadOnly();
        }

        /// <summary>Clears all entries from the collection.</summary>
        public void Clear()
        {
            Entries.Clear();
            indexMap = null;
            isInitialised = true;
            version++;
        }

        /// <summary>Checks whether the provided data is found in the collection.</summary>
        /// <param name="data">the game data</param>
        /// <returns>true if an entry with the same index is found</returns>
        public bool ContainsData(TGameData data) => TryFind(data, out _);

        /// <summary>Checks if a specific index is found in the collection.</summary>
        /// <param name="index">the index</param>
        /// <returns>true if the index is found</returns>
        public bool ContainsIndex<TKey>(TKey index) where TKey : struct => TryGetPosition(index, out _);

        /// <summary>Attempts to get game data by the specified index.</summary>
        /// <param name="index">the index</param>
        /// <param name="data">the returned data</param>
        /// <returns>true if the data is found</returns>
        public bool TryGetData<TKey>(TKey index, out TGameData data) where TKey : struct
        {
            if (TryGetPosition(index, out int i))
            {
                data = DataOf(Entries[i]);
                return true;
            }

            data = default;
            return false;
        }

        /// <summary>Removes the entry associated with the specified index.</summary>
        /// <param name="index">the index</param>
        /// <returns>true if an entry was removed</returns>
        public bool Remove<TKey>(TKey index) where TKey : struct
        {
            if (!TryGetPosition(index, out int i))
                return false;

            RemoveAt(i);
            return true;
        }

        /// <summary>Removes the entry with the same index as the specified game data.</summary>
        /// <param name="data">the game data</param>
        /// <returns>true if an entry was removed</returns>
        public bool Remove(TGameData data)
        {
            if (!TryFind(data, out int i))
                return false;

            RemoveAt(i);
            return true;
        }

        protected bool TryGetPosition<TKey>(TKey index, out int position) where TKey : struct
        {
            EnsureInitialised();

            if (indexMap == null)
            {
                position = -1;
                return false;
            }

            return indexMap.TryGet(index, out position);
        }

        /// <summary>The position of the entry with the same index as the given data.</summary>
        protected bool TryFind(TGameData data, out int position)
        {
            EnsureInitialised();

            position = -1;
            return !IsMissing(data) && indexMap != null && indexMap.Find(data, out position);
        }

        /// <summary>Throws unless the key is the index of the data, so a keyed write cannot file data under another index.</summary>
        protected void ThrowIfIndexMismatch<TKey>(TKey index, TGameData data) where TKey : struct
        {
            EnsureInitialised();

            if (IsMissing(data))
                throw new ArgumentNullException(nameof(data));

            if (!(indexMap ?? IndexMap.For(data)).Matches(index, data))
                throw new ArgumentException($"Index mismatch: `{index}` is not the index of {data}");
        }

        /// <summary>Adds an entry unless its index is already in the collection.</summary>
        /// <returns>true if the entry was added</returns>
        protected bool TryAdd(TEntry entry)
        {
            EnsureInitialised();

            TGameData data = DataOf(entry);
            if (IsMissing(data))
                throw new ArgumentNullException(nameof(data));

            indexMap ??= IndexMap.For(data);

            if (!indexMap.TryAdd(data, Entries.Count))
                return false;

            Entries.Add(entry);
            version++;
            return true;
        }

        /// <summary>Adds an entry, or replaces the entry with the same index.</summary>
        protected void AddOrUpdate(TEntry entry)
        {
            if (TryAdd(entry))
                return;

            int i = indexMap.Find(DataOf(entry), out int position) ? position : throw new InvalidOperationException();

            // Replacing the data is a change of entries; setting a new value for the same data is not
            if (!ReferenceEquals(DataOf(Entries[i]), DataOf(entry)))
                version++;

            Entries[i] = entry;
        }

        /// <summary>Adds an entry, throwing if its index is already in the collection.</summary>
        protected void AddOrThrow(TEntry entry)
        {
            if (!TryAdd(entry))
                throw new ArgumentException($"{DataOf(entry)} is already in {GetType().Name.Split('`')[0]}: indices must be unique");
        }

        /// <summary>Replaces the entries with a copy of another collection's entries.</summary>
        protected void CopyEntriesFrom(GameDataCollection<TEntry, TGameData> source)
        {
            Entries.Clear();
            Entries.AddRange(source.Entries);
            isInitialised = false;
            EnsureInitialised();
        }

        protected void EnsureInitialised()
        {
            if (isInitialised)
                return;

            isInitialised = true;
            Validate();
        }

        private void RemoveAt(int position)
        {
            Entries.RemoveAt(position);
            Validate();
        }

        /// <summary>Rebuilds the index lookup from the serialized list.</summary>
        private void Validate()
        {
            version++;
            indexMap?.Clear();

            var entries = Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                TGameData data = DataOf(entries[i]);

                if (IsMissing(data))
                    continue;

                indexMap ??= IndexMap.For(data);

                if (!indexMap.TryAdd(data, i))
                    Debug.LogWarning($"Ignored entry {data} with a duplicate index at position {i} in {GetType().Name.Split('`')[0]}<{typeof(TGameData).Name}>");
            }
        }

        // Unity-null check: a destroyed or missing asset reference compares equal to null as UnityEngine.Object
        private static bool IsMissing(TGameData data) => data == null || (data is UnityEngine.Object unityObject && !unityObject);
    }
}
