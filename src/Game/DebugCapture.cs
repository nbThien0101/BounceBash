using System.Collections.Generic;
using System.Linq;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Debug-only: saves the rendered viewport at chosen physics ticks, for QA
/// evidence. Active only with user args, e.g.
/// <c>-- --shots=300,900 --shotdir=C:/tmp/out --shotname=pve</c>.
/// Writes <c>{shotdir}/{shotname}-{tick}.png</c>. Needs a rendering window (not --headless).
/// </summary>
public partial class DebugCapture : Node
{
    private readonly Queue<ulong> _ticks = new();
    private string _dir = "";
    private string _name = "shot";

    /// <summary>True when any capture was requested on the command line.</summary>
    public static bool Requested => OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--shots="));

    /// <inheritdoc />
    public override void _Ready()
    {
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            string v = a.Contains('=') ? a[(a.IndexOf('=') + 1)..] : "";
            if (a.StartsWith("--shots="))
                foreach (ulong t in v.Split(',').Select(ulong.Parse).Order()) _ticks.Enqueue(t);
            else if (a.StartsWith("--shotdir=")) _dir = v;
            else if (a.StartsWith("--shotname=")) _name = v;
        }
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_ticks.Count == 0 || Engine.GetPhysicsFrames() < _ticks.Peek()) return;
        ulong tick = _ticks.Dequeue();
        Image img = GetViewport().GetTexture().GetImage();
        string path = $"{_dir}/{_name}-{tick}.png";
        Error err = img.SavePng(path);
        GD.Print(err == Error.Ok ? $"[capture] {path}" : $"[capture] FAILED {path}: {err}");
    }
}
