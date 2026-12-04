# Integration Changelog — `integration/gdd-v1.0.1`

Branched from Thắng's clean Pure C# Core baseline (`97f27a4cf22720455796d454d3576567846a529d`) with `main` (`d36e2b8`) common ancestry, selectively integrating TV1/TV2/TV3 maps, art, audio, items, traps, UI, and `v0.1` UX adjustments while eliminating duplicate physics implementations and resolving GDD v1.0.1 discrepancies.

## Core Simulation (`src/Core/`)
- **Removed obsolete `S`/`Down` Cancel (`D-09`):** Deleted `Cancel` from `InputFrame`, `Climber`, and `JumpController`.
- **Added sub-tick input ordering (`D-08`):** `InputFrame` now encodes `SameTickLastPressedDir` and `JumpReleaseCapture` (including `CaptureExplicitCancel = 2`) into its packed byte for offline/LAN/bot parity.
- **Reconciled camera target (§1.2.4):** Updated `Match` camera tracking to use active highest feet (`LeaderFeetY`) instead of `LeaderGroundY`, preserving `LeaderGroundY()` for telemetry comparisons.
- **Ported Items (`src/Core/Items.cs`):** Implemented deterministic `ItemController` enforcing Solo disablement, D-04 Kinetic Nullifier camera + active-holder exclusivity, D-06 Direction Lock random opponent & respawn persistence, and Recovery Buff `max(0, N_alive - 1)` cap + full-HP pickup block.
- **Ported Traps (`src/Core/Traps.cs`):** Implemented `TrapTracker` `Ready (solid) -> Triggered (1.5s solid) -> Collapsed (4.0s non-solid) -> Restoring (0.5s non-solid + overlap defer)` with 0 direct HP damage.
- **Completed Physics, Anti-Stalemate, Ghost, & Respawn (`Climber.cs`, `Terrain.cs`, `Match.cs`, `RespawnSelector.cs`):**
  - Preserved slick surface inertia deceleration (`SlickDeceleration = 280` TBD).
  - Restricted LGH updates to stable, non-trap standable platforms (`CanRecordLgh`).
  - Enforced grounded + opposing input + low progress + Nullifier checks in Anti-Stalemate.
  - Added per-pair Ghost-end overlap deferral until colliding players separate.
  - Added headroom (`Terrain.HasClearance`) and climbability (`NavGraph.ReachableTo`) predicates into `Match.BuildPlanFor`.
- **Added Canonical 5-Module Catalog (`src/Core/ModuleCatalog.cs`):** Assembles `Forest0`, `Forest1`, `Mountain0`, `Mountain1`, `Temple0` into deterministic 3840 px Combination A & Combination B towers with zero `LevelValidator` warnings.
- **Improved Bot Pathfinding (`NavGraph.cs`, `BotBrain.cs`):** Waits for post-landing slide settlement on `L` surfaces, preserves walk targets within landing jitter tolerance, avoids collapsed traps, filters locked directions, and nudges toward GoalZone contests.
- **Added Event & Snapshot Stream (`CoreEvents.cs`, `Snapshot.cs`):** Added deterministic `CoreEvent` emissions + binary serialization alongside extended `MatchSnapshot` (player gender, walking state, charge direction, buffs/locks, traps, active items, current sector).

## Presentation, Assets, Audio & Networking (`src/Game/`, `assets/`)
- **Imported & Fixed Canonical Assets (`assets/`):** Added 25 WAVs (`22050 Hz` mono), 26 PNGs (DB32 `sector_tileset.png`, Male/Female 32×32 character PNGs + sprite sheets, 4 active HUD/item icons, `elixir.png`), and `player_accent.gdshader`.
- **Fixed `player_accent.gdshader` Male Scarf Matching:** Expanded green-channel cutoff (`tex.g < 0.54` + `redness > 0.24`) so P1–P4 team colors dye the Male explorer scarf `(225, 127, 99)` on east/west move & charge frames without affecting skin tones.
- **Added Rich Presentation & UI (`LevelBuilder.cs`, `PlayerView.cs`, `Hud.cs`, `MainMenu.cs`, `GameSettings.cs`):**
  - Sector theme backdrops + silhouettes + DB32 autotiling + animated Trap/Item/Elixir layers.
  - Continuous Idle↔Move toggle animation (`0.14s` half-period) preserved from `v0.1`.
  - Compact `40 px` top HUD strip, heart lives, Goal hold timers, debuff countdowns, toasts, spectator bar, brightness/fade, and Client Retry disabled when `NetRole.Client`.
  - Retained blank Join IP format placeholder and Host room reset from `v0.1`.
- **Added `AudioManager.cs`:** `Music`/`SFX`/`Voice` buses, 4 dynamic match BGM tracks (`Sector 1..3`, `Temple Peak`), cooldown anti-spam, 3-voice polyphony cap, and bot attenuation driven strictly by `CoreEvent`.
- **Extended `NetSession.cs` & `MatchRunner.cs`:** Syncs slots, genders, `MapCombination`, seed, `CatalogVersion`, packed sub-tick inputs, snapshots, reliable `CoreEvent` bursts, and wired `NavGraph.ReachableTo` climbability for all host/offline matches.

## Verification & Docs (`tests/`, `docs/`)
- **Tests:** Added `ModuleCatalogTests` (12), `ItemsTests` (4), `TrapsTests` (2), `ComplianceTests` (6), and `FullTowerComplianceTests` (2) alongside updated baseline unit/integration tests (total **99/99 PASS**).
- **Godot Verification:** Added `--mode=verify_godot` verifying all 25 WAVs, 3 audio buses, 4 BGM tracks, anti-spam cooldowns, shader binding, 8+8 Male/Female sprites, walk frame alternation, and 3840 px match mounting.
- **Docs:** Normalized `docs/members/TV1..TV3` deliverables (removed broken macOS `file:///` links) and added the 7 integration audit reports under `docs/integration/gdd-v1.0.1/`.
