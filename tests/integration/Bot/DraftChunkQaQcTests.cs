using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BounceBash.Core;
using Xunit;
using Xunit.Abstractions;

namespace BounceBash.Tests.Integration.Bot;

/// <summary>
/// 60 Hz real-Climber QA/QC suite verifying all 4 Challenge chunks from
/// Bounce_Bash_Draft_Rung_Nui_QAQC.pdf in both standalone greybox mode
/// (ModuleCatalog.BuildGreyboxChunk) and integrated 3840 px towers.
/// </summary>
public class DraftChunkQaQcTests
{
    private const float Dt = 1f / 60f;
    private readonly ITestOutputHelper _out;

    public DraftChunkQaQcTests(ITestOutputHelper output) => _out = output;

    private static int FindBlock(LevelData lvl, string tag)
    {
        int idx = lvl.Platforms.FindIndex(p => p.Tag == tag);
        Assert.True(idx >= 0, $"Missing block '{tag}' in {lvl.Id}");
        return idx;
    }

    private readonly record struct JumpSample(float StartX, int Dir, int Ticks, float LandX, bool WallBounced);

    private static List<JumpSample> SampleRealClimberLeg(
        Terrain terrain,
        Tuning t,
        int fromIdx,
        int toIdx,
        bool requireWallBounce = false)
    {
        var results = new List<JumpSample>();
        Block b = terrain.Blocks[fromIdx];
        float hw = t.ColliderWidth * 0.5f;
        int settle = (int)MathF.Ceiling(t.LandingRecovery / Dt) + 2;

        for (float x = MathF.Ceiling(b.Left + hw); x <= b.Right - hw; x += 4f)
        {
            if (terrain.FirstOverlap(x - hw, b.Top - t.ColliderHeight, x + hw, b.Top) >= 0) continue;
            foreach (int dir in new[] { -1, 1 })
            {
                for (int ticks = 4; ticks <= 36; ticks++)
                {
                    var c = new Climber(t, new Vector2(x, b.Top));
                    bool wallHit = false;
                    bool ceilHit = false;
                    c.WallBounced += _ => wallHit = true;

                    for (int s = 0; s < settle; s++) c.Step(InputFrame.None, terrain, Dt);
                    if (!c.Grounded) continue;

                    var hold = new InputFrame(dir < 0, dir > 0, true);
                    for (int k = 0; k < ticks; k++) c.Step(hold, terrain, Dt);
                    c.Step(hold with { Jump = false }, terrain, Dt);
                    if (c.Grounded) continue;

                    float prevVy = c.Velocity.Y;
                    for (int k = 0; k < 240; k++)
                    {
                        c.Step(InputFrame.None, terrain, Dt);
                        if (!c.Grounded && c.Velocity.Y > prevVy + t.Gravity * Dt + 5f)
                            ceilHit = true;
                        prevVy = c.Velocity.Y;

                        if (c.Grounded)
                        {
                            Block tb = terrain.Blocks[c.GroundBlock];
                            bool fullCollider = c.Position.X - hw >= tb.Left && c.Position.X + hw <= tb.Right;
                            if (c.GroundBlock == toIdx && fullCollider && !ceilHit && (!requireWallBounce || wallHit))
                                results.Add(new JumpSample(x, dir, ticks, c.Position.X, wallHit));
                            break;
                        }
                        if (c.Position.Y > terrain.Height + 64f) break;
                    }
                }
            }
        }
        return results;
    }

