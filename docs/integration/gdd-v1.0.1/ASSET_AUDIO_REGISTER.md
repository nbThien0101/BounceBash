# Asset, Shader & Audio Register — `integration/gdd-v1.0.1` (Revision 3)

All assets reside under lowercase `res://assets/` (`43` PNGs, `25` WAVs, `10` BGM OGGs, `1` GDShader + UID, `3` data/config files).

## 1. Visual Assets (`assets/sprites/` & `assets/shaders/`) — 43 PNGs + 1 Shader
Verified directly via PNG headers and `--mode=verify_godot` (`11/11` OPP atlases/BGs/props + `8/8` Male & Female sprites loaded):

| Category / File | Dimensions | Provenance & License (TV1 / GDD App. B) | AI-Assisted? | Renderer / Consumer |
|---|---|---|---|---|
| `assets/sprites/backgrounds/bg_jungle.png` | `320×360` | Group pixel illustration + DB32 post-processing | **Yes** | `LevelBuilder.WorldLayer` (2× `640×720`, 16-band interior blend) |
| `assets/sprites/backgrounds/bg_mountain.png` | `320×360` | Group pixel illustration + DB32 post-processing | **Yes** | `LevelBuilder.WorldLayer` (2× `640×720`, 16-band interior blend) |
| `assets/sprites/backgrounds/bg_temple.png` | `320×360` | Group pixel illustration + bottom crop / DB32 | **Yes** | `LevelBuilder.WorldLayer` (2× `640×720`, 16-band interior blend) |
| `assets/sprites/tilesets/opp_platform_kits.png` | `96×190` | **Open Pixel Project** 3-slice 5-row atlas — **CC0** | No | `LevelBuilder` (Rows 0–3 platforms, Row 4 Trap `T` slab) |
| `assets/sprites/tilesets/opp_wall_kits.png` | `96×64` | **Open Pixel Project** 3-col wall atlas — **CC0** | No | `LevelBuilder` (`W`, `C`, `ROOF_CAP`, outer walls) |
| `assets/sprites/tilesets/OPP/*.png` (9 files: `tile_castle_grey.png` `480×480`, `tile_temple.png` `544×256`, `tile_jungle_*` 7 sheets) | `128×128` to `544×256` | **Open Pixel Project** (`openpixelproject.com`) — **CC0 Public Domain** | No | `LevelBuilder` (Sector 2 Stone Arch, Sector 3 Temple Portal, Rope Bridge, Temple Ivy + OPP source sheets) |
| `assets/sprites/props/opp/tile_cave_bg_crystal.png`, `tile_jungle_plants_objects.png`, `tile_jungle_tree_dark.png` | `480×64`, `512×416`, `320×352` | **Open Pixel Project** — **CC0 Public Domain** | No | `LevelBuilder` (Explorer Tent `[8,329,94×86]`, Lanterns, Ferns, Crystals, Trees) |
| `assets/sprites/tilesets/sector_tileset.png` | `128×16` | Legacy DB32 8-tile sheet (superseded by OPP atlases) | No | Preserved in repo only; active renderer uses OPP |
| `assets/sprites/characters/male_*.png`, `female_*.png` (20 PNGs: 18 poses + 2 sheets) | `32×32` poses | Group custom via PixelLab.ai | **Yes** | `PlayerView` (8/8 Male & Female loaded + `0.14s` Idle↔Move) |
| `assets/shaders/player_accent.gdshader` | GLSL CanvasItem | Team shader (**MIT / Project**), `tex.g < 0.54` Male scarf fix | No | `PlayerView` (P1 `#e63946`, P2 `#3a86ff`, P3 `#2a9d8f`, P4 `#ffbe0b`) |
| `assets/sprites/icons/icon_{kinetic_nullifier,recovery,direction_lock_left,direction_lock_right}.png` | `32×32` | Group original DB32 pixel art — **CC0 / Project** | No | `LevelBuilder.ItemLayer` + `Hud` top strip |
| `assets/sprites/props/elixir.png` | `32×32` | Project original pixel art — **CC0 / Project** | No | `LevelBuilder.GoalLayer` + `project.godot` icon |

*(Note: Postponed `trap_spikes.png` and obsolete D-06/D-09 `icon_direction_lock_straight.png` remain excluded; CC0 claims reflect member `TV1_Forest_Assets_Deliverables.md` attribution and Open Pixel Project source notes.)*

## 2. Audio assets

The Music bus cycles `AudioStreamPlaylist` pools across 4 stereo Vorbis layers with a `160 px` (`±80 px` `MixHalfWidth`) crossfade transition zone across every sector seam (`AudioManager.SetMapMusic`):

| Playback state | Godot playlist assets | Theme role |
|---|---|---|
| Menu & Forest Sector | `bgm_sector1_forest.ogg`, `bgm_forest_glade.ogg`, `bgm_forest_melody.ogg` | 3-track Forest cycle (`AudioStreamPlaylist`, `Shuffle = true`, `FadeTime = 0.35s`) |
| Mountain Sector | `bgm_sector2_mountain.ogg`, `bgm_mountain_ascent.ogg`, `bgm_mountain_pass.ogg` | 3-track Mountain cycle (shuffled, fades in across Forest↔Mountain seam) |
| Temple Ascent | `bgm_sector3_temple.ogg`, `bgm_temple_approach.ogg`, `bgm_temple_procession.ogg` | 3-track Temple cycle (shuffled, fades in across Mountain/Forest→Temple seam) |
| Temple Goal Pressure | `bgm_temple_peak.ogg` | GoalZone hold / contested summit climax |

The four original same-name WAVs remain fallbacks. The other WAV assets are:
- **SFX (17):** `sfx_{charge,jump,bounce,fall,land,collision,respawn,victory,item,recovery,lock,trap_warn,trap_break,trap_restore,goal_tick,contested,goal_reset}.wav` (`SFX` bus, per-event cooldowns & impact thresholds via `CoreEvent`).
- **Voice (4):** `voice_{male,female}_{jump,oof}.wav` (`Voice` bus, 3-channel polyphony cap, bot attenuation).
