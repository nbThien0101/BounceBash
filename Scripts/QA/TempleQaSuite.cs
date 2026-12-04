using System;
using System.Collections.Generic;
using System.Linq;
using BounceBash.AI;
using BounceBash.Audio;
using BounceBash.Camera;
using BounceBash.Core;
using BounceBash.Gameplay;
using BounceBash.Level;
using BounceBash.Player;
using BounceBash.UI;
using Godot;

namespace BounceBash.QA;

/// <summary>
/// Automated Headless QA Suite for TV3 Deliverables (ASS2 Section 5 M-T-QA + Section 8 + GDD v1.0.1):
/// Runs inside real Godot 4.7 physics & scene tree to verify:
/// 1. Temple Roof Cap & HUD non-overlap framing (G, Elixir, S4, S3, F_L, F_R all inside locked 640x360 frame)
/// 2. GoalZone 2-4 player simulated positions: 10s hold, 2P/3P/4P contested pause, resume, leave reset, Solo instant win
/// 3. Collapsing Platform (T) lifecycle: Ready -> Triggered (1.5s) -> Collapsed (4.0s) -> Restoring (0.5s + overlap defer) -> Ready
/// 4. Cyclic Charge Min-Max-Min + No Straight Jump + Direction Lock cancel (D-08 & D-09)
/// 5. Real physics climb & return path from F_L -> S3_L -> S4_L -> GoalZone using BotController legal inputs ONLY
/// 6. Camera High-water Mark & Respawn Delay 0s + Ghost 1.0s verification (D-07)
/// </summary>
public partial class TempleQaSuite : Node2D
{
    private MapAssembler _map = null!;
    private GoalZone _goalZone = null!;
    private CameraRig _camera = null!;
    private ItemSystem _items = null!;
    private Node2D _playersRoot = null!;

    private int _passed;
    private int _failed;
    private bool _started;

    public override void _Ready()
    {
        _map = new MapAssembler { Name = "QaMap" };
        AddChild(_map);

        _goalZone = new GoalZone { Name = "QaGoalZone" };
        AddChild(_goalZone);

        _items = new ItemSystem { Name = "QaItems" };
        AddChild(_items);

        _camera = new CameraRig { Name = "QaCamera" };
        AddChild(_camera);

        _playersRoot = new Node2D { Name = "QaPlayers" };
        AddChild(_playersRoot);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_started)
        {
            return;
        }
        _started = true;

        GD.Print("=================================================================");
        GD.Print(" BOUNCE BASH — TV3 AUTOMATED QA SUITE (GDD v1.0.1 / ASS2 M-T-QA)");
        GD.Print("=================================================================");

        try
        {
            Test1_TempleRoofCapAndFraming();
            Test2_GoalZoneTwoToFourPositions();
            Test3_CollapsingPlatformLifecycle();
            Test4_CyclicChargeAndDirectionLockCancel();
            Test5_BotLegalPhysicsReturnClimbAndContest();
            Test6_RespawnDelayZeroAndGhostAndCameraHwm();
            Test7_Tv1ForestModulesAndAntiElevatorRespawn();
            Test8_Tv2MountainModulesAndAudioEngine();
            Test9_FullThreeSectorSeamlessTowerClimbs();
            Test10_MenuUiLayoutNoOverlapNoOverflow();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr($"[EXCEPTION] {ex}");
        }

