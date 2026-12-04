using System;
using System.IO;

namespace BounceBash.Core;

/// <summary>What a client needs to draw one player.</summary>
public readonly record struct PlayerSnapshot(
    float X, float Y, sbyte Facing, float ChargeQ, PlayerStatus Status, byte Lives, float GoalTime, bool Ghost);

/// <summary>
/// Whole-match state broadcast by the host every tick (LAN, unreliable-ordered).
/// Clients draw it directly; they never simulate. Layout is little-endian
/// binary, ~24 bytes per player.
/// </summary>
public sealed record MatchSnapshot(
    int Tick, float CameraTop, OutcomeKind Outcome, sbyte Winner, OutcomeReason Reason, bool Contested, PlayerSnapshot[] Players)
{
    /// <summary>Serialize for the network.</summary>
    public byte[] Serialize()
    {
        using var ms = new MemoryStream(16 + Players.Length * 24);
        using var w = new BinaryWriter(ms);
        w.Write(Tick);
        w.Write(CameraTop);
        w.Write((byte)Outcome);
        w.Write(Winner);
        w.Write((byte)Reason);
        w.Write(Contested);
        w.Write((byte)Players.Length);
        foreach (var p in Players)
        {
            w.Write(p.X); w.Write(p.Y); w.Write(p.Facing); w.Write(p.ChargeQ);
            w.Write((byte)p.Status); w.Write(p.Lives); w.Write(p.GoalTime); w.Write(p.Ghost);
        }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Inverse of <see cref="Serialize"/>. Throws on truncated data.</summary>
    public static MatchSnapshot Deserialize(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        int tick = r.ReadInt32();
        float top = r.ReadSingle();
        var outcome = (OutcomeKind)r.ReadByte();
        sbyte winner = r.ReadSByte();
        var reason = (OutcomeReason)r.ReadByte();
        bool contested = r.ReadBoolean();
        int n = r.ReadByte();
        if (n > 4) throw new InvalidDataException("Too many players in snapshot.");
        var ps = new PlayerSnapshot[n];
        for (int i = 0; i < n; i++)
            ps[i] = new PlayerSnapshot(r.ReadSingle(), r.ReadSingle(), r.ReadSByte(), r.ReadSingle(),
                (PlayerStatus)r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadBoolean());
        return new MatchSnapshot(tick, top, outcome, winner, reason, contested, ps);
    }
}
