using System;
using System.Collections.Generic;
using BounceBash.Config;
using BounceBash.Core;
using BounceBash.Player;
using Godot;

namespace BounceBash.Gameplay;

/// <summary>
/// GoalZone & Match Win Condition evaluator (GDD v1.0.1 Section 1.2.5, 1.4.4, D-01, D-05, ASS2 M-T-QA):
/// - Singleplayer (Solo): Touching the Elixir on the Temple pedestal wins immediately (no hold timer).
/// - PvP / PvE Default (King of the Hill):
///   * Personal hold timer starts at 10.0 seconds (D-01).
///   * Exactly 1 active player inside GoalZone: their personal timer counts down toward 0.
///   * 2+ active players inside GoalZone: CONTESTED! All timers pause and preserve progress.
///   * Leaving GoalZone: resets that player's personal timer back to 10.0 seconds.
///   * First player whose personal timer reaches 0 wins.
/// </summary>
public partial class GoalZone : Node2D
{
    public event Action<string, Color>? FeedbackEmitted;

    public Rect2 ZoneBoundsGlobal { get; private set; }
    public bool IsContested { get; private set; }
    public int ActiveOccupantCount { get; private set; }
    public PlayerController? CurrentHolder { get; private set; }
    public PlayerController? Winner { get; private set; }

    private Texture2D? _elixirTexture;
    private float _visualClock;
    private bool _wasContested;
    private PlayerController? _lastHolder;
    private readonly HashSet<int> _previousOccupantSlots = [];
    private TuningConfig Tuning => GameSession.Instance.Tuning;

    public override void _Ready()
    {
        if (ResourceLoader.Exists("res://Assets/Sprites/Props/elixir.png"))
        {
            _elixirTexture = GD.Load<Texture2D>("res://Assets/Sprites/Props/elixir.png");
        }
    }

    public void ConfigureGoalPedestal(Vector2 pedestalTopCenterGlobal)
    {
        GlobalPosition = pedestalTopCenterGlobal;
        // 150x56 active capture volume matching the 156px open-sided pedestal (GDD 1.4.4)
        ZoneBoundsGlobal = new Rect2(
            pedestalTopCenterGlobal.X - 75.0f,
            pedestalTopCenterGlobal.Y - 56.0f,
            150.0f,
            58.0f);
        IsContested = false;
        ActiveOccupantCount = 0;
        CurrentHolder = null;
        Winner = null;
        _wasContested = false;
        _lastHolder = null;
        _previousOccupantSlots.Clear();
        QueueRedraw();
    }