        GD.Print("=================================================================");
        GD.Print($" QA SUMMARY: {_passed} PASSED, {_failed} FAILED");
        GD.Print("=================================================================");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private void AssertTrue(bool condition, string name, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print($"[PASS] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}"));
        }
        else
        {
            _failed++;
            GD.PrintErr($"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}"));
        }
    }

    private void ClearPlayers()
    {
        foreach (Node child in _playersRoot.GetChildren())
        {
            _playersRoot.RemoveChild(child);
            child.Free();
        }
    }

    private PlayerController SpawnTestPlayer(int slot, Vector2 pos, bool isBot = false)
    {
        var p = new PlayerController
        {
            Name = $"QaP{slot + 1}",
            SlotIndex = slot,
            PeerId = isBot ? -100 - slot : slot + 1,
            PlayerTag = $"P{slot + 1}",
            TagColor = GameSession.PlayerPalette[slot % 4],
            Gender = slot % 2 == 0 ? CharacterGender.Male : CharacterGender.Female,
            IsBot = isBot,
            GlobalPosition = pos
        };
        _playersRoot.AddChild(p);
        return p;
    }

    private void Test1_TempleRoofCapAndFraming()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        _camera.ResetCamera(0f, _map.TowerTopY);

        // Simulate Solo camera auto-scrolling far past the top to verify Roof Cap lock (D-05)
        ClearPlayers();
        var p1 = SpawnTestPlayer(0, _map.GoalZonePosition + new Vector2(0f, -20f));
        for (int i = 0; i < 600; i++)
        {
            _camera.UpdateCamera(0.1f, [p1], GameMode.SinglePlayer);
        }

        AssertTrue(_camera.IsAtRoofCap, "T1.1 Solo Camera locks cleanly at Roof Cap",
            $"TopEdgeY={_camera.TopEdgeY:0.0}, BottomEdgeY={_camera.BottomEdgeY:0.0}");

        float hudBottomY = _camera.TopEdgeY + 42f;
        float goalTopY = _goalZone.ZoneBoundsGlobal.Position.Y;
        float goalBottomY = _goalZone.ZoneBoundsGlobal.End.Y;

        AssertTrue(goalTopY >= hudBottomY, "T1.2 GoalZone box stays below 42px Top HUD at Roof Cap",
            $"GoalTopY={goalTopY:0.0} >= HudBottomY={hudBottomY:0.0}");

        // Verify both recovery ledges F_L & F_R and return ledges S3/S4 sit inside locked Roof Cap frame
        var templeMod = _map.ActiveModules[2];
        var flNode = templeMod.NavNodes.First(n => n.NodeId.EndsWith("_F_L"));
        var frNode = templeMod.NavNodes.First(n => n.NodeId.EndsWith("_F_R"));
        var s3lNode = templeMod.NavNodes.First(n => n.NodeId.EndsWith("_S3_L"));
        var s4lNode = templeMod.NavNodes.First(n => n.NodeId.EndsWith("_S4_L"));

        float safeBottom = _camera.BottomEdgeY - GameSession.Instance.Tuning.RespawnSafeMarginBottom;
        AssertTrue(
            flNode.GlobalPos.Y <= safeBottom && frNode.GlobalPos.Y <= safeBottom,
            "T1.3 Recovery ledges F_L & F_R sit inside Roof Cap safe margin",
            $"F_L.Y={flNode.GlobalPos.Y:0.0}, F_R.Y={frNode.GlobalPos.Y:0.0} <= SafeBottom={safeBottom:0.0}");

        AssertTrue(
            s3lNode.GlobalPos.Y > hudBottomY && s4lNode.GlobalPos.Y > hudBottomY && goalBottomY < _camera.BottomEdgeY,
            "T1.4 Full summit arena (G, S4, S3, F) simultaneously framed in Roof Cap",
            $"S3={s3lNode.GlobalPos.Y:0.0}, S4={s4lNode.GlobalPos.Y:0.0}, G={goalBottomY:0.0}");
    }

    private void Test2_GoalZoneTwoToFourPositions()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        Vector2 insideGoal = _map.GoalZonePosition;
        Vector2 outsideGoal = _map.GoalZonePosition + new Vector2(-160f, 58f);

        // 2.1 Solo immediate touch wins with no 10s hold timer (D-05)
        ClearPlayers();
        var soloP = SpawnTestPlayer(0, insideGoal);
        _goalZone.EvaluateGoalZone(0.016f, [soloP], GameMode.SinglePlayer);
        AssertTrue(_goalZone.Winner == soloP, "T2.1 Solo touches Elixir and wins immediately without hold timer");

        // 2.2 PvP 4-player GoalZone QA (D-01: 10.0s hold, contested pause, leave reset)
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();
        var p1 = SpawnTestPlayer(0, insideGoal + new Vector2(-20f, 0f));
        var p2 = SpawnTestPlayer(1, outsideGoal);
        var p3 = SpawnTestPlayer(2, outsideGoal + new Vector2(10f, 0f));
        var p4 = SpawnTestPlayer(3, outsideGoal + new Vector2(20f, 0f));
        var fourPlayers = new List<PlayerController> { p1, p2, p3, p4 };

        AssertTrue(Mathf.IsEqualApprox(p1.PersonalGoalTimer, 10.0f, 0.01f),
            "T2.2 Default GoalHoldTimeSeconds is 10.0s (GDD v1.0.1 D-01)",
            $"P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P1 holds alone for 3.0s -> 7.0s remaining
        for (int i = 0; i < 30; i++)
        {
            _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        }
        AssertTrue(!_goalZone.IsContested && _goalZone.CurrentHolder == p1 && Mathf.IsEqualApprox(p1.PersonalGoalTimer, 7.0f, 0.05f),
            "T2.3 Solo holder counts down from 10.0s to 7.0s",
            $"P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P2 enters -> CONTESTED (2 players), P1 timer pauses at 7.0s
        p2.GlobalPosition = insideGoal + new Vector2(20f, 0f);
        for (int i = 0; i < 20; i++)
        {
            _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        }
        AssertTrue(_goalZone.IsContested && _goalZone.ActiveOccupantCount == 2 && Mathf.IsEqualApprox(p1.PersonalGoalTimer, 7.0f, 0.05f),
            "T2.4 2-player CONTESTED pauses and preserves P1 progress",
            $"Occupants={_goalZone.ActiveOccupantCount}, P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P3 & P4 also enter -> 4-player CONTESTED, P1 timer still preserved at 7.0s
        p3.GlobalPosition = insideGoal + new Vector2(-40f, 0f);
        p4.GlobalPosition = insideGoal + new Vector2(40f, 0f);
        for (int i = 0; i < 15; i++)
        {
            _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        }
        AssertTrue(_goalZone.IsContested && _goalZone.ActiveOccupantCount == 4 && Mathf.IsEqualApprox(p1.PersonalGoalTimer, 7.0f, 0.05f),
            "T2.5 4-player CONTESTED pauses and preserves progress",
            $"Occupants={_goalZone.ActiveOccupantCount}, P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P2, P3, P4 leave -> P1 resumes countdown from 7.0s to 5.0s
        p2.GlobalPosition = outsideGoal;
        p3.GlobalPosition = outsideGoal;
        p4.GlobalPosition = outsideGoal;
        for (int i = 0; i < 20; i++)
        {
            _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        }
        AssertTrue(!_goalZone.IsContested && Mathf.IsEqualApprox(p1.PersonalGoalTimer, 5.0f, 0.05f),
            "T2.6 When contesters leave, P1 resumes from paused 7.0s -> 5.0s",
            $"P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P1 knocked out of GoalZone -> P1 timer resets to 10.0s!
        p1.GlobalPosition = outsideGoal;
        _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        AssertTrue(Mathf.IsEqualApprox(p1.PersonalGoalTimer, 10.0f, 0.01f),
            "T2.7 Knocking holder out of GoalZone resets personal timer to 10.0s",
            $"P1 Timer={p1.PersonalGoalTimer:0.00}s");

        // P2 re-enters and holds full 10.0s -> P2 wins!
        p2.GlobalPosition = insideGoal;
        for (int i = 0; i < 101; i++)
        {
            _goalZone.EvaluateGoalZone(0.1f, fourPlayers, GameMode.PvPDefault);
        }
        AssertTrue(_goalZone.Winner == p2, "T2.8 Holding GoalZone full 10.0s declares Winner",
            $"Winner={_goalZone.Winner?.PlayerTag}");
    }

    private void Test3_CollapsingPlatformLifecycle()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        var temple = _map.ActiveModules[2];
        AssertTrue(temple.CollapsingPlatforms.Count >= 1, "T3.1 Temple includes Collapsing Platform T");

        var trap = temple.CollapsingPlatforms[0];
        Vector2 topCenter = trap.GlobalPosition + new Vector2(0f, -trap.PlatformSize.Y * 0.5f);
        ClearPlayers();
        var p1 = SpawnTestPlayer(0, topCenter);

        // Step 1: Standing on T triggers it
        trap.Step(0.05f, [p1]);
        AssertTrue(trap.State == CollapsingPlatformState.Triggered, "T3.2 Stepping on T transitions Ready -> Triggered");

        // Step 2: Player leaves T, shared countdown STILL completes 1.5s -> Collapsed
        p1.GlobalPosition = topCenter + new Vector2(200f, 0f);
        for (int i = 0; i < 32; i++)
        {
            trap.Step(0.05f, [p1]);
        }
        AssertTrue(trap.State == CollapsingPlatformState.Collapsed && !trap.IsSolid,
            "T3.3 Shared countdown collapses T after 1.5s even after player leaves");

        // Step 3: Wait 4.0s -> Restoring
        for (int i = 0; i < 82; i++)
        {
            trap.Step(0.05f, [p1]);
        }
        AssertTrue(trap.State == CollapsingPlatformState.Restoring,
            "T3.4 Collapsed transitions to Restoring after 4.0s");

        // Step 4: Overlap player during restore -> defers returning to Ready!
        p1.GlobalPosition = trap.GlobalPosition + new Vector2(0f, 4f);
        for (int i = 0; i < 15; i++)
        {
            trap.Step(0.05f, [p1]);
        }
        AssertTrue(trap.State == CollapsingPlatformState.Restoring && !trap.IsSolid,
            "T3.5 Restoring defers collider while player overlaps (GDD v1.0.1 1.2.3)");

        // Step 5: Player clears overlap -> Ready!
        p1.GlobalPosition = topCenter + new Vector2(200f, 0f);
        trap.Step(0.05f, [p1]);
        AssertTrue(trap.State == CollapsingPlatformState.Ready && trap.IsSolid,
            "T3.6 Once overlap clears, T restores to Ready");
    }

    private void Test4_CyclicChargeAndDirectionLockCancel()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        ClearPlayers();
        Vector2 startPos = _map.SpawnPositions[0];
        var p = SpawnTestPlayer(0, startPos);

        // Start charging with Right held; verify rising 0->1 (0.6s) then falling 1->0 (0.6s)
        p.NetMoveInput = 1f;
        p.NetJumpHeld = true;
        for (int i = 0; i < 36; i++) // 0.6s at 60Hz
        {
            p.SimulateTick(1f / 60f, true, [p]);
        }
        float peakRatio = p.ChargeRatio;
        AssertTrue(peakRatio >= 0.90f, "T4.1 Cyclic charge reaches peak near 0.60s", $"peak={peakRatio:0.00}");

        for (int i = 0; i < 18; i++) // +0.3s into descending phase
        {
            p.SimulateTick(1f / 60f, true, [p]);
        }
        AssertTrue(!p.ChargePhaseIncreasing && p.ChargeRatio < 0.70f,
            "T4.2 Cyclic charge descends smoothly (Max->Min, no plateau/auto-jump)",
            $"phaseInc={p.ChargePhaseIncreasing}, ratio={p.ChargeRatio:0.00}");

        // D-08: Release Jump with NO direction held -> cancels jump (no straight jump!)
        p.NetMoveInput = 0f;
        p.NetJumpHeld = false;
        p.NetJumpReleasedBuffer = true;
        p.SimulateTick(1f / 60f, true, [p]);
        AssertTrue(p.CurrentState != PlayerState.Airborne && Mathf.Abs(p.Velocity.Y) < 1f,
            "T4.3 Releasing Jump with no A/D cancels jump (no straight jump - D-08)");

        // D-09: Apply Direction Lock Left (-1), charge with Left held, release -> cancels (does NOT flip Right!)
        p.ApplyDirectionLock(-1, 10f);
        p.NetMoveInput = -1f;
        p.NetJumpHeld = true;
        for (int i = 0; i < 15; i++)
        {
            p.SimulateTick(1f / 60f, true, [p]);
        }
        p.NetJumpHeld = false;
        p.NetJumpReleasedBuffer = true;
        p.SimulateTick(1f / 60f, true, [p]);
        AssertTrue(p.CurrentState != PlayerState.Airborne && Mathf.Abs(p.Velocity.X) < 1f,
            "T4.4 Releasing Jump toward locked direction cancels jump without auto-flip (D-09)");
    }

    private void Test5_BotLegalPhysicsReturnClimbAndContest()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();

        var temple = _map.ActiveModules[2];
        var flNode = temple.NavNodes.First(n => n.NodeId.EndsWith("_F_L"));

        // Place Bot on Left Recovery Ledge F_L (as if knocked off GoalZone!) and P1 already holding GoalZone
        var humanInGoal = SpawnTestPlayer(0, _map.GoalZonePosition + new Vector2(20f, 0f), isBot: false);
        var botOnRecovery = SpawnTestPlayer(1, flNode.GlobalPos, isBot: true);
        var players = new List<PlayerController> { humanInGoal, botOnRecovery };
        var botCtrl = new BotController(botOnRecovery, _map, _goalZone, 20261204);

        // Lock camera at Temple Roof Cap
        _camera.ResetCamera(_map.TempleBaseY - 300f, _map.TowerTopY);
        _camera.JumpCameraToY(_map.TowerTopY + 360f);

        bool botReachedGoal = false;
        bool contestedTriggered = false;
        float maxStepDelta = 0f;

        // Run up to 12 seconds of real 60Hz Godot physics
        const float dt = 1f / 60f;
        for (int tick = 0; tick < 720; tick++)
        {
            Vector2 prevPos = botOnRecovery.GlobalPosition;
            botCtrl.StepBot(dt, players);
            foreach (var p in players)
            {
                p.SimulateTick(dt, true, players);
            }
            float stepDist = botOnRecovery.GlobalPosition.DistanceTo(prevPos);
            if (stepDist > maxStepDelta)
            {
                maxStepDelta = stepDist;
            }

            _goalZone.EvaluateGoalZone(dt, players, GameMode.PvEBot);
            if (_goalZone.ZoneBoundsGlobal.HasPoint(botOnRecovery.GlobalPosition + new Vector2(0f, -12f)))
            {
                botReachedGoal = true;
            }
            if (_goalZone.IsContested)
            {
                contestedTriggered = true;
                break;
            }
        }

        AssertTrue(maxStepDelta < 22f, "T5.1 Bot moves strictly via legal physics (zero teleportation)",
            $"maxPerTickDisplacement={maxStepDelta:0.00}px");
        AssertTrue(botReachedGoal && contestedTriggered,
            "T5.2 Bot climbs Temple LEFT return route F_L->S3_L->S4_L->GoalZone and triggers CONTESTED!",
            $"botFinalPos=({botOnRecovery.GlobalPosition.X:0},{botOnRecovery.GlobalPosition.Y:0}), goal=({_map.GoalZonePosition.X:0},{_map.GoalZonePosition.Y:0})");

        // Also verify symmetric RIGHT return route F_R -> S3_R -> S4_R -> GoalZone
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();
        var frNode = temple.NavNodes.First(n => n.NodeId.EndsWith("_F_R"));
        var botRight = SpawnTestPlayer(1, frNode.GlobalPos, isBot: true);
        var botRightCtrl = new BotController(botRight, _map, _goalZone, 20261205);
        bool rightReached = false;
        for (int tick = 0; tick < 720; tick++)
        {
            botRightCtrl.StepBot(dt, [botRight]);
            botRight.SimulateTick(dt, true, [botRight]);
            _goalZone.EvaluateGoalZone(dt, [botRight], GameMode.PvEBot);
            if (_goalZone.ZoneBoundsGlobal.HasPoint(botRight.GlobalPosition + new Vector2(0f, -12f)))
            {
                rightReached = true;
                break;
            }
        }
        AssertTrue(rightReached,
            "T5.3 Bot climbs Temple RIGHT return route F_R->S3_R->S4_R->GoalZone!",
            $"botFinalPos=({botRight.GlobalPosition.X:0},{botRight.GlobalPosition.Y:0})");

        // Also verify full Temple climb from Entry (E) -> S1 -> S2 -> R -> F -> S3 -> S4 -> GoalZone!
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();
        var entryNode = temple.NavNodes.First(n => n.NodeId.EndsWith("_ENTRY"));
        var botFull = SpawnTestPlayer(1, entryNode.GlobalPos, isBot: true);
        var botFullCtrl = new BotController(botFull, _map, _goalZone, 20261206);
        bool fullTempleClimbed = false;
        for (int tick = 0; tick < 1800; tick++) // up to 30s
        {
            botFullCtrl.StepBot(dt, [botFull]);
            botFull.SimulateTick(dt, true, [botFull]);
            _goalZone.EvaluateGoalZone(dt, [botFull], GameMode.PvEBot);
            if (_goalZone.ZoneBoundsGlobal.HasPoint(botFull.GlobalPosition + new Vector2(0f, -12f)))
            {
                fullTempleClimbed = true;
                break;
            }
        }
        AssertTrue(fullTempleClimbed,
            "T5.4 Full Temple climb from Entry (E) to GoalZone (G) succeeds with real controller physics!",
            $"botFinalPos=({botFull.GlobalPosition.X:0},{botFull.GlobalPosition.Y:0})");
    }

    private void Test6_RespawnDelayZeroAndGhostAndCameraHwm()
    {
        _map.BuildTower(20261204, MapCombination.CombinationA_JungleThenRock);
        ClearPlayers();

        var p1 = SpawnTestPlayer(0, _map.TempleQaSpawnPositions[0]);
        var p2 = SpawnTestPlayer(1, _map.TempleQaSpawnPositions[1]);
        var players = new List<PlayerController> { p1, p2 };

        _camera.ResetCamera(_map.TempleBaseY - 300f, _map.TowerTopY);
        float camBefore = _camera.GlobalPosition.Y;

        // Give P2 DirectionLock & KineticNullifier, then drop P2 below camera bottom edge
        p2.ApplyDirectionLock(1, 10f);
        p2.ActivateKineticNullifier(8f);
        p2.GlobalPosition = new Vector2(320f, _camera.BottomEdgeY + 25f);

        LivesRespawnSystem.UpdateMainAuxAndCheckFalls(players, _map.AllRespawnPlatforms, _camera, GameSession.Instance.Tuning, true);
        _camera.UpdateCamera(0.016f, players, GameMode.PvPDefault);

        AssertTrue(p2.RemainingLives == 2 && p2.GlobalPosition.Y < _camera.BottomEdgeY,
            "T6.1 Fall deducts 1 life and respawns immediately (Respawn Delay = 0s, D-07)",
            $"Lives={p2.RemainingLives}, RespawnY={p2.GlobalPosition.Y:0.0}");
        AssertTrue(p2.IsGhostActive && !p2.HasKineticNullifier && p2.HasDirectionLock,
            "T6.2 Respawn enables Ghost Mode (1s), clears Nullifier, preserves DirectionLock",
            $"Ghost={p2.GhostRemaining:0.0}s, Nullifier={p2.HasKineticNullifier}, Lock={p2.HasDirectionLock}");
        AssertTrue(_camera.GlobalPosition.Y <= camBefore + 0.01f,
            "T6.3 Shared camera preserves High-water Mark (never scrolls down on fall)",
            $"CamBefore={camBefore:0.0}, CamAfter={_camera.GlobalPosition.Y:0.0}");
    }

    private bool SimulateBotClimbModule(MapCombination combo, int sectorIndex, int seed, out Vector2 finalPos)
    {
        _map.BuildTower(seed, combo);
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();

        var mod = _map.ActiveModules[sectorIndex];
        var entryNode = mod.NavNodes.First(n => n.NodeId.EndsWith("_ENTRY"));
        var exitNode = mod.NavNodes.First(n => n.NodeId.EndsWith("_EXIT") || n.NodeId.EndsWith("_GOAL"));

        var bot = SpawnTestPlayer(1, entryNode.GlobalPos, isBot: true);
        var botCtrl = new BotController(bot, _map, _goalZone, seed);

        const float dt = 1f / 60f;
        bool reachedExit = false;
        for (int tick = 0; tick < 2100; tick++) // up to 35s real physics
        {
            botCtrl.StepBot(dt, [bot]);
            bot.SimulateTick(dt, true, [bot]);
            if (bot.GlobalPosition.Y <= exitNode.GlobalPos.Y + 14f &&
                Mathf.Abs(bot.GlobalPosition.X - exitNode.GlobalPos.X) <= exitNode.PlatformWidth * 0.6f)
            {
                reachedExit = true;
                break;
            }
        }

        finalPos = new Vector2(bot.GlobalPosition.X, bot.BestAltitudeReached);
        return reachedExit;
    }

    private void Test7_Tv1ForestModulesAndAntiElevatorRespawn()
    {
        // T7.1: Forest0 (Jungle_Tier0, Sector 1 of Combination A) full climb Entry -> Exit
        bool f0Ok = SimulateBotClimbModule(MapCombination.CombinationA_JungleThenRock, 0, 20261211, out Vector2 f0Pos);
        AssertTrue(f0Ok, "T7.1 [TV1] Forest0 (Jungle_Tier0) full climb Entry -> Exit passes with real physics!",
            $"finalPos=({f0Pos.X:0},{f0Pos.Y:0})");

        // T7.2: Forest1 (Jungle_Tier1, Sector 2 of Combination B) full climb Entry -> Exit
        bool f1Ok = SimulateBotClimbModule(MapCombination.CombinationB_RockThenJungle, 1, 20261212, out Vector2 f1Pos);
        AssertTrue(f1Ok, "T7.2 [TV1] Forest1 (Jungle_Tier1) full climb Entry -> Exit passes with real physics!",
            $"finalPos=({f1Pos.X:0},{f1Pos.Y:0})");

        // T7.3: Anti-elevator check — falling behind leader respawns on LOWER valid platform, NEVER above Leader (GDD D-02/03)
        _map.BuildTower(20261213, MapCombination.CombinationA_JungleThenRock);
        ClearPlayers();
        var leader = SpawnTestPlayer(0, new Vector2(350f, -380f));
        var trailing = SpawnTestPlayer(1, new Vector2(320f, -120f));
        var players = new List<PlayerController> { leader, trailing };
        _camera.ResetCamera(0f, _map.TowerTopY);
        for (int i = 0; i < 60; i++)
        {
            _camera.UpdateCamera(0.05f, players, GameMode.PvPDefault);
        }
        trailing.GlobalPosition = new Vector2(320f, _camera.BottomEdgeY + 25f);
        LivesRespawnSystem.UpdateMainAuxAndCheckFalls(players, _map.AllRespawnPlatforms, _camera, GameSession.Instance.Tuning, true);
        AssertTrue(trailing.GlobalPosition.Y >= leader.GlobalPosition.Y - 4f,
            "T7.3 [TV1] Anti-elevator respawn never places trailing player above active Leader",
            $"LeaderY={leader.GlobalPosition.Y:0}, TrailingRespawnY={trailing.GlobalPosition.Y:0}");
    }

    private void Test8_Tv2MountainModulesAndAudioEngine()
    {
        // T8.1: Mountain0 (Rock_Tier0, Sector 1 of Combination B) full climb Entry -> Exit (includes LowFrictionL!)
        bool m0Ok = SimulateBotClimbModule(MapCombination.CombinationB_RockThenJungle, 0, 20261214, out Vector2 m0Pos);
        AssertTrue(m0Ok, "T8.1 [TV2] Mountain0 (Rock_Tier0 + L surface) full climb Entry -> Exit passes!",
            $"finalPos=({m0Pos.X:0},{m0Pos.Y:0})");

        // T8.2: Mountain1 (Rock_Tier1, Sector 2 of Combination A) full climb Entry -> Exit (includes C, W, L!)
        bool m1Ok = SimulateBotClimbModule(MapCombination.CombinationA_JungleThenRock, 1, 20261215, out Vector2 m1Pos);
        AssertTrue(m1Ok, "T8.2 [TV2] Mountain1 (Rock_Tier1 + C/W/L) full climb Entry -> Exit passes!",
            $"finalPos=({m1Pos.X:0},{m1Pos.Y:0})");

        // T8.3: AudioManager bus architecture (Music, SFX, Voice) + Dynamic Sector BGM 1 -> 2 -> 3 -> Peak + Cooldown anti-spam
        var audio = GameSession.Instance.Audio;
        bool busesOk = audio != null &&
                       AudioServer.GetBusIndex(AudioManager.BusMusic) >= 0 &&
                       AudioServer.GetBusIndex(AudioManager.BusSfx) >= 0 &&
                       AudioServer.GetBusIndex(AudioManager.BusVoice) >= 0;
        AssertTrue(busesOk, "T8.3 [TV2] AudioManager registers dedicated Music, SFX, and Voice buses");

        if (audio != null)
        {
            audio.SetMusicForSector(0, false, true);
            bool s1 = audio.ActiveBgmTrack == BgmTrack.Sector1Forest;
            audio.SetMusicForSector(1, false, true);
            bool s2 = audio.ActiveBgmTrack == BgmTrack.Sector2Mountain;
            audio.SetMusicForSector(2, false, true);
            bool s3 = audio.ActiveBgmTrack == BgmTrack.Sector3Temple;
            audio.SetMusicForSector(2, true, true);
            bool peak = audio.ActiveBgmTrack == BgmTrack.TemplePeak;
            AssertTrue(s1 && s2 && s3 && peak,
                "T8.4 [TV2] Dynamic BGM transitions cleanly across Sector 1 -> 2 -> 3 -> Temple Peak");

            int suppressedBefore = audio.SuppressedSpamCount;
            for (int i = 0; i < 6; i++)
            {
                audio.PlayWallBounce(240f, false);
            }
            AssertTrue(audio.SuppressedSpamCount > suppressedBefore,
                "T8.5 [TV2] AudioManager cooldown suppresses rapid collision SFX spam",
                $"suppressedDelta={audio.SuppressedSpamCount - suppressedBefore}");
            audio.StopMusic();
        }
    }

    private bool SimulateFullThreeSectorClimb(MapCombination combo, int seed, out Vector2 bestPos)
    {
        _map.BuildTower(seed, combo);
        _goalZone.ConfigureGoalPedestal(_map.GoalZonePosition);
        ClearPlayers();

        var bot = SpawnTestPlayer(1, _map.SpawnPositions[1], isBot: true);
        var botCtrl = new BotController(bot, _map, _goalZone, seed);

        const float dt = 1f / 60f;
        bool reachedGoal = false;
        for (int tick = 0; tick < 6000; tick++) // up to 100s full 3-sector ascent
        {
            botCtrl.StepBot(dt, [bot]);
            bot.SimulateTick(dt, true, [bot]);
            if (_goalZone.ZoneBoundsGlobal.HasPoint(bot.GlobalPosition + new Vector2(0f, -12f)))
            {
                reachedGoal = true;
                break;
            }
        }

        bestPos = new Vector2(bot.GlobalPosition.X, bot.BestAltitudeReached);
        return reachedGoal;
    }

    private void Test9_FullThreeSectorSeamlessTowerClimbs()
    {
        bool comboA = SimulateFullThreeSectorClimb(MapCombination.CombinationA_JungleThenRock, 20261221, out Vector2 posA);
        AssertTrue(comboA,
            "T9.1 [SEAM] Full 3-sector Combination A (Forest0 -> Seam1 -> Mountain1 -> Seam2 -> Temple GoalZone) passes!",
            $"bestPos=({posA.X:0},{posA.Y:0})");

        bool comboB = SimulateFullThreeSectorClimb(MapCombination.CombinationB_RockThenJungle, 20261222, out Vector2 posB);
        AssertTrue(comboB,
            "T9.2 [SEAM] Full 3-sector Combination B (Mountain0 -> Seam1 -> Forest1 -> Seam2 -> Temple GoalZone) passes!",
            $"bestPos=({posB.X:0},{posB.Y:0})");
    }

    private void Test10_MenuUiLayoutNoOverlapNoOverflow()
    {
        var menu = new MainMenuUI { Name = "QaMenuUi" };
        AddChild(menu);

        string[] screens = ["main", "single", "multi", "lobby", "join", "settings"];
        var issues = new List<string>();
        int checkedButtons = 0;

        foreach (string key in screens)
        {
            if (key == "lobby")
            {
                // Verify all 3 combo button text lengths + full 4-slot lobby
                GameSession.Instance.Slots[1].IsOccupied = true;
                GameSession.Instance.Slots[1].IsBot = true;
                foreach (var combo in new[] { MapCombination.Random, MapCombination.CombinationA_JungleThenRock, MapCombination.CombinationB_RockThenJungle })
                {
                    GameSession.Instance.SelectedCombination = combo;
                    menu.ShowScreenByKey(key);
                    AuditVisibleMenuControls(menu, $"{key}:{combo}", issues, ref checkedButtons);
                }
            }
            else if (key == "settings")
            {
                foreach (var gender in new[] { CharacterGender.Male, CharacterGender.Female })
                {
                    GameSession.Instance.Slots[0].Gender = gender;
                    menu.ShowScreenByKey(key);
                    AuditVisibleMenuControls(menu, $"{key}:{gender}", issues, ref checkedButtons);
                }
            }
            else
            {
                menu.ShowScreenByKey(key);
                AuditVisibleMenuControls(menu, key, issues, ref checkedButtons);
            }
        }

        RemoveChild(menu);
        menu.QueueFree();

        AssertTrue(issues.Count == 0,
            $"T10.1 [UI] All 6 Menu screens ({checkedButtons} button checks) have ZERO overlaps, ZERO size drift, ZERO OOB, and ZERO text clipping!",
            issues.Count == 0 ? "all clean" : string.Join(" | ", issues.Take(6)));

        // Also audit GameHud Victory/Result Overlay buttons + Menu non-wrapping single-line Labels
        var hud = new GameHud { Name = "QaHudUi" };
        AddChild(hud);
        hud.ShowMatchResult("VICTORY!", "P1 chiến thắng Đền Cổ!", new Color("ffd166"));
        var hudIssues = new List<string>();
        int hudButtons = 0;
        AuditVisibleMenuControls(hud, "result_overlay", hudIssues, ref hudButtons);
        RemoveChild(hud);
        hud.QueueFree();

        AssertTrue(hudIssues.Count == 0 && hudButtons == 2,
            $"T10.2 [UI] GameHud Result Overlay ({hudButtons} buttons) has ZERO overlaps, ZERO size drift, and ZERO text clipping!",
            hudIssues.Count == 0 ? "all clean" : string.Join(" | ", hudIssues.Take(6)));
    }

    private static void AuditVisibleMenuControls(Node root, string screenLabel, List<string> issues, ref int checkedButtons)
    {
        var interactive = new List<(Control Ctrl, Rect2 Rect)>();
        CollectVisibleInteractive(root, interactive);

        Rect2 safeViewport = new(10f, 8f, 620f, 344f);
        for (int i = 0; i < interactive.Count; i++)
        {
            var (ctrl, rect) = interactive[i];
            if (!safeViewport.Encloses(rect))
            {
                issues.Add($"{screenLabel}:OOB({ctrl.GetType().Name} '{(ctrl is Button b ? b.Text.Replace('\n', ' ') : ctrl.Name)}' rect={rect})");
            }

            if (ctrl is Button btn)
            {
                checkedButtons++;
                if (Mathf.Abs(btn.Size.X - btn.CustomMinimumSize.X) > 1.0f ||
                    Mathf.Abs(btn.Size.Y - btn.CustomMinimumSize.Y) > 1.0f)
                {
                    issues.Add($"{screenLabel}:SIZE_DRIFT('{DescribeControl(btn)}' actual={btn.Size} expected={btn.CustomMinimumSize})");
                }
                Font? font = btn.GetThemeFont("font") ?? ThemeDB.FallbackFont;
                int fsize = btn.GetThemeFontSize("font_size");
                if (fsize <= 0)
                {
                    fsize = 9;
                }
                if (font != null)
                {
                    var style = btn.GetThemeStylebox("normal");
                    float padX = style != null
                        ? style.GetMargin(Side.Left) + style.GetMargin(Side.Right)
                        : 18f;
                    float availW = rect.Size.X - padX;
                    string[] lines = btn.Text.Split('\n');
                    foreach (string line in lines)
                    {
                        Vector2 textSize = font.GetStringSize(line, HorizontalAlignment.Left, -1f, fsize);
                        if (textSize.X > availW + 1.0f)
                        {
                            issues.Add($"{screenLabel}:TEXT_OVERFLOW('{line}' textW={textSize.X:0.0} > availW={availW:0.0})");
                        }
                    }
                }
            }

            for (int j = i + 1; j < interactive.Count; j++)
            {
                var (other, otherRect) = interactive[j];
                if (rect.Intersects(otherRect))
                {
                    issues.Add($"{screenLabel}:OVERLAP('{DescribeControl(ctrl)}' {rect} vs '{DescribeControl(other)}' {otherRect})");
                }
            }
        }

        // Also check single-line labels with explicit width boxes (footer hint, lobby slot names, etc.)
        var labels = new List<Label>();
        CollectVisibleLabels(root, labels);
        foreach (var lbl in labels)
        {
            if (lbl.AutowrapMode != TextServer.AutowrapMode.Off || string.IsNullOrEmpty(lbl.Text) || lbl.Size.X <= 1f)
            {
                continue;
            }
            Font? font = lbl.GetThemeFont("font") ?? ThemeDB.FallbackFont;
            int fsize = lbl.GetThemeFontSize("font_size");
            if (font != null && fsize > 0)
            {
                Vector2 sz = font.GetStringSize(lbl.Text, HorizontalAlignment.Left, -1f, fsize);
                if (sz.X > lbl.Size.X + 1.0f)
                {
                    issues.Add($"{screenLabel}:LABEL_OVERFLOW('{lbl.Text}' textW={sz.X:0.0} > boxW={lbl.Size.X:0.0})");
                }
            }
        }
    }

    private static void CollectVisibleLabels(Node node, List<Label> results)
    {
        if (node is Control ctrl)
        {
            if (!ctrl.Visible)
            {
                return;
            }
            if (ctrl is Label lbl)
            {
                results.Add(lbl);
            }
        }
        foreach (Node child in node.GetChildren())
        {
            CollectVisibleLabels(child, results);
        }
    }

    private static string DescribeControl(Control c) => c is Button b ? b.Text.Split('\n')[0] : c.GetType().Name;

    private static void CollectVisibleInteractive(Node node, List<(Control, Rect2)> results)
    {
        if (node is Control ctrl)
        {
            if (!ctrl.Visible)
            {
                return;
            }
            if (ctrl is Button or LineEdit or HSlider)
            {
                results.Add((ctrl, ctrl.GetRect()));
            }
        }
        foreach (Node child in node.GetChildren())
        {
            CollectVisibleInteractive(child, results);
        }
    }
}
