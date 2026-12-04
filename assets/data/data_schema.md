# Game data

## `tuning_default.tres` — TuningConfig

Godot resource (`src/Game/TuningConfig.cs`) holding all gameplay parameters.
Values and units follow GDD v1.0.1 §1.3.2 (`px`, `s`). Parameters marked `TBD`
in the official GDD (`JumpHorizontalCap`, `JumpHorizontalMinDir`, `GroundDeceleration`,
`SlickDeceleration`, `StalemateProgressThreshold`, item cooldowns) are provisional
values for running and testing the build and are NOT final balanced tuning.

## `ModuleCatalog` & `level_*.json` — level modules

Coordinates are **tiles** (`tile_size = 16 px`); Y grows downward, row `0` is the summit Roof Cap.
Canonical modular sizes (GDD v1.0.1 §1.4.3):
- Tile: `16 × 16 px`
- Chunk: `640 × 320 px` (`40 × 20` tiles)
- Sector: `640 × 1280 px` (`40 × 80` tiles = `1 Entry + 2 Challenge + 1 Exit`)
- Full tower: 3 sectors = `640 × 3840 px` (`40 × 240` tiles)

| Key | Type | Meaning |
|---|---|---|
| `id` | string | Module or tower id |
| `catalog_version` | string | Contract checked between Host and LAN clients |
| `tile_size` | int | Tile size in px (GDD: `16`) |
| `width_tiles`, `height_tiles` | int | Size in tiles (`40 × 80` sector, `40 × 240` tower) |
| `roof_cap_tiles` | float | Highest allowed camera top in tiles (`0` = summit) |
| `spawn` | `{x, y}` | Feet position of P1 at Starting Camp |
| `spawn_spacing` | number, default `2` | Tiles between player spawns |
| `goal` | `{x, y, w, h}` | GoalZone / Elixir trigger volume |
| `platforms[]` | object | Solid & interactive blocks (`S`, `R`, `F`, `W`, `C`, `T` collapsing trap, `ground`) |
| `item_anchors[]` | object | Candidate anchors (`effect`: `nullifier`/`lock`/`recovery`, `random_pool`: bool for Mountain) |
| `sectors[]` | object | Metadata per sector (`sector_index`, `module_id`, `display_title`, `theme`, `top_tile_y`, `height_tiles`) |
