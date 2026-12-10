# antunity.GameData

**antunity.GameData** is a Unity toolkit designed to provide an generic architecture for game data with a unique index. It bridges the gap between Unity's serialization system and high-performance dictionary-style lookups, providing an architecture for game data implementation.

## Core Philosophy
In many game architectures, data needs to be easily retrievable via unique keys (enums or integer IDs). **antunity.GameData** supports this natively by implementing relevant interfaces such as `IGameDataBase` which provides a unique index.

## Key Features

* **Inspector-Friendly Lookups**: Implements `GameDataRegistry` and `GameDataValues`, which display as lists in the Inspector but function as dictionaries at runtime.
* **Template & Definition System**: A built-in caching layer allows you to define "template" data that can be registered and retrieved efficiently.
* **ScriptableObject Integration**: Extends `ScriptableObject` through `GameDataAsset` to allow data definitions to live as project assets.
* **Safe Data Copying**: Utilizes an `ICopyable` interface to ensure that complex data structures can be cloned without reference bleeding between instances.
* **Lazy Initialization**: Automatically rebuilds internal lookup indices only when accessed, bypassing Unity's serialization depth issues and "empty list" bugs.
* **Inspector Drawers**: Registries and value maps are drawn as virtualized, reorderable lists that flag empty and duplicate entries.
  * Every `GameData<TIndex>` subclass uses the game data drawer automatically. Other types (e.g. template structs) opt in by implementing `IUseGameDataDrawer`, which only matters where Unity picks the drawer: list elements and top-level fields. Types nested inside game data are laid out by the drawer regardless.
  * Fields are stacked vertically by default; mark a type `[GameDataDrawer(GameDataLayout.Horizontal)]` to lay its fields out as columns.
  * List entries show their identifying field (index or data) beside an expand arrow; the other fields follow when expanded. Nested types are named by a plain heading and flattened, without extra indentation. Types with a property drawer of their own keep it.
  * The index of a runtime instance (`GameData<TIndex, TValue>`) is shown as a dropdown of the `GameDataAsset<TIndex, TValue>` assets, by name.

---

## Core Components

### 1. The Indexing System
At the heart of the toolkit are the interfaces and classes that define how data is identified:
* **`IGameDataBase`**: The base interface, with a typed `GetIndex<TKey>()` that reads the index without boxing (integral indices and enums convert to any integral type that can hold the value).
* **`IGameData<TIndex>`**: A generic interface for data associated with a specific struct-based index.
* **`GameData<TIndex>`**: An abstract base class implementing the standard index field.

### 2. Registries and Value Maps
The toolkit provides specialized containers to manage your data collections:
* **`GameDataCollection<TEntry, TGameData>`**: The shared core of the collections below: a serialized list with a typed index lookup.
* **`GameDataRegistry<TGameData>`**: A collection of unique data items accessible via their index. It automatically manages internal dictionary lookups and discards duplicate indices.
* **`GameDataValues<TGameData, TValue>`**: Maps a data entry to a specific value.
* **`EnumDataValues<TEnum, TValue>`**: A specialized version for quick mapping between Enums and values.

### 3. Caching and Assets
* **`GameDataCache<TIndex, TValue>`**: The game-wide source of truth for templates, registered as they are encountered and overridable (see below).
* **`GameDataCacheManager`**: Centralized control to clear or register multiple cache types.
* **`GameDataAsset<TIndex, TValue>`**: A `ScriptableObject` base class that allows you to create data assets directly in the Unity Editor with built-in validation.

---

## Implementation Example

To create a new type of game data, inherit from `GameDataAsset`:

```csharp
using antunity.GameData;

// Define an enum - alternatively you can use integer IDs
public enum ItemType { Sword, Shield }

// Define the asset
[CreateAssetMenu]
public class ItemData : GameDataAsset<ItemType, ItemStats> { }

// ItemStats must implement ICopyable to prevent reference issues
[Serializable]
public struct ItemStats : ICopyable<ItemStats> {
    public int Power;
    public ItemStats Copy() => new ItemStats { Power = this.Power };
}
```

You can then reference these in a registry within a MonoBehaviour:

```csharp
using UnityEngine;
using antunity.GameData;

public class InventoryManager : MonoBehaviour {
    [SerializeField] private GameDataRegistry<ItemData> itemRegistry;

    void Start() {
        // Access is O(1) via the internal dictionary
        // The registry self-initializes on this first call
        var sword = itemRegistry.GetData(ItemType.Sword);
    }
}
```

### Lookups

Index keys are never boxed. Lookups are generic on the key type (`ContainsIndex`, `TryGetData`, `TryGetValue`, `GetData`, `GetValue`, `Remove`, `GetKeys<TKey>()`), so any key type works: the index type itself, or an integral type that holds the value (an `int` literal can look up a `uint` index). Indexers cannot be generic, so they exist for the integral types (`registry[5]`, `values[id]`); use the generic methods for enum keys, or `EnumDataValues`, which adds `this[TEnum]` and a typed `Keys`. Every item in a collection must share one index type: the lookup takes its type from the first item.

---

## Technical Details

### Copying Logic

The `Copy()` method in `GameDataRegistry` and `GameDataValues` creates a new list instance while maintaining the indexed structure. This ensures that runtime modifications (like adding or removing items) to one registry do not affect the original source asset.

### Self-Healing Dictionary

In serialized data, when Unity reloads a scene or performs a domain reload, the internal Dictionary (used for O(1) lookups) is lost. The toolkit detects this on the next data access and automatically triggers a `Validate()` to rebuild the index from the serialized List.

Entries without game data and entries whose index duplicates an earlier entry are skipped by the lookup (the first entry wins) and reported in the inspector. They are never removed from the serialized list, so nothing is lost while you are editing it. `Count`, enumeration, `Data`, `GetKeys` and `Values` only include the entries reachable by index.

### Templates and the cache

`GameDataCache<TIndex, TValue>` is the game-wide source of truth for templates. It is filled lazily, as templates are encountered:

* `GameDataCache<TIndex, TValue>.Register(index, template)` or `asset.Register()` adds a template unless its index already has one. Registering never replaces a template.
* `GameDataCache<TIndex, TValue>.Override(index, template)` adds or replaces a template (e.g. from a mod or a script). Instances with that index see the new template immediately.

The cache holds copies, so assets are never changed through it. A template is only as independent as its `Copy()`: copy every serialized field, including the collections it holds.

Instances read their template from the cache by index:

* `new MyInstance(index)` uses the registered template and throws if nothing registered the index.
* `new MyInstance(asset)` registers the asset's template unless the index already has one, then uses the registered template (an override, if one was set).

Instances only serialize their index, so copies Unity creates without calling a constructor (e.g. `Instantiate`, inspector edits) find their template again by index. Two asset types sharing a template type must not share indices: the cache reports an index registered by two asset types. The caches are cleared when entering play mode, also when domain reload is disabled.
