# Map Integration Report — Revision 3 (OPP & Unified Sector Seams)

## 1. Map Dimensions Audit (GDD v1.0.1 vs Thiên `a09b22b`)
- **Discrepancy Reconciled:** Branch `thien` (`a09b22b`) built `640 × 720 px` sectors (`2160 px` total). Per GDD v1.0.1 §1.4.1–1.4.5, official metrics remain:
  - Tile: `16 × 16 px` | Viewport: `640 × 360 px` (`1280×720` baseline) | Chunk: `640 × 320 px` (`40×20` tiles)
  - Sector: `640 × 1280 px` (`40×80` tiles = `1 Entry + 2 Challenge + 1 Exit`)
  - Full 3-Sector Tower: `640 × 3840 px` (`40×240` tiles)
- **Integration Strategy (`src/Core/ModuleCatalog.cs`):** Kept canonical `640 × 1280 px` sectors & `3840 px` towers WITHOUT scaling `720 -> 1280` and WITHOUT stretching backgrounds. Replaced Rev 2's stacked `X_MID`/`X_L`/`X_R` exits with `a09b22b`'s **Unified Sector Seams** and added pixel-exact `float` platform coordinates (`PlatformData.X/Y/W/H`) in [LevelData.cs](file:///E:/Study/game/BounceBash-integration/src/Core/LevelData.cs).

## 2. Unified Sector Seams & Coordinate Contract
- **Conversion Rule (`AddPxBlock`):** Thiên's Y-up local offsets (`topLocalY < 0` from sector bottom) map to screen-space Y-down via `topWorldPx = sectorBottomPx + topLocalYPx`, `X = (centerX - widthPx * 0.5) / 16`, `W = widthPx / 16`, `H = heightPx / 16` (`CurrentCatalogVersion = "v1.0.1-opp-seamless-3840"`).
- **Seam Geometry:**
  - **Sector 0 (`Forest0` / `Mountain0`) Starting Camp `E`:** `centerX=320, w=360, h=24 px` flush at `y = 3816..3840 px`, spawn slots `260, 300, 340, 380 px`.
  - **Off-Center Top Exit `EXIT` (`topLocalY = -1208 px`, `72 px` below sector top seam):**
    - `Forest0`: **LEFT** (`centerX=176, w=120, h=16 px`) -> diagonal right jump (`90 px` vertical arc) onto Sector 1 Gateway `E`.
    - `Mountain0`: **LEFT** (`centerX=168, w=116, h=16 px`) -> diagonal right jump onto Sector 1 Gateway `E`.
    - `Mountain1`: **LEFT** (`centerX=168, w=112, h=16 px`) -> diagonal right jump onto Temple Grand Portal `E`.
    - `Forest1`: **RIGHT** (`centerX=472, w=112, h=16 px`) -> diagonal left jump onto Temple Grand Portal `E`.
  - **Unified Gateways `E` (Sector 1 & Sector 2):** `centerX=320, w=184, h=18 px` flush at `topLocalY = -18 px`, flanked by carved outer-wall seam keystones and **12-band `PreviousTheme`/`NextTheme` atmospheric crossfades** in [LevelBuilder.cs](file:///E:/Study/game/BounceBash-integration/src/Game/LevelBuilder.cs).
  - **Temple0 `F_BOT` Removal:** Removed obsolete `F_BOT` block above `E` per `a09b22b` so left/right wing launches (`S1_L`/`S1_R`) remain unobstructed.

## 3. Five-Module Pool & Verification Status
| Module / Tower | Contributor Base | Key Geometry & Theme Features | Status |
|---|---|---|---|
| `Forest0` | TV1 + `a09b22b` | Starting Camp `E` (`360×24`), Explorer Tent + Lantern, Rope-Bridge `R`/`R2`, `F1`/`F2`, `W1`/`W2`, `B_ITEM` Nullifier, off-center Left `EXIT`, zero `L` surfaces | `MATCH` (`ModuleCatalogTests` NavGraph + Solo climb PASS) |
| `Forest1` | TV1 + `a09b22b` | Unified Stone Gate `E` (`184×18`), `B1_ITEM`/`B3_ITEM` Recovery, `B2_BUFF` Nullifier, `P_AMBUSH`/`P2_AMBUSH` Direction Lock, `F1`/`F2`, `W1`, off-center Right `EXIT`, zero `L` surfaces | `MATCH` (`ModuleCatalogTests` NavGraph + Solo climb PASS) |
| `Mountain0` | TV2 + `a09b22b` | Starting Camp `E` (`360×24`), `F1`/`F2`, `W1`/`W2`, `L1`/`L2` Glacier Ice with blue crystal clusters, random-pool anchors, off-center Left `EXIT` | `MATCH` (`ModuleCatalogTests` NavGraph + Solo climb PASS) |
| `Mountain1` | TV2 + `a09b22b` | Unified Stone Gate `E` (`184×18`), `ESC_L`/`ESC_R` (`ESC_L` at tile `(5,70)` within 1 jump of `E` for 0-warning `LevelValidator`), `C1`/`C2`, `L1`/`L2`, `W1`/`W2`, Left `EXIT` | `MATCH` (`ModuleCatalogTests` NavGraph + Solo climb PASS) |
| `Temple0` | TV3 + `a09b22b` | Temple Grand Portal `E` (`184×18`), `W_MID`/`W_MID2` + ivy, `T1_L`/`T1_R` + outer-left `T` (`44×14 px` OPP slab), `F_L`/`F_R` inside Roof Cap margin (`56 >= 48 px`), `C`, `S4_L`/`S4_R`, `G` (`156×18 px`), `ROOF_CAP` (`576×14 px`) | `MATCH` (`ModuleCatalogTests` + `F_L/F_R -> G` PASS) |
| `CombinationA` (`F0->M1->T0`) | Unified `3840 px` | Seamless Sector 0->1->2 climb verified by 4-bot Versus + **T9.1** SoloBot full climb to Goal (`Potion` win, `0` falls) | `MATCH` |
| `CombinationB` (`M0->F1->T0`) | Unified `3840 px` | Seamless Sector 0->1->2 climb verified by 4-bot Versus + **T9.2** SoloBot full climb to Goal (`Potion` win, `0` falls) | `MATCH` |
