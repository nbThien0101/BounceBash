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
    public const string P1MoveLeft = "p1_move_left";
    public const string P1MoveRight = "p1_move_right";
    public const string P1Jump = "p1_jump";
    public const string P2MoveLeft = "p2_move_left";
    public const string P2MoveRight = "p2_move_right";
    public const string P2Jump = "p2_jump";
    public const string Restart = "restart";
    public const string QaTempleJump = "qa_temple";

    private sealed class KeyChannel(string leftAction, string rightAction, string jumpAction)
    {
        private bool _leftDown, _rightDown;
        private int _lastPressedDir;
        private sbyte _sameTickLastPressed;
        private sbyte _jumpReleaseCapture;
        private bool _releasedJumpThisTick;

        public void Observe(InputEvent ev)
        {
            if (ev.IsActionPressed(leftAction))
            {
                _leftDown = true;
                _lastPressedDir = -1;
                _sameTickLastPressed = -1;
            }
            else if (ev.IsActionReleased(leftAction))
            {
                _leftDown = false;
                if (_rightDown) _lastPressedDir = 1;
                else if (_lastPressedDir == -1) _lastPressedDir = 0;
            }

            if (ev.IsActionPressed(rightAction))
            {
                _rightDown = true;
                _lastPressedDir = 1;
                _sameTickLastPressed = 1;
            }
            else if (ev.IsActionReleased(rightAction))
            {
                _rightDown = false;
                if (_leftDown) _lastPressedDir = -1;
                else if (_lastPressedDir == 1) _lastPressedDir = 0;
            }

            if (ev.IsActionReleased(jumpAction))
            {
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

        public InputFrame Read()
        {
            bool left = Input.IsActionPressed(leftAction);
            bool right = Input.IsActionPressed(rightAction);
            bool jump = Input.IsActionPressed(jumpAction);

            // Reconcile held flags against polled state in case focus changed
            if (!left && !right) _lastPressedDir = 0;
            _leftDown = left;
            _rightDown = right;

            sbyte lastPressed = _sameTickLastPressed;
            sbyte capture = _releasedJumpThisTick ? _jumpReleaseCapture : (sbyte)0;

            _sameTickLastPressed = 0;
            _releasedJumpThisTick = false;
            _jumpReleaseCapture = 0;

            return new InputFrame(left, right, jump, lastPressed, capture);
        }

        public void Reset()
        {
            _leftDown = _rightDown = false;
            _lastPressedDir = 0;
            _sameTickLastPressed = 0;
            _jumpReleaseCapture = 0;
            _releasedJumpThisTick = false;
        }
    }

    private static readonly KeyChannel _single = new(MoveLeft, MoveRight, Jump);
    private static readonly KeyChannel _p1 = new(P1MoveLeft, P1MoveRight, P1Jump);
    private static readonly KeyChannel _p2 = new(P2MoveLeft, P2MoveRight, P2Jump);

    /// <summary>Feed input events from <see cref="Node._Input"/> to record sub-tick ordering.</summary>
    public static void ObserveEvent(InputEvent ev)
    {
        if (ev is not InputEventKey || ev.IsEcho()) return;
        _single.Observe(ev);
        _p1.Observe(ev);
        _p2.Observe(ev);
    }

    /// <summary>Read current tick input frame including sub-tick ordering hints, then clear per-tick captures.</summary>
    public static InputFrame ReadLocal() => _single.Read();

    /// <summary>Read P1 split-keyboard input frame (A/D + W/Space) for 2-player local mode.</summary>
    public static InputFrame ReadLocalP1() => _p1.Read();

    /// <summary>Read P2 split-keyboard input frame (Left/Right + Up/Enter) for 2-player local mode.</summary>
    public static InputFrame ReadLocalP2() => _p2.Read();

    /// <summary>Reset cached key ordering (e.g. on entering menu or match start).</summary>
    public static void ResetOrderTracking()
    {
        _single.Reset();
        _p1.Reset();
        _p2.Reset();
    }

    /// <summary>Add any missing action with its GDD v1.0.1 default keys (no S/Down cancel).</summary>
    public static void EnsureActions()
    {
        Add(MoveLeft, Key.A, Key.Left);
        Add(MoveRight, Key.D, Key.Right);
        Add(Jump, Key.Space, Key.W, Key.Up);
        Add(P1MoveLeft, Key.A);
        Add(P1MoveRight, Key.D);
        Add(P1Jump, Key.W, Key.Space);
        Add(P2MoveLeft, Key.Left);
        Add(P2MoveRight, Key.Right);
        Add(P2Jump, Key.Up, Key.Enter, Key.KpEnter);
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