    public void EvaluateGoalZone(float dt, IReadOnlyList<PlayerController> players, GameMode mode)
    {
        _visualClock += dt;

        if (Winner != null)
        {
            QueueRedraw();
            return;
        }

        var occupants = new List<PlayerController>();
        var currentSlots = new HashSet<int>();

        foreach (var player in players)
        {
            if (player.IsEliminated)
            {
                continue;
            }

            Vector2 center = player.GlobalPosition + new Vector2(0f, -12f);
            bool inside = ZoneBoundsGlobal.HasPoint(center);

            if (inside)
            {
                occupants.Add(player);
                currentSlots.Add(player.SlotIndex);
                if (!_previousOccupantSlots.Contains(player.SlotIndex))
                {
                    player.GoalZoneEntriesCount++;
                }
            }
            else
            {
                // GDD v1.0.1 D-01: Leaving GoalZone resets that player's personal timer back to 10.0s
                if (mode != GameMode.SinglePlayer &&
                    _previousOccupantSlots.Contains(player.SlotIndex) &&
                    player.PersonalGoalTimer < Tuning.GoalHoldTimeSeconds - 0.15f)
                {
                    FeedbackEmitted?.Invoke(
                        $"{player.PlayerTag} rời Đích — đặt lại {Tuning.GoalHoldTimeSeconds:0}s!",
                        new Color("f4a261"));
                    GameSession.Instance.Audio?.PlayGoalCue("reset");
                }
                player.PersonalGoalTimer = Tuning.GoalHoldTimeSeconds;
            }
        }

        _previousOccupantSlots.Clear();
        foreach (int slot in currentSlots)
        {
            _previousOccupantSlots.Add(slot);
        }

        ActiveOccupantCount = occupants.Count;

        // D-05: Solo touches Elixir to win immediately, no GoalZone timer
        if (mode == GameMode.SinglePlayer)
        {
            if (occupants.Count > 0)
            {
                Winner = occupants[0];
                GameSession.Instance.Audio?.PlayGoalCue("victory");
            }
            QueueRedraw();
            return;
        }

        // PvP / PvE King of the Hill (D-01: 10s hold, pause on contest, reset on leave)
        if (occupants.Count == 1)
        {
            IsContested = false;
            CurrentHolder = occupants[0];
            int prevWholeSec = Mathf.CeilToInt(CurrentHolder.PersonalGoalTimer);
            CurrentHolder.PersonalGoalTimer = Mathf.Max(0f, CurrentHolder.PersonalGoalTimer - dt);
            int curWholeSec = Mathf.CeilToInt(CurrentHolder.PersonalGoalTimer);

            if (_lastHolder != CurrentHolder)
            {
                string label = CurrentHolder.IsBot ? $"{CurrentHolder.PlayerTag} (BOT)" : CurrentHolder.PlayerTag;
                FeedbackEmitted?.Invoke($"{label} đang giữ Đích! ({CurrentHolder.PersonalGoalTimer:0.0}s)", CurrentHolder.TagColor);
                GameSession.Instance.Audio?.PlayGoalCue("tick");
            }
            else if (curWholeSec < prevWholeSec && curWholeSec > 0)
            {
                GameSession.Instance.Audio?.PlayGoalCue("tick");
            }

            if (CurrentHolder.PersonalGoalTimer <= 0f)
            {
                Winner = CurrentHolder;
                GameSession.Instance.Audio?.PlayGoalCue("victory");
            }
        }
        else if (occupants.Count >= 2)
        {
            // Contested: pause all active timers and preserve exact progress!
            IsContested = true;
            CurrentHolder = null;
            if (!_wasContested)
            {
                FeedbackEmitted?.Invoke("TRANH CHẤP TẠI ĐÍCH! (Đồng hồ tạm dừng)", new Color("ff595e"));
                GameSession.Instance.Audio?.PlayGoalCue("contested");
            }
        }
        else
        {
            IsContested = false;
            CurrentHolder = null;
        }

        _wasContested = IsContested;
        _lastHolder = CurrentHolder;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Rect2 localZone = new(-75f, -56f, 150f, 56f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(_visualClock * (IsContested ? 10f : 3.5f));

        Color zoneCol = IsContested
            ? new Color(1.0f, 0.28f, 0.35f, 0.20f + 0.14f * pulse)
            : (CurrentHolder != null
                ? new Color(CurrentHolder.TagColor.R, CurrentHolder.TagColor.G, CurrentHolder.TagColor.B, 0.22f + 0.08f * pulse)
                : new Color(0.98f, 0.86f, 0.25f, 0.12f + 0.06f * pulse));

        DrawRect(localZone, zoneCol, true);
        DrawRect(localZone, zoneCol with { A = 0.85f }, false, 1.5f);

        // Corner beacon ticks at top corners (clear of character feet!)
        Color cornerCol = IsContested ? new Color("ff595e") : (CurrentHolder?.TagColor ?? new Color("ffd166"));
        DrawLine(new Vector2(-75f, -56f), new Vector2(-63f, -56f), cornerCol, 2.5f);
        DrawLine(new Vector2(63f, -56f), new Vector2(75f, -56f), cornerCol, 2.5f);

        // Bobbing Elixir of Immortality above pedestal center
        float bobY = Mathf.Sin(_visualClock * 3.0f) * 2.5f;
        DrawCircle(new Vector2(0f, -24f + bobY), 13f, new Color(0.98f, 0.90f, 0.30f, 0.16f + 0.08f * pulse));
        if (_elixirTexture != null)
        {
            DrawTextureRect(_elixirTexture, new Rect2(-12f, -36f + bobY, 24f, 24f), false);
        }

        // World-space progress bar & concise status directly above GoalZone (stays below Roof Cap & Top HUD)
        if (CurrentHolder != null && GameSession.Instance.CurrentMode != GameMode.SinglePlayer)
        {
            float holdTotal = Mathf.Max(0.1f, Tuning.GoalHoldTimeSeconds);
            float progress = Mathf.Clamp(1.0f - (CurrentHolder.PersonalGoalTimer / holdTotal), 0f, 1f);
            Rect2 barBg = new(-54f, -64f, 108f, 5f);
            DrawRect(barBg, new Color(0.04f, 0.06f, 0.10f, 0.90f), true);
            DrawRect(new Rect2(barBg.Position + new Vector2(1f, 1f), new Vector2(106f * progress, 3f)), CurrentHolder.TagColor, true);
            DrawRect(barBg, new Color("ffd166"), false, 0.8f);
        }

        if (ThemeDB.FallbackFont != null)
        {
            string statusText = GameSession.Instance.CurrentMode == GameMode.SinglePlayer
                ? "CHẠM LỌ THUỐC ĐỂ THẮNG"
                : IsContested
                    ? $"TRANH CHẤP ({ActiveOccupantCount}) — TẠM DỪNG"
                    : CurrentHolder != null
                        ? $"{CurrentHolder.PlayerTag}{(CurrentHolder.IsBot ? "·AI" : "")} GIỮ ĐÍCH: {CurrentHolder.PersonalGoalTimer:0.0}s"
                        : $"ĐÀI BẢO VẬT — GIỮ {Tuning.GoalHoldTimeSeconds:0}s";

            Color textCol = IsContested
                ? new Color("ff6b6b")
                : (CurrentHolder != null ? CurrentHolder.TagColor : new Color("fbf236"));

            // Subtle dark backing pill for readability
            DrawRect(new Rect2(-74f, -77f, 148f, 12f), new Color(0.04f, 0.06f, 0.10f, 0.78f), true);
            DrawString(
                ThemeDB.FallbackFont,
                new Vector2(-74f, -68f),
                statusText,
                HorizontalAlignment.Center,
                148f,
                8,
                textCol);
        }
    }
}
