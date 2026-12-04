using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Registers input actions and tracks exact sub-tick press/release ordering so
/// Last Input Wins and release-time direction lookup behave identically offline and over LAN
/// even when multiple key events arrive within the same physics tick (GDD v1.0.1 §1.2.1, D-08, D-09).
/// Note: No dedicated Cancel action (S/Down removed per D-09).
/// </summary>
public static class InputSetup
{
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string Jump = "jump";
    public const string Restart = "restart";
    public const string QaTempleJump = "qa_temple";

    private static bool _leftDown, _rightDown, _jumpDown;
    private static int _lastPressedDir;
    private static sbyte _sameTickLastPressed;
    private static sbyte _jumpReleaseCapture;
    private static bool _releasedJumpThisTick;

    /// <summary>Feed input events from <see cref="Node._Input"/> to record sub-tick ordering.</summary>
    public static void ObserveEvent(InputEvent ev)
    {
        if (ev is not InputEventKey || ev.IsEcho()) return;

        if (ev.IsActionPressed(MoveLeft))
        {
            _leftDown = true;
            _lastPressedDir = -1;
            _sameTickLastPressed = -1;
        }
        else if (ev.IsActionReleased(MoveLeft))
        {
            _leftDown = false;
            if (_rightDown) _lastPressedDir = 1;
            else if (_lastPressedDir == -1) _lastPressedDir = 0;
        }

        if (ev.IsActionPressed(MoveRight))
        {
            _rightDown = true;
            _lastPressedDir = 1;
            _sameTickLastPressed = 1;
        }
        else if (ev.IsActionReleased(MoveRight))
        {
            _rightDown = false;
            if (_leftDown) _lastPressedDir = -1;
            else if (_lastPressedDir == 1) _lastPressedDir = 0;
        }

        if (ev.IsActionPressed(Jump))
        {
            _jumpDown = true;
        }
        else if (ev.IsActionReleased(Jump))
        {
            _jumpDown = false;
            _releasedJumpThisTick = true;
            int dirNow = (_leftDown && _rightDown) ? _lastPressedDir : (_leftDown ? -1 : (_rightDown ? 1 : 0));
            _jumpReleaseCapture = dirNow switch
            {
                -1 => -1,
                1 => 1,
                _ => InputFrame.CaptureExplicitCancel,
            };
        }
    }

    /// <summary>Read current tick input frame including sub-tick ordering hints, then clear per-tick captures.</summary>
    public static InputFrame ReadLocal()
    {
        bool left = Input.IsActionPressed(MoveLeft);
        bool right = Input.IsActionPressed(MoveRight);
        bool jump = Input.IsActionPressed(Jump);

        // Reconcile held flags against polled state in case focus changed
        if (!left && !right) _lastPressedDir = 0;
        _leftDown = left;
        _rightDown = right;
        _jumpDown = jump;

        sbyte lastPressed = _sameTickLastPressed;
        sbyte capture = _releasedJumpThisTick ? _jumpReleaseCapture : (sbyte)0;

        _sameTickLastPressed = 0;
        _releasedJumpThisTick = false;
        _jumpReleaseCapture = 0;

        return new InputFrame(left, right, jump, lastPressed, capture);
    }

    /// <summary>Reset cached key ordering (e.g. on entering menu or match start).</summary>
    public static void ResetOrderTracking()
    {
        _leftDown = _rightDown = _jumpDown = false;
        _lastPressedDir = 0;
        _sameTickLastPressed = 0;
        _jumpReleaseCapture = 0;
        _releasedJumpThisTick = false;
    }

    /// <summary>Add any missing action with its GDD v1.0.1 default keys (no S/Down cancel).</summary>
    public static void EnsureActions()
    {
        Add(MoveLeft, Key.A, Key.Left);
        Add(MoveRight, Key.D, Key.Right);
        Add(Jump, Key.Space, Key.W, Key.Up);
        Add(Restart, Key.R);
        Add(QaTempleJump, Key.F9);
    }

    private static void Add(string action, params Key[] keys)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action);
        foreach (var key in keys)
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }
}
