# Integration Changelog — `integration/gdd-v1.0.1`

Consolidated log covering initial Revision 2 core integration (`8e4b5e3`) through **Revision 3 OPP Visual Baseline & Seamless Map Integration (`a09b22b` delta)**.

## Core Simulation & Maps (`src/Core/`)
- **Pixel-Exact Map Contract & Seam Themes (`LevelData.cs`, `LevelValidator.cs`):**
  - Updated `PlatformData.X/Y/W/H` from `int` to `float` so pixel-accurate geometries (`360×24` camp, `184×18` gateway, `156×18` Goal pedestal, `44×14` Temple trap) load natively alongside tile-aligned blocks (`CurrentCatalogVersion = "v1.0.1-opp-seamless-3840"`).
  - Added `SectorMetaData.PreviousTheme` and `NextTheme` for combination-agnostic biome blending.
- **Unified Sector Seams on Canonical `3840 px` Towers (`ModuleCatalog.cs`):**
  - Removed stacked `X_MID`/`X_L`/`X_R` clusters and `F_BOT` obstruction; standardized off-center `EXIT` ledges (`-72 px` below seam: Left on `Forest0`/`Mountain0`/`Mountain1`, Right on `Forest1`) jumping directly onto single `184×18 px` Gateway platforms `E`.
  - Updated Starting Camp `E` to `360×24 px` centered at `320 px` (`Spawn` spacing `260..380 px`).
- **GDD v1.0.1 Compliance Mechanics (Revision 2 preserved):**
  - Removed obsolete `S`/`Down` Cancel (`D-09`), added sub-tick `InputFrame` packing (`D-08`), reconciled camera to `LeaderFeetY()` (§1.2.4), ported `ItemController` (D-04, D-06, Recovery caps), `TrapTracker` (`1.5s/4s/0.5s` + overlap defer), grounded/opposing/progress Anti-stalemate + Nullifier immunity, Ghost-end overlap defer, and `NavGraph.ReachableTo` respawn climbability.
- **Bot `DoWalk` Convergence Fix (`BotBrain.cs`) & Event Tick Header (`Snapshot.cs`):**
  - Widened `DoWalk` stopping deadband to `tolerance = 3.5f` (`16f` on `L`) and `advanceBand = 4.5f` (`18f` on `L`), eliminating 1-tick walk limit-cycle oscillation on long `3840 px` climbs.
  - Added authoritative `tick` header to `SerializeEvents` / `DeserializeEvents` for duplicate RPC suppression.

## OPP Visual Presentation, UI & Audio (`src/Game/`, `assets/`)
- **Imported 17 CC0 OPP Atlases, Backgrounds & Props (`assets/sprites/`):** Added `bg_{jungle,mountain,temple}.png`, `opp_platform_kits.png`, `opp_wall_kits.png`, 3 OPP prop sheets, and 9 OPP source tilesets with Godot `.import` files.
- **Ported Full OPP Renderer (`LevelBuilder.cs`):**
  - Renders `320×360` biome backgrounds at exact `2×` ratio (`640×720`) with smooth 16-band interior blend across `1280 px` sectors (no Y-stretch), plus 12-band `PreviousTheme`/`NextTheme` seam crossfades and carved outer-wall seam keystones.
  - Renders Explorer Camp Tent (cropped to exclude adjacent sprite fragment) + Lantern, Sector 2 Stone Archway, Sector 3 Temple Portal, rope bridges, ferns, cave crystals, temple ivy, 3-slice OPP platforms/walls, and Row 4 cracked OPP Trap `T` slabs.
- **Audio & UI Layout Fixes (`AudioManager.cs`, `MainMenu.cs`, `Hud.cs`, `NetSession.cs`, `MatchRunner.cs`):**
  - Ported `a09b22b` `AudioStreamWav` `LoopMode == Disabled` & stereo/16-bit `LoopEnd` guard.
  - Attached all 6 menu panels & result overlay buttons to live `SceneTree` before configuring `font_size`, `StyleBoxFlat`, `CustomMinimumSize`, and `ClipText`; fixed MainMenu footer hint bounds. Preserved `v0.1` empty Join IP placeholder, Host reset room, `0.14s` Idle↔Move walk toggle, `player_accent.gdshader` Male scarf fix, and disabled Client Retry.

## QA & Documentation (`tests/`, `docs/`)
- Ported **T9.1 & T9.2** (`FullTowerComplianceTests.SoloBot_Full3840PxTower_ClimbsThroughBothUnifiedSeamsToGoal`) and **T10.1 & T10.2** (`Main.cs` `--mode=verify_godot` layout & OPP audit) -> **101/101 xUnit PASS** & **ALL CHECKS PASSED**.
- Captured real Vulkan forward+ screenshots under `docs/integration/gdd-v1.0.1/screenshots/`.
- Synced `docs/members/TV*.md` from `a09b22b` with zero `file:///` links and updated all 7 reports under `docs/integration/gdd-v1.0.1/`.
