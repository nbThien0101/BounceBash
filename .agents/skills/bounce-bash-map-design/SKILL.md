---
name: bounce-bash-map-design
description: >-
  Project-specific level design, environmental composition and map review guidelines for Bounce Bash.
  Use when designing, reviewing, extending or improving maps, sectors, platform layouts, biome transitions,
  environmental assets and gameplay readability.
---

# Bounce Bash — Map Design & Visual Integration Guide

This skill is the **mandatory entry point** for all Bounce Bash level design, sector layout, environmental art, and map review work.

---

## 1. Skill Conflict Resolution & Precedence

When multiple skills or defaults apply, follow this strict precedence order (highest to lowest):

1. **Bounce Bash project instructions** (`AGENTS.md`, active user rules, task contract).
2. **Official GDD v1.0.1 & approved Design Decisions / Change Notes**.
3. **`bounce-bash-map-design`** (this project-specific skill).
4. **General `level-design`** (`Scouten2/LevelDesignSkill` — spatial craft, pacing, reachability checks).
5. **Specialized presentation & critique skills** (load selectively on demand only when relevant):
   - `create-game-assets` — OPP visual consistency, sprite/tileset audit, palette & nearest-neighbor integrity.
   - `game-feel` — juice/feedback layering (shake, hit-stop, easing) without altering simulation.
   - `game-ui-ux` — HUD/menu layout, anchors, scaling, focus, event-driven UI (overrides generic web/app UI skills such as `ui-ux-pro-max` for Bounce Bash game UI).
   - `godot-animation` — `AnimationPlayer`, `AnimationTree`, `AnimatedSprite2D`, `Tween` patterns for Godot 4.7 C#/GDScript.
   - `camera-systems` — framing and smoothing concepts adapted strictly to Bounce Bash camera rules.
   - `game-design-reality-check` — challenging unsupported design assumptions and validating risk–reward balance.
6. **General agent defaults.**

**Selective loading rule:** Start with `bounce-bash-map-design`, then read only the specialized skill(s) required by the task. Never inject all skills into every task, and never create duplicate copies of shared skills.

---

## 2. Authoritative Design References

Prioritize references in this exact order:

1. **Official GDD v1.0.1:** https://drive.google.com/file/d/1tFJzcdz5OQjMLWzIClyS6i7d7TXebLyJ/view
2. **Approved Change Notes & Decision Log:** https://docs.google.com/document/d/11SLkObWm55FunmmN5w7y487eZ-k8U3bn/edit
3. **Approved Map Design documents** (e.g., standardized Map Design Language / ASS2 Map Design specs).
4. **Latest accepted map and visual implementation** in the repository (`src/Core/ModuleCatalog.cs`, `src/Game/LevelBuilder.cs`).
5. **General external level design skills** (`level-design`, `game-design-reality-check`, etc.).

**Rules:**
- Do NOT allow generic skills to override project-specific GDD or Change Note decisions.
- Do NOT treat outdated repository Markdown documents as authoritative without verifying against the official GDD and Change Notes. If an external Google Doc/Drive source is inaccessible during a task, record the blocker explicitly and do not claim full compliance.

---

## 3. Project Baseline

- **Repository:** `nbThien0101/BounceBash`
- **Gameplay reference:**
  - Branch: `thang/m2-camera-lan-bot`
  - Reviewed commit: `97f27a4cf22720455796d454d3576567846a529d`
- **Visual & map reference:**
  - Branch: `thien`
  - Reviewed commit: `a09b22b92d7f77519738d897b4287847d6b43991`
- **Integration branch (when active):** `integration/gdd-v1.0.1`

Always inspect the latest accepted implementation in the active workspace/remote before performing map design tasks. Do NOT permanently assume that the reviewed commits above remain the latest versions.

---

## 4. Map Design Constraints (GDD v1.0.1)

Enforce these approved structural specifications:

- **Viewport:** `640 × 360 px`
- **Tile:** `16 × 16 px`
- **Chunk:** `640 × 320 px` (`40 × 20` tiles)
- **Sector:** `640 × 1280 px` (`40 × 80` tiles)
- **Sector structure:** `Entry + Challenge 1 + Challenge 2 + Exit`
- **Full map:** 3 sectors (`3840 px` total height)
- **Module pool (5 modules):** `Forest0`, `Forest1`, `Mountain0`, `Mountain1`, `Temple0`
- **Map combinations:**
  - **Combination A:** `Forest0 → Mountain1 → Temple0`
  - **Combination B:** `Mountain0 → Forest1 → Temple0`

### Platform & Tile Semantics

Verify all platform tags and behaviors against official design documentation before placing or editing blocks:

| Code | Semantic | Notes |
|---|---|---|
| `E` | Entry | Sector entry landing / spawn gateway (`RespawnMargin` safe). |
| `X` | Exit | Sector exit ledge chaining cleanly into next sector's `E`. |
| `R` | Rest | Breathing space / pacing relief ledge; never turns into an inescapable choke point. |
| `F` | Recovery ledge | Rescue/recovery catch ledge (`respawn = true` rules per GDD). |
| `W` | Bounce wall | Side rebound surface (`RestitutionWall = 0.72`, `MinWallBounce = 65 px/s`). |
| `C` | Ceiling bounce | Overhead barrier/rebound surface (`RestitutionCeiling = 0.45`) and Roof Cap. |
| `L` | Low-friction platform | Slippery ice surface (`SurfaceKind.Slick`, `SlickDeceleration = 280 px/s²`). |
| `T` | Collapsing platform | Timed trap (`CollapseTriggerDelay = 1.5s`, `CollapseInactiveDuration = 4.0s`, `CollapseRestoreWarning = 0.5s`). |
| `G` | Goal | Summit GoalZone (`GoalHoldTime = 10s`, Solo Elixir target / Versus hold zone). |

Do NOT introduce unapproved platform types or gameplay mechanics.

---

## 5. Level Design Quality Guidelines

When designing or reviewing a map, evaluate all six pillars:

1. **Spatial composition**
   - Avoid repetitive left–right zig-zag layouts.
   - Create meaningful spatial variation (bank shots off `W`, ceiling clears under `C`, stepped climbs, overhangs).
   - Use vertical space intentionally (line-of-sight previews of Exit/Goal/items, risk–reward height drops).
   - Maintain clear route hierarchy and readable sightlines.
   - Avoid excessive empty dead space and unnecessary platform clutter.

2. **Difficulty progression**
   - Introduce mechanics safely before demanding mastery (`Teach → Develop → Twist → Conclude`).
   - Alternate tension and relief (`R` ledges between high-commitment sequences).
   - Avoid abrupt difficulty spikes.
   - Distinguish **Tier 0** (Forest0 / Mountain0 introductory flow) from **Tier 1** (Forest1 / Mountain1 escalating challenge) and Temple climax (`Temple0`).

3. **Route diversity**
   - Provide meaningful alternate routes where appropriate (speed/risk vs. safer recovery or item detour).
   - Avoid fake branches that differ only visually with identical affordances and timing.
   - Place optional items (Kinetic Nullifier, Direction Lock, Recovery) away from compulsory routes when intended as risk–reward detours.
   - Verify alternate routes stay viable and relevant in multiplayer encounters.

4. **Multiplayer fairness**
   - Prevent unavoidable body-blocking and mandatory single-platform bottlenecks without escape or bypass options.
   - Provide sufficient landing width/margins for multi-player collisions and knockback recovery.
   - Create fair opportunities for contest, recovery, and counterplay (including `BotBrain` navigation and PvP GoalZone contestation).
   - Evaluate leader advantage versus trailing-player catch-up opportunities (`PendingRespawn`, anti-elevator rules, camera band visibility).

5. **Recovery**
   - Place `F` ledges strategically beneath high-risk jumps to cushion failure without granting free vertical bypasses.
   - Provide viable return routes from recovery ledges back onto main progression.
   - Prevent respawn exploits and anti-elevator violations (`LastGroundedY` / `RespawnMargin = 48 px`).
   - Avoid unrecoverable traps or softlocks outside intended fall-off HP loss.

6. **Physics feasibility**
   - **Always** use canonical C# gameplay physics (`src/Core/Climber.cs`, `JumpController.cs`, `ChargeCurve.cs`, `NavGraph.SimulateLanding`, `Tuning.GddPreset()`) as the source of player metrics—**never** generic platformer jump formulas when they differ.
   - Validate jump distances, charge ratios (Min–Max–Min cycle, `0.6s` up / `0.6s` down), landing margins (contiguous valid charge-tick windows), horizontal inertia carry-over, and wall/ceiling bounce trajectories at 60 Hz (`Dt = 1/60s`).
   - **Never** modify `Tuning` physics parameters solely to make a poorly spaced map reachable.

---

## 6. Environmental Art Direction (Open Pixel Project Baseline)

Preserve the Open Pixel Project (OPP) visual baseline and Godot presentation pipeline (`src/Game/LevelBuilder.cs`):

- **Repository asset locations** (logical GDD `Assets/Sprites/...` paths map to lowercase paths in repo):
  - `assets/sprites/backgrounds/` (`bg_jungle.png`, `bg_mountain.png`, `bg_temple.png`)
  - `assets/sprites/tilesets/opp/` (`tile_jungle_*`, `tile_castle_grey.png`, `tile_temple.png`)
  - `assets/sprites/props/opp/` (`tile_jungle_tree_dark.png`, `tile_jungle_plants_objects.png`, `tile_cave_bg_crystal.png`)
  - `assets/sprites/tilesets/opp_platform_kits.png`
  - `assets/sprites/tilesets/opp_wall_kits.png`