    private static bool ExecuteContinuousChain(
        Terrain terrain,
        Tuning t,
        float startX,
        int startBlockIdx,
        IReadOnlyList<(int TargetIdx, bool RequireWall)> hops,
        out string trace)
    {
        var c = new Climber(t, new Vector2(startX, terrain.Blocks[startBlockIdx].Top));
        int settle = (int)MathF.Ceiling(t.LandingRecovery / Dt) + 2;
        for (int s = 0; s < settle; s++) c.Step(InputFrame.None, terrain, Dt);
        var parts = new List<string>();

        foreach (var (targetIdx, reqWall) in hops)
        {
            // Wait out any remaining horizontal slide & landing recovery before choosing next jump
            for (int w = 0; w < 60 && MathF.Abs(c.Velocity.X) > 1f; w++)
                c.Step(InputFrame.None, terrain, Dt);

            int launchBlk = c.GroundBlock;
            var samples = SampleRealClimberLeg(terrain, t, launchBlk, targetIdx, reqWall);
            if (samples.Count == 0)
            {
                // If character passively slid onto a flush neighbor (e.g. L -> H brake lip), walk back onto the neighbor block
                Block curB = terrain.Blocks[c.GroundBlock];
                for (int adj = 0; adj < terrain.Blocks.Count && samples.Count == 0; adj++)
                {
                    if (adj == c.GroundBlock || !terrain.Blocks[adj].Standable) continue;
                    Block ab = terrain.Blocks[adj];
                    if (MathF.Abs(ab.Top - curB.Top) < 0.1f && (MathF.Abs(ab.Right - curB.Left) < 0.5f || MathF.Abs(ab.Left - curB.Right) < 0.5f))
                    {
                        var adjSamples = SampleRealClimberLeg(terrain, t, adj, targetIdx, reqWall);
                        if (adjSamples.Count > 0)
                        {
                            launchBlk = adj;
                            samples = adjSamples;
                        }
                    }
                }
            }
            if (samples.Count == 0)
            {
                trace = string.Join(" -> ", parts) + $" -> FAIL({targetIdx})";
                return false;
            }

            // Pick the takeoff X on current block with the largest tick window (tie-break closest to c.Position.X)
            float bestX = samples
                .GroupBy(s => s.StartX)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => MathF.Abs(g.Key - c.Position.X))
                .First().Key;

            // Walk to within 2 px of bestX using realistic early release (stopDist = v^2 / (2*decel)) so Slick surfaces don't overshoot edges
            for (int w = 0; w < 240 && MathF.Abs(c.Position.X - bestX) > 2.0f; w++)
            {
                int walkDir = Math.Sign(bestX - c.Position.X);
                float decel = c.Surface == SurfaceKind.Slick ? t.SlickDeceleration : t.GroundDeceleration;
                float stopDist = (c.Velocity.X * c.Velocity.X) / (2f * decel);
                bool coast = MathF.Sign(c.Velocity.X) == walkDir && MathF.Abs(c.Position.X - bestX) <= stopDist;
                c.Step(coast ? InputFrame.None : new InputFrame(walkDir < 0, walkDir > 0, false), terrain, Dt);
            }
            for (int w = 0; w < 60 && (MathF.Abs(c.Velocity.X) > 1f || w < settle); w++)
                c.Step(InputFrame.None, terrain, Dt);

            // Verify a valid jump from the actual settled X (real controller window check)
            JumpSample chosen = default;
            int foundTicks = 0;
            var bestGroup = samples.Where(s => MathF.Abs(s.StartX - bestX) < 0.1f).OrderBy(s => s.Ticks).ToList();
            int midIdx = bestGroup.Count / 2;
            for (int offset = 0; offset < bestGroup.Count && foundTicks == 0; offset++)
            {
                int idx = offset % 2 == 0 ? midIdx + offset / 2 : midIdx - (offset + 1) / 2;
                if (idx < 0 || idx >= bestGroup.Count) continue;
                var cand = bestGroup[idx];
                var probe = new Climber(t, new Vector2(c.Position.X, terrain.Blocks[c.GroundBlock].Top));
                for (int s = 0; s < settle; s++) probe.Step(InputFrame.None, terrain, Dt);
                bool pWall = false, pCeil = false;
                probe.WallBounced += _ => pWall = true;
                var ph = new InputFrame(cand.Dir < 0, cand.Dir > 0, true);
                for (int k = 0; k < cand.Ticks; k++) probe.Step(ph, terrain, Dt);
                probe.Step(ph with { Jump = false }, terrain, Dt);
                float pvy = probe.Velocity.Y;
                for (int k = 0; k < 240 && !probe.Grounded; k++)
                {
                    probe.Step(InputFrame.None, terrain, Dt);
                    if (!probe.Grounded && probe.Velocity.Y > pvy + t.Gravity * Dt + 5f) pCeil = true;
                    pvy = probe.Velocity.Y;
                }
                if (probe.Grounded && probe.GroundBlock == targetIdx && !pCeil && (!reqWall || pWall))
                {
                    chosen = cand;
                    foundTicks = cand.Ticks;
                }
            }
            if (foundTicks == 0) chosen = bestGroup[midIdx];

            var hold = new InputFrame(chosen.Dir < 0, chosen.Dir > 0, true);
            for (int k = 0; k < chosen.Ticks; k++) c.Step(hold, terrain, Dt);
            c.Step(hold with { Jump = false }, terrain, Dt);
            for (int k = 0; k < 240 && !c.Grounded; k++) c.Step(InputFrame.None, terrain, Dt);

            if (!c.Grounded || c.GroundBlock != targetIdx)
            {
                trace = string.Join(" -> ", parts) + $" -> LAND_MISS(got={c.GroundBlock}, exp={targetIdx})";
                return false;
            }
            parts.Add($"blk{c.GroundBlock}(x={chosen.StartX:0},d={(chosen.Dir > 0 ? "R" : "L")},t={chosen.Ticks})");
        }

