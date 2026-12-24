# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.1.0] - 2026-12-24

### Changed
- **Breaking:** Replaced per-operation `SaveManager` lifecycle events (`OnSave*`, `OnLoad*`, `OnDelete*`, `OnGetAllSavesFromDirectory*`) with two unified events and a `SaveOperation` enum:
  - `SaveManager.OnOperationStarted` (`Action<SaveOperation>`)
  - `SaveManager.OnOperationCompleted` (`Action<SaveOperation, Exception>`) — `exception` is `null` on success.
- `SaveOperation` covers all public operations: `Save`, `Load`, `Delete`, `GetSaveFromPath`, `GetOtherGameSaveFromPath`, `GetAllSavesFromDirectory`, and `GetAllSavesFromOtherGameDirectory` (both sync and async overloads).
- `SaveManager.OnVersionMismatch` and `SceneLoader` events remain unchanged.

### Migration
Replace separate event subscriptions with `OnOperationStarted` / `OnOperationCompleted`:

```csharp
// Before
SaveManager.OnSaveStarted += ShowSavingIndicator;
SaveManager.OnSaveCompleted += HideSavingIndicator;
SaveManager.OnLoadFailed += ShowErrorDialog;

// After
SaveManager.OnOperationStarted += op =>
{
    if (op == SaveOperation.Save) ShowSavingIndicator();
};

SaveManager.OnOperationCompleted += (op, error) =>
{
    if (op == SaveOperation.Save) HideSavingIndicator();
    if (op == SaveOperation.Load && error != null) ShowErrorDialog(error);
};
```