- **Visual integrity rules:**
  - Preserve pixel-art proportions, `640 × 360` logical viewport (`canvas_items` stretch, `keep` aspect), nearest-neighbor filtering (`default_texture_filter=0`), consistent palette/outline treatment, and 3-slice platform rendering.
  - Keep distinct biome identities, unified sector gateways (`E`/`X` seams), atmospheric transitions, and clear separation between background, gameplay layer, and foreground.
  - **Forest (`Forest0`, `Forest1`):** Moss, vegetation, wooden structures, emerald atmosphere. **Do NOT turn normal platforms into slippery (`L`) gameplay surfaces merely because moss is drawn on them.**
  - **Mountain (`Mountain0`, `Mountain1`):** Bare rock, crystals, cold atmosphere, clearly readable slippery `L` surfaces (distinct frost/sheen + brake-lip seams with normal/rough blocks when designed). Use environmental composition to communicate elevation and exposure.
  - **Temple (`Temple0`):** Ancient architectural structures, gold accents, ceremonial spaces, summit climax. Keep unmistakable visual contrast between solid stone platforms and collapsing `T` traps.
  - **Decorative props must NOT create gameplay collisions** unless explicitly specified by approved map data.
  - Do NOT replace OPP assets with greybox blocks, primitive shapes, AI-generated replacements, or unrelated packs. Reuse existing OPP tilesets/props creatively before proposing any new asset.

---

## 7. Sector Expansion Guidelines

- **Known discrepancy note:** Legacy reviewed maps used `640 × 720 px` sectors while GDD v1.0.1 specifies `640 × 1280 px` sectors (with Challenge 1 + Challenge 2 between Entry and Exit). Inspect `src/Core/ModuleCatalog.cs` on `integration/gdd-v1.0.1` first to see which sectors are already at `1280 px` and which chunks still remain pending or partially expanded.
- When extending or expanding any sector toward full `640 × 1280 px` compliance:
  1. Preserve the latest approved OPP visual identity and valid existing chunk geometry.
  2. Preserve unified sector seams (`Exit -> Entry` reachability across Combination A and Combination B).
  3. Add meaningful gameplay challenges (distinct verbs, route choices, pacing), never filler platforms.
  4. Do NOT uniformly stretch existing chunk geometry or non-uniformly stretch pixel-art backgrounds.
  5. Recalculate seam anchors, item anchors, respawn candidates, and `NavGraph` metadata (`LevelValidator` / `DraftChunkQaQcTests`).
  6. Validate every leg with canonical 60 Hz physics simulation (`NavGraph.SimulateLanding`).
  7. Preserve the Temple summit (`G`) and `ROOF_CAP` geometry/ceiling rules.

*(Note: Do NOT perform sector expansion during pure review or skill configuration tasks unless explicitly requested.)*

---

## 8. Design Review Output Format

Whenever this skill is invoked for a map design or level review, structure the output to include:

1. **Current map assessment**
2. **Strengths worth preserving**
3. **Identified design problems**
4. **Proposed improvements**
5. **Before/after layout concepts** (ASCII grid, coordinates, or Mermaid graph where useful)
6. **Expected gameplay impact** (Solo, Versus multiplayer, Bot navigation)
7. **Physics feasibility requirements** (exact px/tile distances, `SimulateLanding` margins, `Dt = 1/60`)
8. **GDD compliance assessment** (`MATCH` / `PARTIAL` / `MISMATCH` / `MISSING`)
9. **Potential regressions** (seams, camera band, anti-elevator respawn, FPS/HUD overlap)
10. **Decisions requiring user approval**

Always separate:
- **Visual-only improvements** (shaders, props, lighting cues, OPP slice choices)
- **Geometry changes** (platform bounds, gaps, seams, `F`/`W`/`C`/`L`/`T` placement)
- **Gameplay rule changes** (only as unimplemented proposals requiring user sign-off)

Prefer visual diagrams and annotated screenshots when available. Never state speculative jump feasibility as verified without running or checking `NavGraph.SimulateLanding` / `ModuleCatalogTests` / `DraftChunkQaQcTests`.

---

## 9. Safety & Scope Boundaries

External skills (`level-design`, `game-feel`, `camera-systems`, `game-ui-ux`, `godot-animation`, `create-game-assets`, `game-design-reality-check`) must **NEVER** automatically introduce or override Bounce Bash with:

- Coyote time
- Jump buffering
- Double jump
- Air control
- Wall climbing / wall-slide grips
- New movement abilities or cancel buttons (respect D-09 removal of cancel key)
- New power-ups beyond Kinetic Nullifier, Direction Lock, Recovery Buff
- Procedural generation
- Changes to HP, PendingRespawn, Ghost, or anti-elevator rules
- Changes to GoalZone capture or win conditions

Specific external-skill overrides for Bounce Bash:
- **`camera-systems`:** Bounce Bash uses a shared **High-water Mark** camera (leader tracking / Solo auto-scroll / Roof Cap), NOT standard centered deadzone follow or `Camera2D` per-player smoothing that can move downward.
- **`game-ui-ux`:** Maintain `640 × 360` logical resolution with `canvas_items` stretch and `keep` aspect (`project.godot`), keeping HUD inside the top `40 px` and item camera spawns at `camera.Top + 48f` or below.
- **`create-game-assets`:** Audit and extend using existing OPP pixel-art packs; do NOT generate AI replacements over CC0 OPP art.

Any feature outside approved GDD v1.0.1 remains a **proposal** until explicitly approved by the user. Never rewrite canonical `src/Core/` simulation systems during map-design tasks.