        trace = string.Join(" -> ", parts);
        return true;
    }

    [Fact]
    public void Greybox_AllFourChunks_VerifyAll29LegsAndContinuousRoutesAt60Hz()
    {
        var t = Tuning.GddPreset();

        // 1. Forest0 (7 legs)
        var f0 = ModuleCatalog.BuildGreyboxChunk("Forest0");
        var tf0 = Terrain.FromLevel(f0);
        int f0E = FindBlock(f0, "C1_E"), f0S = FindBlock(f0, "C1_S"), f0R = FindBlock(f0, "C1_R"),
            f0X = FindBlock(f0, "C1_X"), f0B = FindBlock(f0, "C1_B"), f0I = FindBlock(f0, "B1_ITEM"),
            f0F = FindBlock(f0, "C1_F");
        foreach (var (lbl, a, b) in new[] { ("E->S", f0E, f0S), ("S->R", f0S, f0R), ("R->X", f0R, f0X), ("E->B", f0E, f0B), ("B->I", f0B, f0I), ("I->R", f0I, f0R), ("F->E", f0F, f0E) })
        {
            var s = SampleRealClimberLeg(tf0, t, a, b);
            Assert.NotEmpty(s);
            _out.WriteLine($"[Forest0] {lbl}: {s.Count} samples (e.g. x={s[0].StartX:0}, dir={s[0].Dir}, ticks={s[0].Ticks} -> landX={s[0].LandX:0.0})");
        }
        Assert.True(ExecuteContinuousChain(tf0, t, f0.Spawn.X * 16f, f0E, new[] { (f0S, false), (f0R, false), (f0X, false) }, out string trF0Main), trF0Main);
        Assert.True(ExecuteContinuousChain(tf0, t, f0.Spawn.X * 16f, f0E, new[] { (f0B, false), (f0I, false), (f0R, false), (f0X, false) }, out string trF0Alt), trF0Alt);
        _out.WriteLine($"[Forest0 Chains] Main: {trF0Main} | Item: {trF0Alt}");

        // 2. Mountain1 (8 legs + B->K barrier check)
        var m1 = ModuleCatalog.BuildGreyboxChunk("Mountain1");
        var tm1 = Terrain.FromLevel(m1);
        int m1E = FindBlock(m1, "C1_E"), m1A = FindBlock(m1, "C1_A"), m1B = FindBlock(m1, "C1_B"),
            m1R = FindBlock(m1, "C1_R"), m1X = FindBlock(m1, "C1_X"), m1K = FindBlock(m1, "C1_K"),
            m1L = FindBlock(m1, "C1_L"), m1F = FindBlock(m1, "C1_F");
        foreach (var (lbl, a, b) in new[] { ("E->A", m1E, m1A), ("A->B", m1A, m1B), ("B->R", m1B, m1R), ("R->X", m1R, m1X), ("E->K", m1E, m1K), ("K->L", m1K, m1L), ("L->X", m1L, m1X), ("F->K", m1F, m1K) })
        {
            var s = SampleRealClimberLeg(tm1, t, a, b);
            Assert.NotEmpty(s);
            _out.WriteLine($"[Mountain1] {lbl}: {s.Count} samples (e.g. x={s[0].StartX:0}, dir={s[0].Dir}, ticks={s[0].Ticks} -> landX={s[0].LandX:0.0})");
        }
        Assert.True(ExecuteContinuousChain(tm1, t, m1.Spawn.X * 16f, m1E, new[] { (m1A, false), (m1B, false), (m1R, false), (m1X, false) }, out string trM1Main), trM1Main);
        Assert.True(ExecuteContinuousChain(tm1, t, m1.Spawn.X * 16f, m1E, new[] { (m1K, false), (m1L, false), (m1X, false) }, out string trM1Alt), trM1Alt);
        _out.WriteLine($"[Mountain1 Chains] Left: {trM1Main} | Right(K-L-X): {trM1Alt}");

        // 3. Mountain0 (6 legs incl. A -> W -> R bounce)
        var m0 = ModuleCatalog.BuildGreyboxChunk("Mountain0");
        var tm0 = Terrain.FromLevel(m0);
        int m0E = FindBlock(m0, "C1_E"), m0A = FindBlock(m0, "C1_A"), m0R = FindBlock(m0, "C1_R"),
            m0B = FindBlock(m0, "C1_B"), m0X = FindBlock(m0, "C1_X"), m0F = FindBlock(m0, "C1_F");
        foreach (var (lbl, a, b, wb) in new[] { ("E->B", m0E, m0B, false), ("B->R", m0B, m0R, false), ("R->X", m0R, m0X, false), ("E->A", m0E, m0A, false), ("A->W->R", m0A, m0R, true), ("F->A", m0F, m0A, false) })
        {
            var s = SampleRealClimberLeg(tm0, t, a, b, wb);
            Assert.NotEmpty(s);
            _out.WriteLine($"[Mountain0] {lbl}: {s.Count} samples (e.g. x={s[0].StartX:0}, dir={s[0].Dir}, ticks={s[0].Ticks}, wall={s[0].WallBounced} -> landX={s[0].LandX:0.0})");
        }
        Assert.True(ExecuteContinuousChain(tm0, t, m0.Spawn.X * 16f, m0E, new[] { (m0B, false), (m0R, false), (m0X, false) }, out string trM0Main), trM0Main);
        Assert.True(ExecuteContinuousChain(tm0, t, m0.Spawn.X * 16f, m0E, new[] { (m0A, false), (m0R, true), (m0X, false) }, out string trM0Wall), trM0Wall);
        _out.WriteLine($"[Mountain0 Chains] B-R-X: {trM0Main} | A-W-R-X: {trM0Wall}");

        // 4. Forest1 (8 legs + B->J cross option)
        var f1 = ModuleCatalog.BuildGreyboxChunk("Forest1");
        var tf1 = Terrain.FromLevel(f1);
        int f1E = FindBlock(f1, "C1_E"), f1A = FindBlock(f1, "C1_A"), f1B = FindBlock(f1, "C1_B"),
            f1D = FindBlock(f1, "B2_ITEM"), f1X = FindBlock(f1, "C1_X"), f1K = FindBlock(f1, "C1_K"),
            f1J = FindBlock(f1, "P1_AMBUSH"), f1F = FindBlock(f1, "C1_F");
        foreach (var (lbl, a, b) in new[] { ("E->A", f1E, f1A), ("A->B", f1A, f1B), ("B->D", f1B, f1D), ("D->X", f1D, f1X), ("B->J", f1B, f1J), ("E->K", f1E, f1K), ("K->J", f1K, f1J), ("J->X", f1J, f1X), ("F->E", f1F, f1E) })
        {
            var s = SampleRealClimberLeg(tf1, t, a, b);
            Assert.NotEmpty(s);
            _out.WriteLine($"[Forest1] {lbl}: {s.Count} samples (e.g. x={s[0].StartX:0}, dir={s[0].Dir}, ticks={s[0].Ticks} -> landX={s[0].LandX:0.0})");
        }
        Assert.True(ExecuteContinuousChain(tf1, t, f1.Spawn.X * 16f, f1E, new[] { (f1A, false), (f1B, false), (f1D, false), (f1X, false) }, out string trF1Loop), trF1Loop);
        Assert.True(ExecuteContinuousChain(tf1, t, f1.Spawn.X * 16f, f1E, new[] { (f1K, false), (f1J, false), (f1X, false) }, out string trF1Short), trF1Short);
        _out.WriteLine($"[Forest1 Chains] WideLoop(A-B-D-X): {trF1Loop} | Shortcut(K-J-X): {trF1Short}");
    }

    [Fact]
    public void Mountain1_SlickPlusBrakeLipH_Stops1SecondSlideOffAndAllowsKToLToXChain()
    {
        var t = Tuning.GddPreset();

        // Build Mountain1 greybox (5 slick L + 2 normal H) vs 7-tile all-slick variant
        var lhLevel = ModuleCatalog.BuildGreyboxChunk("Mountain1");
        var tLH = Terrain.FromLevel(lhLevel);
        int kIdx = FindBlock(lhLevel, "C1_K");
        int lIdx = FindBlock(lhLevel, "C1_L");
        int hIdx = FindBlock(lhLevel, "C1_H");
        int xIdx = FindBlock(lhLevel, "C1_X");
        int cIdx = FindBlock(lhLevel, "C1_C");
        int bIdx = FindBlock(lhLevel, "C1_B");

        var blocksAllSlick = lhLevel.Platforms.Where(p => p.Tag != "C1_H").Select(p =>
            p.Tag == "C1_L"
                ? new PlatformData { X = p.X, Y = p.Y, W = 7f, H = p.H, Kind = p.Kind, Surface = SurfaceKind.Slick, Respawn = p.Respawn, Tag = "C1_L" }
                : p).ToList();
        var allSlickLvl = new LevelData
        {
            Id = lhLevel.Id + "_all_slick",
            TileSize = lhLevel.TileSize,
            WidthTiles = lhLevel.WidthTiles,
            HeightTiles = lhLevel.HeightTiles,
            Platforms = blocksAllSlick,
        };
        var tAllSlick = Terrain.FromLevel(allSlickLvl);
        int kAll = FindBlock(allSlickLvl, "C1_K");
        int lAll = FindBlock(allSlickLvl, "C1_L");

        static (int TotalLanded, int FellWithin1Sec) MeasureSlideOff(Terrain terrain, Tuning tuning, int k, HashSet<int> ledgeIds)
        {
            Block kb = terrain.Blocks[k];
            float hw = tuning.ColliderWidth * 0.5f;
            int settle = (int)MathF.Ceiling(tuning.LandingRecovery / Dt) + 2;
            int landedTotal = 0, fellOff = 0;

            for (float x = MathF.Ceiling(kb.Left + hw); x <= kb.Right - hw; x += 4f)
            {
                for (int ticks = 4; ticks <= 36; ticks++)
                {
                    var c = new Climber(tuning, new Vector2(x, kb.Top));
                    for (int s = 0; s < settle; s++) c.Step(InputFrame.None, terrain, Dt);
                    var hold = new InputFrame(false, true, true);
                    for (int i = 0; i < ticks; i++) c.Step(hold, terrain, Dt);
                    c.Step(hold with { Jump = false }, terrain, Dt);

                    for (int i = 0; i < 120; i++)
                    {
                        c.Step(InputFrame.None, terrain, Dt);
                        if (c.Grounded)
                        {
                            if (ledgeIds.Contains(c.GroundBlock))
                            {
                                landedTotal++;
                                bool stayed = true;
                                for (int idle = 0; idle < 60; idle++)
                                {
                                    c.Step(InputFrame.None, terrain, Dt);
                                    if (!c.Grounded || !ledgeIds.Contains(c.GroundBlock)) stayed = false;
                                }
                                if (!stayed) fellOff++;
                            }
                            break;
                        }
                    }
                }
            }
            return (landedTotal, fellOff);
        }

        var (nSlick, fellSlick) = MeasureSlideOff(tAllSlick, t, kAll, new HashSet<int> { lAll });
        var (nLH, fellLH) = MeasureSlideOff(tLH, t, kIdx, new HashSet<int> { lIdx, hIdx });
        _out.WriteLine($"Mountain1 1s release slide-off: 7-tile ALL SLICK = {fellSlick}/{nSlick}, 5L+2H = {fellLH}/{nLH}");

        Assert.True(nSlick > 0 && nLH > 0);
        Assert.True(fellSlick > nSlick / 2, $"Expected majority of 7-tile all-slick landings to slide off within 1s ({fellSlick}/{nSlick})");
        Assert.Equal(0, fellLH);

        // PDF Page 6 exact repro chain: K (x=400, 30 ticks R) -> L -> turn Left 1 tick -> 33 ticks L -> X
        var cr = new Climber(t, new Vector2(400f, lhLevel.Platforms[kIdx].Y * 16f));
        for (int s = 0; s < 6; s++) cr.Step(InputFrame.None, tLH, Dt);
        for (int i = 0; i < 30; i++) cr.Step(new InputFrame(false, true, true), tLH, Dt);
        cr.Step(new InputFrame(false, true, false), tLH, Dt);
        for (int i = 0; i < 120 && !cr.Grounded; i++) cr.Step(InputFrame.None, tLH, Dt);
        Assert.Equal(lIdx, cr.GroundBlock);
        for (int i = 0; i < 4; i++) cr.Step(InputFrame.None, tLH, Dt); // clear 0.05s landing recovery
        cr.Step(new InputFrame(true, false, false), tLH, Dt); // hold Left 1 tick
        for (int i = 0; i < 33; i++) cr.Step(new InputFrame(true, false, true), tLH, Dt);
        cr.Step(new InputFrame(true, false, false), tLH, Dt);
        for (int i = 0; i < 120 && !cr.Grounded; i++) cr.Step(InputFrame.None, tLH, Dt);
        Assert.Equal(xIdx, cr.GroundBlock);

        // C barrier check: B -> K is heavily blocked by C vs without C
        var withC = SampleRealClimberLeg(tLH, t, bIdx, kIdx);
        var noCBlocks = lhLevel.Platforms.Where(p => p.Tag != "C1_C").ToList();
        var noCLvl = new LevelData { Id = "no_c", TileSize = 16, WidthTiles = 40, HeightTiles = 23, Platforms = noCBlocks };
        var withoutC = SampleRealClimberLeg(Terrain.FromLevel(noCLvl), t, bIdx, kIdx);
        _out.WriteLine($"Mountain1 C barrier B->K: with C={withC.Count}, without C={withoutC.Count}");
        Assert.True(withoutC.Count > withC.Count * 5);
    }

    [Theory]
    [InlineData("Forest0", 0)]
    [InlineData("Mountain1", 0)]
    [InlineData("Mountain0", 0)]
    [InlineData("Forest1", 0)]
    [InlineData("Forest0", 1)]
    [InlineData("Forest1", 3)]
    public void Bot_ClimbsAndCompletesGreyboxChunk_SoloAndContestedVersus(string chunkId, int extraBots)
    {
        var level = ModuleCatalog.BuildGreyboxChunk(chunkId);
        var t = Tuning.GddPreset() with { SoloScrollSpeed = 0f, BotChargeJitterTicks = 0, GoalHoldTime = 1.5f };
        var mode = extraBots == 0 ? MatchMode.Solo : MatchMode.Versus;
        var roster = new PlayerSlot[1 + extraBots];
        for (int i = 0; i < roster.Length; i++) roster[i] = new PlayerSlot($"BOT{i + 1}", true);

        var m = new Core.Match(level, t, mode, roster, 360f, seed: 7);
        var graph = NavGraph.Build(m.Terrain, t, Dt);
        var brains = new BotBrain[roster.Length];
        for (int i = 0; i < roster.Length; i++) brains[i] = new BotBrain(graph, m, i, new Random(17 + i));
        var inputs = new InputFrame[roster.Length];

        int maxTicks = extraBots == 0 ? 60 * 35 : 60 * 60;
        int ticks = 0;
        for (; ticks < maxTicks && !m.IsOver; ticks++)
        {
            for (int i = 0; i < roster.Length; i++) inputs[i] = brains[i].Think(Dt);
            m.Tick(inputs, Dt);
        }

        _out.WriteLine($"Greybox {chunkId} ({roster.Length} bots): outcome={m.Outcome}, winner={m.WinnerIndex}, ticks={ticks} ({ticks / 60f:0.0}s)");
        Assert.Equal(OutcomeKind.Win, m.Outcome);
    }

    [Theory]
    [InlineData(MapCombination.CombinationA)]
    [InlineData(MapCombination.CombinationB)]
    public void IntegratedFullTowers_PreserveDraftSeamConnectionsAndOpenHeadroom(MapCombination combo)
    {
        var level = ModuleCatalog.BuildTower(combo, seed: 2026, out _);
        var t = Tuning.GddPreset();
        var terrain = Terrain.FromLevel(level);
        var graph = NavGraph.Build(terrain, t, Dt);
        var goalRect = (level.Goal.X * 16f, level.Goal.Y * 16f, (level.Goal.X + level.Goal.W) * 16f, (level.Goal.Y + level.Goal.H) * 16f);
        var reach = graph.ReachableTo(b => graph.IsGoalBlock(b, goalRect));

        // Every C1_E, C1_X, and C1_F in Sector 0 and Sector 1 must reach Goal cleanly and have open headroom above C1_X
        for (int i = 0; i < level.Platforms.Count; i++)
        {
            var p = level.Platforms[i];
            if (p.Tag is "C1_E" or "C1_X" or "C1_F")
                Assert.Contains(i, reach);

            if (p.Tag == "C1_X")
            {
                float x0 = p.X * 16f;
                float x1 = (p.X + p.W) * 16f;
                float yTop = p.Y * 16f;
                Assert.True(terrain.FirstOverlap(x0 + 2f, yTop - t.ColliderHeight, x1 - 2f, yTop) < 0,
                    $"{combo}: C1_X headroom blocked at tile ({p.X},{p.Y})");
            }
        }
    }
}
