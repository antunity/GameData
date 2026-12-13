# antunity.GameData

`com.antunity.gamedata`. Indexed game data, and inspector-friendly collections for it. Other antunity packages define their data on these types.

**Depends on:** nothing.

## Concepts

- **Game data** has a unique index (`uint`, an enum, or another integral type). `IGameData<TIndex>` is the contract and `GameData<TIndex, TValue>` is the runtime instance.
- **A game data asset** (`GameDataAsset<TIndex, TValue>`) is a `ScriptableObject` that serializes one data template.
- **The cache** (`GameDataCache`) holds one shared template (`GameDataDefinition`) for each index. Changes to the template reach all instances with that index. Register caches explicitly with `GameDataCacheManager`.

## Entry points

- `Runtime/GameData.cs`: `IGameDataBase`, `IGameData`, `GameData`.
- `Runtime/GameDataAsset.cs`: the asset forms.
- `Runtime/GameDataCache.cs`: the cache, its manager and the definitions.
- `Runtime/GameDataIndex.cs`: `IndexConvert` changes an index between types without boxing.
- Collections. Each is a serialized list with a lookup by index (base class: `GameDataCollection.cs`):
  - `GameDataRegistry`: data by index.
  - `GameDataValues`: data paired with a value (`DataValuePair`).
  - `EnumDataValues`: enum entries paired with a value.
- `Runtime/GameDataDrawer.cs`: attributes that set the inspector layout.

## Editor

`Editor/PropertyDrawers/`: the drawers for the collections and data types. They show virtualized, reorderable lists and show an index by the name of its asset.
