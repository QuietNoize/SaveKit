# SaveKit for Unity
<img src="logo.png" width="256">

![Unity](https://img.shields.io/badge/Unity-6%2B-222222?logo=unity)
[![UPM](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FQuietNoize%2FSaveKit%2Fmain%2Fcom.quietnoize.savekit%2Fpackage.json&query=%24.version&label=UPM&logo=unity&color=222222)](https://github.com/QuietNoize/SaveKit/tree/main/com.quietnoize.savekit)
[![License: MPL-2.0](https://img.shields.io/badge/License-MPL--2.0-yellow.svg)](LICENSE)
[![OpenUPM](https://img.shields.io/badge/OpenUPM-5B9BD5?logo=unity&logoColor=white)](https://openupm.com/packages/com.quietnoize.savekit/)
[![Donate](https://img.shields.io/badge/%F0%9F%92%B8_Buy_me_a_Coffee-42AAFF)](https://dalink.to/quietnoize812)

> A save system for Unity that stores the state of your scenes: which objects exist, which were destroyed, their active/enabled states, and the values of the components you choose. Everything is configured in the Inspector, with no save-data classes to write.

- Scene state is saved and restored automatically on scene transitions
- Per-component, per-field selection of what gets saved (including multiple components of the same type and components on child objects)
- Saves references to assets (`ScriptableObject`, prefabs, materials, etc.) via `AssetRefRegistry`, as well as scene `GameObject` and `Component` references
- Destroyed and runtime-spawned objects are tracked without requiring `Assets/Resources`
- Per-component `On Pre Load` / `On Post Load` UnityEvents and script callbacks, with configurable `Batched` or `PerComponent` callback order
- Custom serializer definitions for components that need special handling
- Async API with progress callbacks, optional GZip compression, custom save metadata, save timestamps, save browsing, and version/identifier checks

## Table of Contents

- [Installation](#installation)
- [Setup](#setup)
  - [Child objects](#child-objects)
  - [Objects spawned at runtime & Asset Reference Registry](#objects-spawned-at-runtime--asset-reference-registry)
  - [Saving object and component references](#saving-object-and-component-references)
- [Usage](#usage)
  - [Save / load a game file](#save--load-a-game-file)
  - [Compression](#compression)
  - [Progress callback](#progress-callback)
  - [Save metadata & listing saves](#save-metadata--listing-saves)
  - [Reading saves from another game](#reading-saves-from-another-game)
  - [Deleting saves](#deleting-saves)
  - [Version & game identifier validation](#version--game-identifier-validation)
  - [Error handling](#error-handling)
  - [Scene transitions](#scene-transitions)
  - [Events](#events)
  - [Load hooks](#load-hooks)
  - [Looking up objects by ID](#looking-up-objects-by-id)
- [Custom serialization](#custom-serialization)
- [Notes](#notes)
- [Samples](#samples)
- [Tests](#tests)

## Installation

**Package Manager → `+` → Add package from git URL:**

```
https://github.com/QuietNoize/SaveKit.git?path=/com.quietnoize.savekit
```

Or add to `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.quietnoize.savekit": "https://github.com/QuietNoize/SaveKit.git?path=/com.quietnoize.savekit"
  }
}
```

> **Requirements:** Unity 6 (6000.0+). Zero external dependencies (uses a built-in reflection-based JSON serializer).

## Setup

For every object whose state you want to save:

1. Add **SaveKit → GameObject Save Handler**.
2. Under **General Settings**, add an **Identifier** (click **+** next to *Identifier*, or add the component manually):
   - **Guid Identifier**: globally unique, the default choice for scene objects.
   - **String Identifier**: based on the object name (`Chest`, `Chest (1)`, …).
3. *(Optional)* Set **Load Order**. Objects are processed in ascending order, so lower values go first.
4. *(Optional)* Set **Load Callback Mode** to control how `OnPreLoad` and `OnPostLoad` callbacks run during restoration:
   - **Batched** *(default)*: calls `OnPreLoad` on all components, applies all snapshots, then calls `OnPostLoad` on all components.
   - **PerComponent**: calls `OnPreLoad`, applies the snapshot, and calls `OnPostLoad` for each component individually in order.
5. Under **Components to Save**, click **+ Track Component** and tick the members you want to persist (use the search bar or **All** / **None** buttons to filter and toggle fields).
   - `Transform` is supported out of the box, and any `MonoBehaviour` works automatically.
   - Multiple components of the same type on a single `GameObject` are supported and tracked by local number (`#0`, `#1`, …).
   - `GameObject.activeSelf` and component `enabled` state (`Behaviour`, `Renderer`, `Collider`) are saved and restored automatically.

### Child objects

Nested `GameObjectSaveHandler` components on child objects are ignored. Track child components on the parent `GameObjectSaveHandler` instead:

- The parent's `IdentifierBase` (`GuidIdentifier` / `StringIdentifier`) automatically maintains unique 1-based IDs for all child objects in its hierarchy (viewable under **Child Identifiers** in the identifier Inspector; click any entry to ping the child in the Hierarchy).
- Adding a child object's component via **+ Track Component → Children** links it to that child's ID and displays an **Owner** field on the component card (click it to ping the child in the Hierarchy).

### Objects spawned at runtime & Asset Reference Registry

To recreate an object after loading (or after it was spawned in another scene), assign its **Prefab** under **Prefab Settings** on `GameObjectSaveHandler`. Prefabs can live anywhere in `Assets/` and no longer need to be placed in `Assets/Resources`.

SaveKit automatically maintains an **`AssetRefRegistry`** asset at `Assets/Preloaded Assets/SaveKit/AssetRefRegistry.asset` and adds it to **Player Settings → Preloaded Assets**:

- In the `AssetRefRegistry` Inspector, choose which asset categories (`Serialized Asset Types`, defaulting to `Prefabs` and `ScriptableObjects`) should be indexed for asset reference serialization.
- Use the **Rebuild** button in the `AssetRefRegistry` Inspector (or **Tools → SaveKit → Rebuild Asset Registry**) to force a full rescan at any time.

For singleton prefabs (such as a **Player**), enable **`Unique Instance`** on the **`Guid Identifier`** so all spawned instances share the same persistent ID across scenes and reloads.

### Saving object and component references

Fields (and arrays/`List<T>` collections) referencing `UnityEngine.Object` are resolved automatically:

- **Assets** (`ScriptableObject` and any types enabled in `AssetRefRegistry`) are saved by their `AssetRefRegistry` key.
- **Scene `GameObject` and `Component` references** are saved by the target's `IdentifierBase` ID (or a parent's `IdentifierBase` ID + child ID for child objects) and component index. Make sure any referenced scene object has an `IdentifierBase` attached, or is a child of an object with `IdentifierBase`.

## Usage

Most operations are `async` and return `Task` (or `Task<SaveInfo[]>`). Only one operation can run at a time. Starting another while one is in progress throws `InvalidOperationException`, so check `SaveManager.IsBusy` or `SceneLoader.IsBusy` first.

### Save / load a game file

```csharp
using QuietNoize.SaveKit;
using System.IO;
using UnityEngine;

public class SaveMenu : MonoBehaviour
{
    string Path => System.IO.Path.Combine(Application.persistentDataPath, "slot1.json");

    public async void Save()
    {
        await SaveManager.SaveGameToFileAsync(Path);
    }

    public async void Load()
    {
        await SaveManager.LoadGameFromFileAsync(Path);
    }
}
```

Loading restores the saved set of active scenes, then applies the saved state to every tracked object.

### Compression

Pass `compress: true` to write GZip-compressed save files:

```csharp
await SaveManager.SaveGameToFileAsync(path, compress: true);
await SaveManager.SaveGameToFileAsync(path, p => progressBar.value = p, compress: true);
```

`LoadGameFromFileAsync` detects GZip-compressed and plain JSON files automatically, so existing uncompressed saves continue to load without changes.

### Progress callback

```csharp
await SaveManager.SaveGameToFileAsync(path, p => progressBar.value = p);
await SaveManager.LoadGameFromFileAsync(path, p => progressBar.value = p);
```

`p` goes from `0` to `1`.

### Save metadata & listing saves

You can attach custom `[Serializable]` metadata (such as a chapter name, playtime, or timestamp) when saving, list all valid saves in a folder as lightweight `SaveInfo` structs, and load directly from a `SaveInfo`:

```csharp
using QuietNoize.SaveKit;
using System;
using UnityEngine;

[Serializable]
public class SaveMetadata
{
    public string Chapter;
    public float PlaytimeSeconds;
}

// Save with metadata (overloads also accept progressHandler and/or compress)
var metadata = new SaveMetadata { Chapter = "Chapter 1", PlaytimeSeconds = 3600f };
await SaveManager.SaveGameToFileAsync(path, metadata);
await SaveManager.SaveGameToFileAsync(path, p => progressBar.value = p, compress: true, metadata);

// Read a single save's metadata without loading the game
SaveInfo single = await SaveManager.GetSaveFromPathAsync(path);
// Or synchronously:
// SaveInfo single = SaveManager.GetSaveFromPath(path);

// List all valid saves in a directory (async with optional progress, or synchronous)
SaveInfo[] saves = await SaveManager.GetAllSavesFromDirectoryAsync(saveDirectory, p => progressBar.value = p);
// Or synchronously:
// SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(saveDirectory);

foreach (SaveInfo save in saves)
{
    Debug.Log($"{save.SaveTitle} ({save.GameName} {save.GameVersion}, {save.SavedAt:g}) — {save.FilePath}");

    if (save.TryGetMetadata(out SaveMetadata meta))
        Debug.Log($"Chapter: {meta.Chapter}, Playtime: {meta.PlaytimeSeconds}s");
}

// Load directly from a SaveInfo
await SaveManager.LoadGameAsync(saves[0]);
await SaveManager.LoadGameAsync(saves[0], p => progressBar.value = p, ignoreVersionMismatch: false);
```

`SaveInfo` exposes `SaveTitle` (the save file name without extension), `GameIdentifier`, `GameDeveloper`, `GameName`, `GameVersion`, `SavedAt` (local `DateTimeOffset` when the save was created), `Metadata`, `FilePath`, `GetMetadata<T>()`, and `TryGetMetadata<T>(out T metadata)`. Both `GetAllSavesFromDirectory` and `GetAllSavesFromDirectoryAsync` detect plain and GZip-compressed files automatically while skipping `.tmp`, `.bak`, unreadable files, and saves from other games. `GetSaveFromPath` and `GetSaveFromPathAsync` raise `OnOperationStarted` and `OnOperationCompleted` with `SaveOperation.GetSaveFromPath`.

### Reading saves from another game

To inspect saves written by another game (for example, to import a character or choices from a previous title in a series):

```csharp
// Read a single save from another game (optionally filter by its GameIdentityAsset identifier)
SaveInfo imported = SaveManager.GetOtherGameSaveFromPath(otherSavePath);
SaveInfo importedAsync = await SaveManager.GetOtherGameSaveFromPathAsync(otherSavePath, expectedGameId);

// List all readable saves from another game's directory
SaveInfo[] otherSaves = SaveManager.GetAllSavesFromOtherGameDirectory(otherSaveDir);
SaveInfo[] otherSavesAsync = await SaveManager.GetAllSavesFromOtherGameDirectoryAsync(
    otherSaveDir,
    gameIdentifier: "",
    p => progressBar.value = p
);
```

- Pass a `gameIdentifier` (the **Identifier** shown on that game's `GameIdentityAsset`) to restrict results to that specific game, or leave it empty (`""`) to read saves from any game.
- Custom metadata is restored by namespace and class name, so the assembly does not have to match and missing fields are ignored. If no matching type exists in the current game, a warning is logged and `SaveInfo.Metadata` is `null`, while the rest of `SaveInfo` is still returned.
- Results cannot be passed to `LoadGameAsync(SaveInfo)`, which only loads saves of the current game. These methods raise `OnOperationStarted` and `OnOperationCompleted` with `SaveOperation.GetOtherGameSaveFromPath` or `SaveOperation.GetAllSavesFromOtherGameDirectory`.

### Deleting saves

You can delete a save file (along with its `.bak` and `.tmp` files) either by file path or by passing a `SaveInfo` struct:

```csharp
// Synchronous
SaveManager.DeleteSaveFromPath(path);
SaveManager.DeleteSave(saveInfo);

// Asynchronous
await SaveManager.DeleteSaveFromPathAsync(path);
await SaveManager.DeleteSaveAsync(saveInfo);
```

### Version & game identifier validation

SaveKit automatically creates a **`GameIdentityAsset`** at `Assets/Preloaded Assets/SaveKit/GameIdentityAsset.asset` and adds it to **Player Settings → Preloaded Assets**. It stores a persistent GUID (`SaveInfo.GameIdentifier`) alongside `Application.companyName` (`SaveInfo.GameDeveloper`), `Application.productName` (`SaveInfo.GameName`), and `Application.version` (`SaveInfo.GameVersion`). Because the identifier is stored in `GameIdentityAsset` rather than derived from player settings, saves remain compatible across platforms and survive renames of **Company Name** or **Product Name**.

On load (`LoadGameFromFileAsync` or `LoadGameAsync`):
- If the saved game identifier does not match the current game's identifier, loading throws `InvalidOperationException` (and `GetAllSavesFromDirectory` skips saves from other games).
- If `Application.version` differs, `SaveManager.OnVersionMismatch` is invoked with `(savedVersion, currentVersion)` and loading throws `InvalidOperationException`, unless `ignoreVersionMismatch: true` is passed:

```csharp
// Force-load a save from another version (e.g. after user confirmation)
await SaveManager.LoadGameFromFileAsync(path, ignoreVersionMismatch: true);
await SaveManager.LoadGameFromFileAsync(path, p => progressBar.value = p, ignoreVersionMismatch: true);
await SaveManager.LoadGameAsync(saveInfo, ignoreVersionMismatch: true);
```

### Error handling

```csharp
try
{
    await SaveManager.LoadGameFromFileAsync(path);
}
catch (System.Exception e)
{
    Debug.LogError($"Load failed: {e.Message}");
}
```

If some objects fail to serialize or deserialize, the error is an `AggregateException` that contains each individual failure.

### Scene transitions

Use `SceneLoader` instead of `SceneManager` so scene state is kept between transitions. Leaving a scene saves its state, and entering it restores it.

```csharp
// Replace the current scene(s)
await SceneLoader.LoadSceneAsync("Level2");
await SceneLoader.LoadSceneAsync("Level2", p => loadingBar.value = p);

// Replace the current scene(s) with a main scene and optional additive scenes
await SceneLoader.LoadSceneGroupAsync("Level2", "Interior", "Props");
await SceneLoader.LoadSceneGroupAsync("Level2", p => loadingBar.value = p, "Interior", "Props");

// Load additively; optionally make it the active scene
await SceneLoader.LoadSceneAdditiveAsync("Interior", setActive: true);
await SceneLoader.LoadSceneAdditiveAsync("Interior", setActive: true, p => loadingBar.value = p);

// Save the scene's state and unload it
await SceneLoader.UnloadSceneAdditiveAsync("Interior");
await SceneLoader.UnloadSceneAdditiveAsync("Interior", p => loadingBar.value = p);
```

`LoadSceneAdditiveAsync` skips with a warning if the scene is already loaded, and `UnloadSceneAdditiveAsync` skips with a warning if the scene isn't loaded or is the last loaded scene.

Objects in `DontDestroyOnLoad` are saved and restored as well.

### Events

Both `SaveManager` and `SceneLoader` expose unified static lifecycle events to react to operations globally (for example, showing a loading screen or pausing input).

**`SaveManager`**:
- `OnOperationStarted` (`Action<SaveOperation>`)
- `OnOperationCompleted` (`Action<SaveOperation, Exception>` — `exception` is `null` on success)
- `OnVersionMismatch` (`Action<string, string>` — saved version, current `Application.version`)

`SaveOperation` values: `Save`, `Load`, `Delete`, `GetSaveFromPath`, `GetOtherGameSaveFromPath`, `GetAllSavesFromDirectory`, `GetAllSavesFromOtherGameDirectory`.

**`SceneLoader`**:
- `OnOperationStarted` (`Action<SceneOperation>`)
- `OnOperationCompleted` (`Action<SceneOperation, Exception>` — `exception` is `null` on success)

`SceneOperation` values: `LoadScene`, `LoadSceneGroup`, `LoadSceneAdditive`, `UnloadSceneAdditive`.

`OnOperationCompleted` is guaranteed to fire even if an operation throws, passing the thrown `Exception` (or `null` if it succeeded). Exceptions inside event handlers are caught and logged without interrupting the operation or other subscribers.

```csharp
void OnEnable()
{
    SaveManager.OnOperationStarted += HandleSaveOperationStarted;
    SaveManager.OnOperationCompleted += HandleSaveOperationCompleted;
    SaveManager.OnVersionMismatch += ShowVersionWarning;
    SceneLoader.OnOperationStarted += HandleSceneOperationStarted;
    SceneLoader.OnOperationCompleted += HandleSceneOperationCompleted;
}

void OnDisable()
{
    SaveManager.OnOperationStarted -= HandleSaveOperationStarted;
    SaveManager.OnOperationCompleted -= HandleSaveOperationCompleted;
    SaveManager.OnVersionMismatch -= ShowVersionWarning;
    SceneLoader.OnOperationStarted -= HandleSceneOperationStarted;
    SceneLoader.OnOperationCompleted -= HandleSceneOperationCompleted;
}

void HandleSaveOperationStarted(SaveOperation operation)
{
    if (operation == SaveOperation.Save)
        ShowSavingIndicator();
}

void HandleSaveOperationCompleted(SaveOperation operation, Exception error)
{
    if (operation == SaveOperation.Save)
        HideSavingIndicator();
    else if (operation == SaveOperation.Load && error != null)
        ShowErrorDialog(error);
}

void HandleSceneOperationStarted(SceneOperation operation)
{
    if (operation == SceneOperation.LoadScene || operation == SceneOperation.LoadSceneGroup)
        ShowLoadingScreen();
}

void HandleSceneOperationCompleted(SceneOperation operation, Exception error)
{
    if (operation == SceneOperation.LoadScene || operation == SceneOperation.LoadSceneGroup)
        HideLoadingScreen();
}
```

### Load hooks

You can react to loading either in the Inspector or in code:

- **Inspector:** Expand **Load Events** on any component card in `GameObjectSaveHandler` to wire up **On Pre Load** and **On Post Load** `UnityEvent` callbacks.
- **Code:** Implement `IPreLoadHandler` and/or `IPostLoadHandler` on any saved component:

```csharp
using QuietNoize.SaveKit;
using UnityEngine;

public class Health : MonoBehaviour, IPreLoadHandler, IPostLoadHandler
{
    [SerializeField] int m_hp = 100;

    public void OnPreLoad()  { /* before values are applied */ }
    public void OnPostLoad() { /* values applied, refresh UI, etc. */ }
}
```

Use **Load Callback Mode** on `GameObjectSaveHandler` to choose between **Batched** (default: all `OnPreLoad` calls, then all snapshot applications, then all `OnPostLoad` calls) and **PerComponent** (`OnPreLoad`, apply snapshot, and `OnPostLoad` for each component individually).

### Looking up objects by ID

```csharp
using QuietNoize.SaveKit.Identification;

if (IdentifierBase.TryGetIdentifierById<IdentifierBase>(id, out var identifier))
{
    var go = identifier.gameObject;
}
```

## Custom serialization

By default, a `MonoBehaviour`'s serializable fields (`public`, `[SerializeField]`, `[SerializeReference]`, `[SaveableMember]`) are listed in the Inspector and you pick which ones to save. Use `[SaveableMember]` (in `QuietNoize.SaveKit`) to include private fields (or types Unity does not serialize in the Inspector, such as `Dictionary<TKey, TValue>`) in SaveKit without exposing them in the component's own Inspector. To support built-in Unity components or control the member list yourself (for example, to include properties), derive from `ComponentSerializerDefinition<T>`:

```csharp
using QuietNoize.SaveKit.Serialization;
using System;
using UnityEngine;

[Serializable]
public class RigidbodySerializerDefinition : ComponentSerializerDefinition<Rigidbody>
{
    protected override MemberSerializerDefinition[] GetMembers() => new[]
    {
        new MemberSerializerDefinition(nameof(Rigidbody.linearVelocity), typeof(Vector3), isSelected: true),
        new MemberSerializerDefinition(nameof(Rigidbody.angularVelocity), typeof(Vector3), isSelected: true),
        new MemberSerializerDefinition(nameof(Rigidbody.mass), typeof(float))
    };
}
```

The definition is discovered automatically, so nothing needs to be registered. Properties must have both an instance getter and setter. Members can be pre-selected via `isSelected`, and any serialized fields you add to your `ComponentSerializerDefinition<T>` subclass are displayed in the Inspector card above **Members**.

## Notes

- **What can be saved:** primitives, strings, enums, `UnityEngine` value types (`Vector3`, `Quaternion`, `Color`, …), `[Serializable]` structs and classes, `[SerializeReference]` fields, `UnityEngine.Object` references (registered assets via `AssetRefRegistry` and scene `GameObject`/`Component` references with an `IdentifierBase` on the object or its parent `GameObjectSaveHandler`), arrays and generic collections (`List<T>`, `HashSet<T>`, `Queue<T>`, `Stack<T>`, `LinkedList<T>`, …), as well as dictionaries (`Dictionary<TKey, TValue>`, `SortedDictionary<TKey, TValue>`, `Hashtable`, `IDictionary<TKey, TValue>`, `IReadOnlyDictionary<TKey, TValue>`).
- For scene objects, scalar values are written to the save file only if they **changed since `Awake`**; runtime-spawned objects, collections, and dictionaries are always serialized. On load, tracked members omitted from the snapshot are reset to their initial `Awake` values (collections, dictionaries, and non-nullable value types without a recorded initial value are skipped).
- Saves are compact UTF-8 JSON (default and empty fields are omitted to reduce file size, and GZip compression is available via `compress: true`) with atomic writes and `.bak` backups; compressed and uncompressed files are detected automatically on load.
- Saved values are applied only to components already present on the `GameObject`; if a component was removed, it is skipped with a warning rather than re-added automatically. Likewise, if a target `GameObjectSaveHandler` was destroyed before restoration, it is skipped with a warning.


## Samples

SaveKit includes three render-pipeline variants of the **Mini-Lab Demo** under `Samples~/`:

- **Mini-Lab Demo (Built-In)** (`Samples~/Demo_BuiltIn`) — stylized multi-room mini-lab demo with Built-In Standard materials.
- **Mini-Lab Demo (URP)** (`Samples~/Demo_URP`) — stylized multi-room mini-lab demo with URP/Lit materials.
- **Mini-Lab Demo (HDRP)** (`Samples~/Demo_HDRP`) — stylized multi-room mini-lab demo with HDRP/Lit materials.

To import a demo, open **Window → Package Manager**, select **SaveKit**, expand **Samples**, and click **Import** next to your render pipeline. Unity imports the sample into `Assets/Samples/SaveKit/<version>/<sample name>/`.

## Tests

SaveKit includes both EditMode and PlayMode test suites under `Tests/`.

If you installed the package via Package Manager and want its tests to appear in **Window → General → Test Runner**, add `com.quietnoize.savekit` to the `testables` array in `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.quietnoize.savekit": "https://github.com/QuietNoize/SaveKit.git?path=/com.quietnoize.savekit"
  },
  "testables": [
    "com.quietnoize.savekit"
  ]
}
```