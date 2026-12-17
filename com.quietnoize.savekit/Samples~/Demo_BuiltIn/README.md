# QuietNoize's SaveKit — Mini-Lab Demo (Built-In)

Stylized multi-room mini-lab puzzle demo with zero physics objects (`CharacterController` movement) and native **BuiltIn** materials.

## Setup

1. Add all three scenes to **File → Build Profiles → Scene List**:
   - `Scenes/Lab_Main_BuiltIn.unity`
   - `Scenes/Lab_SectorB_BuiltIn.unity`
   - `Scenes/Lab_Vault_BuiltIn.unity`
2. Run **Tools → SaveKit → Rebuild Asset Registry** to index `HoloBeacon.prefab`, `Keycard_Blue.asset`, and `Keycard_Amber.asset`.
3. Open `Scenes/Lab_Main_BuiltIn.unity` and press **Play**.

## Controls

- **WASD / Arrow Keys** — Move (`CharacterController`)
- **E** — Interact with Terminal, Door, Supply Crate, Beacon Fabricator, or Portals
- **Tab / Esc** — Toggle Save / Load Menu
- **F5 / F9** — Quick Save / Quick Load
