# Asset, Shader & Audio Register — `integration/gdd-v1.0.1`

All runtime assets live under lowercase `res://assets/` (`BounceBash-integration\assets\`) with `.import` metadata generated via Godot `4.7.2` headless `--import` and verified by `--mode=verify_godot`.

## 1. Audio Assets (`assets/audio/*.wav`) — 25/25 Verified
All WAV files inspected directly (`1 ch`, `16-bit`, `22050 Hz` PCM):

| Category | Files | Count | Driver / Event Mapping |
|---|---|---|---|
| **BGM (looping)** | `bgm_sector1_forest.wav`, `bgm_sector2_mountain.wav`, `bgm_sector3_temple.wav`, `bgm_temple_peak.wav` | 4 | `AudioManager.SetMusicForSector` on `Music` bus (Menu Forest, Sector 1/2/3, Temple Peak above y=360px) |
| **Core SFX** | `sfx_charge.wav`, `sfx_jump.wav`, `sfx_bounce.wav`, `sfx_fall.wav`, `sfx_land.wav`, `sfx_collision.wav`, `sfx_respawn.wav`, `sfx_victory.wav` | 8 | Consumes `CoreEventKind` (`Jumped`, `Landed`, `WallBounced`, `PlayerCollided`, `FellOff`, `Respawned`, `MatchEnded`) + charge cue loop stopped cleanly on jump/cancel |
| **Item SFX** | `sfx_item.wav`, `sfx_recovery.wav`, `sfx_lock.wav` | 3 | `CoreEventKind.ItemCollected` / `DirectionLocked` (`Nullifier`, `Recovery`, `DirectionLock`) |
| **Trap & Goal SFX** | `sfx_trap_warn.wav`, `sfx_trap_break.wav`, `sfx_trap_restore.wav`, `sfx_goal_tick.wav`, `sfx_contested.wav`, `sfx_goal_reset.wav` | 6 | `TrapWarn`, `TrapCollapsed`, `TrapRestored`, `GoalEntered`/`GoalTick`, `GoalContested`, `GoalReset` |
| **Voice** | `voice_male_jump.wav`, `voice_female_jump.wav`, `voice_male_oof.wav`, `voice_female_oof.wav` | 4 | `Voice` bus (`3-channel` polyphony cap) keyed by `PlayerSlot.Gender` |

## 2. Shaders & Sprites (`assets/shaders/`, `assets/sprites/`) — 26 PNGs + 1 Shader
- **Shader (`assets/shaders/player_accent.gdshader`):**
  - P1 (`#e63946`), P2 (`#3a86ff`), P3 (`#2a9d8f`), P4 (`#ffbe0b`).
  - **Integration fix:** Expanded green cutoff (`tex.r > 0.45 && redness > 0.24 && tex.g < 0.54`) because Male explorer salmon scarf `(225, 127, 99)` had `g = 0.498` (0 pixels previously matched `< 0.42`). Verified non-overlapping with high-green skin pixels.
- **Character Sprites (`assets/sprites/characters/` — 20 PNGs):**
  - 18 native `32×32` poses (`male_*`, `female_*`: `idle_{south,east,west}`, `move_{south,east,west}`, `charge_{south,east,west}`), aligned foot baselines (`y = 3..30 px`).
  - 2 reference sheets preserved: `male_explorer_sheet.png`, `female_explorer_sheet.png`.
  - Loaded `8/8` active poses per gender in `PlayerView.EnsureTexturesLoaded` with `0.14s` Idle↔Move walk toggle (`v0.1`).
- **Icons (`assets/sprites/icons/` — 4 PNGs):**
  - `icon_kinetic_nullifier.png`, `icon_recovery.png`, `icon_direction_lock_left.png`, `icon_direction_lock_right.png` (rendered on world `ItemLayer` + 40px top `Hud`).
- **Props & Tileset (`assets/sprites/props/`, `assets/sprites/tilesets/` — 2 PNGs):**
  - `elixir.png` (`32×32`, GoalZone centerpiece + window icon in `project.godot`).
  - `sector_tileset.png` (`128×16`, 8 DB32 tiles: Forest 0–1, Mountain 2–3, Temple 4–5, Low-Friction `L` tile 6, Cracked Trap `T` tile 7).

## 3. Excluded Reference Assets (Per Ratified GDD v1.0.1)
| Excluded Reference File (`thien`) | Reason Excluded |
|---|---|
| `icon_direction_lock_straight.png` | **D-06 / D-09** removed straight-up/down Direction Lock variant (Left/Right only) |
| `trap_spikes.png` | Spike hazard postponed out of v1.0.1 (`main.tex` uses Trap `T` collapsing platforms only) |

## 4. Data & Config Files (`assets/data/`)
- `tuning_default.tres`, `data_schema.md`, `level_greybox_solo.json`.
