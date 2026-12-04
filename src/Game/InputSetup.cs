using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Registers the input actions at startup (GDD v1.0.1 §1.2.1):
/// A/D or ←/→ move and pick jump direction; Space/W/↑ charge; S/↓ cancel.
/// Keys bound in the editor's Input Map are kept; missing actions are added.
/// </summary>
public static class InputSetup
{
    /// <summary>Walk left / jump left.</summary>
    public const string MoveLeft = "move_left";
    /// <summary>Walk right / jump right.</summary>
    public const string MoveRight = "move_right";
    /// <summary>Hold to charge, release to jump.</summary>
    public const string Jump = "jump";
    /// <summary>Cancel the current charge.</summary>
    public const string Cancel = "cancel_jump";
    /// <summary>Restart the match.</summary>
    public const string Restart = "restart";

    /// <summary>Keys the local player holds right now.</summary>
    public static InputFrame ReadLocal() => new(
        Input.IsActionPressed(MoveLeft),
        Input.IsActionPressed(MoveRight),
        Input.IsActionPressed(Jump),
        Input.IsActionPressed(Cancel));

    /// <summary>Add any missing action with its default keys.</summary>
    public static void EnsureActions()
    {
        Add(MoveLeft, Key.A, Key.Left);
        Add(MoveRight, Key.D, Key.Right);
        Add(Jump, Key.Space, Key.W, Key.Up);
        Add(Cancel, Key.S, Key.Down);
        Add(Restart, Key.R);
    }

    private static void Add(string action, params Key[] keys)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action);
        foreach (var key in keys)
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }
}
