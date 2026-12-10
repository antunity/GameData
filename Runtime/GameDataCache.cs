using System;
using System.Collections.Generic;
using UnityEngine;

namespace antunity.GameData
{
    // Internal helper interface
    internal interface IGameDataCache
    {
        void Clear();
    }

    // Helper class to implement the interface and call the static cache
    internal sealed class GameDataCacheWrapper<TIndex, TValue> : IGameDataCache where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        // The implementation simply calls the static methods
        public void Clear() => GameDataCache<TIndex, TValue>.Clear();
    }

    public static class GameDataCacheManager
    {
        // Dictionary to hold ALL registered manager instances (one per TIndex/TValue combo)
        private static readonly Dictionary<(Type index, Type value), IGameDataCache> caches = new();

        /// <summary>
        /// Registers a specific type combination (TIndex/TValue) with the manager.
        /// Called once per cache type by its static constructor.
        /// </summary>
        internal static void RegisterCache<TIndex, TValue>() where TIndex : struct where TValue : struct, ICopyable<TValue>
        {
            (Type index, Type value) key = (typeof(TIndex), typeof(TValue));

            if (!caches.ContainsKey(key))
                caches.Add(key, new GameDataCacheWrapper<TIndex, TValue>());
        }

        public static bool Enabled { get; set; } = true;

        public static IReadOnlyCollection<(Type index, Type value)> RegisteredCacheTypes => caches.Keys;

        /// <summary>Clears the contents of every cache. Caches stay registered, as their static constructors only run once.</summary>
        public static void ClearAll()
        {
            foreach (var cache in caches.Values)
                cache.Clear();
        }

        // Static state survives entering play mode when domain reload is disabled: reset it as a domain reload would.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            ClearAll();
            Enabled = true;
        }
    }

    internal class GameDataDefinition<TIndex, TValue> : GameData<TIndex> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        protected TValue template = default;

        public TValue Template
        {
            get => template;
            set => template = value;
        }

        public GameDataDefinition(TIndex index, TValue template) : base(index) => this.template = template.Copy();
    }

    /// <summary>A runtime cache of instantiated game data. Designed as the game-wide source for indexed game data templates.</summary>
    /// <typeparam name="TIndex">the index type</typeparam>
    /// <typeparam name="TValue">the type of the data struct</typeparam>
    public static class GameDataCache<TIndex, TValue> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        private static readonly Dictionary<TIndex, GameDataDefinition<TIndex, TValue>> definitions = new();

        static GameDataCache() => GameDataCacheManager.RegisterCache<TIndex, TValue>();

        internal static bool TryGetDefinition(TIndex index, out GameDataDefinition<TIndex, TValue> definition) => definitions.TryGetValue(index, out definition);

        /// <summary>Clears the cached game data.</summary>
        public static void Clear() => definitions.Clear();

        /// <summary>Registers a game data template to the cache. Re-registering an index replaces its template for all instances sharing it.</summary>
        /// <param name="index">the index of the game data</param>
        /// <param name="template">the template for the game data</param>
        public static void RegisterTemplate(TIndex index, TValue template)
        {
            if (definitions.TryGetValue(index, out var definition))
                definition.Template = template.Copy();
            else
                definitions.Add(index, new(index, template));
        }

        /// <summary>Attempts to get a game data template with the provided index.</summary>
        /// <param name="index">the index of the game data</param>
        /// <param name="template">the game data template</param>
        /// <returns>true if the template was found in the cache, false if it was not.</returns>
        public static bool TryGetTemplate(TIndex index, out TValue template)
        {
            if (definitions.TryGetValue(index, out var definition))
            {
                template = definition.Template;
                return true;
            }

            template = default;
            return false;
        }
    }
}
