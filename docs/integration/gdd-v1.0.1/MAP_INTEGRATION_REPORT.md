# Map Integration Report — Bounce Bash v1.0.1

## 1. Canonical Map Architecture
- **Source of Truth (`src/Core/ModuleCatalog.cs`):** All playable modules and 3-sector towers are constructed deterministically in Pure C# (`LevelData.CurrentCatalogVersion`) and checked on startup + NetSession handshake (`catalogVersion`).
- **Presentation (`src/Game/LevelBuilder.cs`):** Renders sector-specific dark backdrops, silhouette props (Forest trees/vines, Mountain rocky crags, Temple altar/columns), DB32 8-tile `sector_tileset.png`, collapsing traps `T` (`TrapLayer`), item orbs (`ItemLayer`), and the GoalZone pedestal + Elixir prop (`GoalLayer`) with zero duplicate `StaticBody2D` colliders.
- **Dimensions (§1.4.1–1.4.2):**
  - Tile: `16 × 16 px`
  - Chunk: `640 × 320 px` (`40 × 20` tiles)
  - Sector: `640 × 1280 px` (`40 × 80` tiles: 1 Entry + 2 Challenge + 1 Exit)
  - Full Tower: `640 × 3840 px` (`40 × 240` tiles across 3 sectors)

## 2. Five-Module Pool & Contributors
| Module ID | Contributor Base | Sector Theme & Role | Mechanics & Highlights | Verified Status |
|---|---|---|---|---|
| `Forest0` | TV1 (`thien`) | Sector 1 Forest (Entry) | Zig-zag canopy steps `S1..S9`, catchers `F1`/`F2`, bounce walls `W1`/`W2`, `X_L`/`X_MID`/`X_R` exits; no `L` surfaces; Recovery & Nullifier detours (`B_ITEM`) | `MATCH` (`ModuleCatalogTests` NavGraph + Bot physically climbs to Goal in Solo) |
| `Forest1` | TV1 (`thien`) | Sector 2 Forest (Challenge) | Split canopy, off-route `B2_BUFF` (`KineticNullifier`) left, `P_AMBUSH`/`P2_AMBUSH` (`DirectionLock`) right, `B3_ITEM` Recovery, catcher `F2`, `W1` wall | `MATCH` (`ModuleCatalogTests` NavGraph + Bot physically climbs to Goal in Solo) |
| `Mountain0` | TV2 (`thien`) | Sector 1 Mountain (Entry) | Wide crags + first Low-Friction `L1`/`L2` surfaces, catchers `F1`/`F2`, bounce walls `W1`/`W2`, random-pool Mountain item pockets (`M0_I1..I4`) | `MATCH` (`ModuleCatalogTests` NavGraph + Bot climbs after post-slide settlement) |
| `Mountain1` | TV2 (`thien`) | Sector 2 Mountain (Challenge) | Narrow crags with body-block escape ledges (`ESC_L`/`ESC_R`), overhead ceilings (`C1`/`C2`) forcing angled launches, `L1`/`L2`, `W1`/`W2`, random-pool anchors (`M1_I1..I5`) | `MATCH` (`ModuleCatalogTests` NavGraph + Bot physically climbs to Goal) |
| `Temple0` | TV3 (`thien`) | Sector 3 Temple + Roof Cap Summit | Symmetric wings around `W_MID`/`W_MID2`, inner traps `T1_L`/`T1_R`, top optional shortcut trap `T` off main wing routes, `F_L`/`F_R` inside Roof Cap safe margin (`56 px >= 48 px`), blocking ceiling `C`, Low-Friction `S4_L`/`S4_R`, open-sided GoalZone pedestal `G`, and `ROOF_CAP` beam keeping `y = 0..48` clear for top HUD | `MATCH` (`ModuleCatalogTests` full summit + `F_L/F_R -> Goal` routes verified) |

## 3. Tower Combinations
- **Combination A:** `Forest0 -> Mountain1 -> Temple0` (`3840 px`), selectable in UI (`Menu 01/02/03`) or via seed on `MapCombination.Random`. Verified navigable from floor to Goal (`NavGraph.FindPath`) and climbed by 4 bots (`FullTowerComplianceTests`).
- **Combination B:** `Mountain0 -> Forest1 -> Temple0` (`3840 px`), verified navigable from floor to Goal (`NavGraph.FindPath`) and climbed by 4 bots (`FullTowerComplianceTests`).
- **Temple QA Spawn (`F9` / `--mode=qa_temple`):** Warps active roster directly to `Temple0` summit staging (`y = 400 / 304 px`) for fast Roof Cap, `F_L`/`F_R`, `S4_L`/`S4_R`, `T`, and `GoalZone` 10s hold verification.

## 4. NavGraph & Climbability Fixes
- Fixed `NavGraph.SimulateLanding` to settle sliding velocity (`c.Grounded && MathF.Abs(c.Velocity.X) < 1f`) before recording landing block index on `SurfaceKind.Slick` (`L`).
- Fixed `BotBrain.DoWalk` so options are not dropped while positioned on a block within `24 px` of planned launch X.
- Added `NavGraph.ReachableTo(NavGraph.IsGoalBlock)` check in `MatchRunner._Ready()` for all Host/Offline matches (`PvP` + `PvE` + `Solo`) so respawn validity always rejects un-climbable dead ends.
