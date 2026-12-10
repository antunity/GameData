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

        public static IReadOnlyCollection<(Type index, Type value)> RegisteredCacheTypes => caches.Keys;

        /// <summary>Clears the contents of every cache, overrides included. Caches stay registered, as their static constructors only run once.</summary>
        public static void ClearAll()
        {
            foreach (var cache in caches.Values)
                cache.Clear();
        }

        // Static state survives entering play mode when domain reload is disabled: reset it as a domain reload would.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => ClearAll();
    }

    /// <summary>The cached template of one index, shared by every instance with that index so that overrides reach them all.</summary>
    internal sealed class GameDataDefinition<TIndex, TValue> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        public readonly TIndex Index;

        /// <summary>The type of the asset that registered the template, or null when it was defined in code.</summary>
        public Type SourceType { get; private set; }

        public TValue Template { get; private set; }

        public GameDataDefinition(TIndex index, TValue template, Type sourceType)
        {
            Index = index;
            Template = template.Copy();
            SourceType = sourceType;
        }

        public void Replace(TValue template) => Template = template.Copy();

        public void ClaimSource(Type sourceType) => SourceType ??= sourceType;
    }

    /// <summary>
    /// The game-wide source of truth for the templates of indexed game data. Templates are registered as they are encountered
    /// (typically by loading code, from assets) and can be overridden, e.g. by mods or scripts. Instances of
    /// <see cref="GameData{TIndex, TValue}"/> read their template from here by index, so an override reaches every instance, live.
    /// </summary>
    /// <remarks>The cache holds copies: registering an asset's template never exposes the asset to changes.</remarks>
    /// <typeparam name="TIndex">the index type</typeparam>
    /// <typeparam name="TValue">the type of the data struct</typeparam>
    public static class GameDataCache<TIndex, TValue> where TIndex : struct where TValue : struct, ICopyable<TValue>
    {
        private static readonly Dictionary<TIndex, GameDataDefinition<TIndex, TValue>> definitions = new();

        static GameDataCache() => GameDataCacheManager.RegisterCache<TIndex, TValue>();

        internal static bool TryGetDefinition(TIndex index, out GameDataDefinition<TIndex, TValue> definition) => definitions.TryGetValue(index, out definition);

        /// <summary>Whether a template is registered for the index.</summary>
        public static bool IsRegistered(TIndex index) => definitions.ContainsKey(index);

        /// <summary>Clears the cached templates, overrides included.</summary>
        public static void Clear() => definitions.Clear();

        /// <summary>Registers a template unless the index already has one. Never replaces a registered or overridden template.</summary>
        /// <param name="index">the index of the game data</param>
        /// <param name="template">the template for the game data</param>
        /// <returns>true if the template was registered, false if the index already had one</returns>
        public static bool Register(TIndex index, TValue template)
        {
            if (definitions.ContainsKey(index))
                return false;

            definitions.Add(index, new(index, template, null));
            return true;
        }

        /// <summary>Registers an asset's template unless its index already has one. Never replaces a registered or overridden template.</summary>
        /// <param name="asset">the asset providing the template</param>
        /// <returns>true if the template was registered, false if the index already had one</returns>
        public static bool Register(GameDataAsset<TIndex, TValue> asset)
        {
            bool registered = !definitions.ContainsKey(asset.Index);
            RegisterAsset(asset);
            return registered;
        }

        /// <summary>Sets the template of an index, adding it or replacing the current one. Instances with that index see the new template immediately.</summary>
        /// <param name="index">the index of the game data</param>
        /// <param name="template">the template for the game data</param>
        public static void Override(TIndex index, TValue template)
        {
            if (definitions.TryGetValue(index, out var definition))
                definition.Replace(template);
            else
                definitions.Add(index, new(index, template, null));
        }

        /// <summary>Attempts to get the template registered for an index.</summary>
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

        /// <summary>Registers an asset's template unless its index already has one, reporting indices claimed by two asset types.</summary>
        internal static GameDataDefinition<TIndex, TValue> RegisterAsset(GameDataAsset<TIndex, TValue> asset)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            Type sourceType = asset.GetType();

            if (!definitions.TryGetValue(asset.Index, out var definition))
            {
                definition = new(asset.Index, asset.Template, sourceType);
                definitions.Add(asset.Index, definition);
            }
            else if (definition.SourceType != null && definition.SourceType != sourceType)
                Debug.LogError($"Index [{asset.Index}] of `{sourceType.Name}` ({asset.name}) is already registered by `{definition.SourceType.Name}`: both share the {typeof(TValue).Name} template cache, so their indices must not overlap.", asset);
            else
                definition.ClaimSource(sourceType);

            return definition;
        }
    }
}
