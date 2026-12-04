# Game data

## `tuning_default.tres` — TuningConfig

Godot resource (`src/Game/TuningConfig.cs`) holding every gameplay number.
Values and units follow the table in `design/gdd/bounce-bash-gdd-v1.0.1.md` §1.3.2.
Edit it in the Godot inspector or as text. Values marked TBD in the GDD
(`JumpHorizontalCap`, `JumpHorizontalMinDir`, `GroundDeceleration`,
`SlickDeceleration`) are starting points for playtest, not balanced values.

## `level_*.json` — level modules

One hand-made module per file. Keys are `snake_case`. Units are **tiles**
(`tile_size` px each); Y grows downward, row 0 is the map top (Roof Cap).

| Key | Type | Meaning |
|---|---|---|
| `id` | string | Module id, e.g. `greybox_solo` |
| `tile_size` | int | Tile size in px (GDD: 16) |
| `width_tiles`, `height_tiles` | int | Module size (GDD sector: 40 × 80) |
| `spawn` | `{x, y}` | Feet position of the starting camp (P1) |
| `spawn_spacing` | number, default `2` | Tiles between player spawn spots (P2 = spawn + spacing, …) |
| `goal` | `{x, y, w, h}` | Potion trigger area |
| `platforms[]` | object | Solid blocks, see below |

Platform fields:

| Key | Default | Meaning |
|---|---|---|
| `x`, `y`, `w` | — | Left tile, **top** tile (standing surface), width |
| `h` | 1 | Height in tiles |
| `kind` | `S` | Map legend (GDD §1.4.5): `S` climb, `R` rest, `F` catcher, `W` bounce wall, `C` ceiling, `ground` |
| `surface` | `normal` | `slick` = L surface (low friction) |
| `respawn` | `true` | Top surface is a respawn candidate |

At load time `LevelValidator` warns about any standing platform that no single
jump from a lower platform can reach (max rise ≈ 149 px with the v0.1 tuning).
