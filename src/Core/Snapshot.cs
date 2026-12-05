using System;
using System.IO;

namespace BounceBash.Core;

/// <summary>What a client needs to draw one player.</summary>
public readonly record struct PlayerSnapshot(
    float X,
    float Y,
    sbyte Facing,
    float ChargeQ,
    bool ChargeRising,
    PlayerStatus Status,
    byte Lives,
    float GoalTime,
    bool Ghost,
    bool Grounded,
    bool Walking,
    CharacterGender Gender,
    float NullifierLeft,
    float DirectionLockLeft,
    sbyte LockedDirection,
    int HeldDirection);

/// <summary>Visual state of one collapsing platform trap in the world.</summary>
public readonly record struct TrapSnapshot(int BlockIndex, TrapState State, float Timer);

/// <summary>Visual state of one active collectible item in the world.</summary>
public readonly record struct ItemSnapshot(int Id, float X, float Y, ItemEffectType Type);

/// <summary>
/// Whole-match state broadcast by the host every tick (LAN, unreliable-ordered).
/// Clients draw it directly; they never simulate physics, traps, items, or outcomes.
/// </summary>
public sealed record MatchSnapshot(
    int Tick,
    float CameraTop,
    OutcomeKind Outcome,
    sbyte Winner,
    OutcomeReason Reason,
    bool Contested,
    sbyte GoalHolder,
    byte CurrentSector,
    PlayerSnapshot[] Players,
    TrapSnapshot[] Traps,
    ItemSnapshot[] Items)
{
    /// <summary>Serialize for the network.</summary>
    public byte[] Serialize()
    {
        using var ms = new MemoryStream(32 + Players.Length * 36 + Traps.Length * 9 + Items.Length * 13);
        using var w = new BinaryWriter(ms);
        w.Write(Tick);
        w.Write(CameraTop);
        w.Write((byte)Outcome);
        w.Write(Winner);
        w.Write((byte)Reason);
        w.Write(Contested);
        w.Write(GoalHolder);
        w.Write(CurrentSector);
        w.Write((byte)Players.Length);
        foreach (var p in Players)
        {
            w.Write(p.X);
            w.Write(p.Y);
            w.Write(p.Facing);
            w.Write(p.ChargeQ);
            byte flags = (byte)(
                (p.ChargeRising ? 1 : 0)
                | (p.Ghost ? 2 : 0)
                | (p.Grounded ? 4 : 0)
                | (p.Walking ? 8 : 0)
                | (p.Gender == CharacterGender.Female ? 16 : 0));
            w.Write(flags);
            w.Write((byte)p.Status);
            w.Write(p.Lives);
            w.Write(p.GoalTime);
            w.Write(p.NullifierLeft);
            w.Write(p.DirectionLockLeft);
            w.Write(p.LockedDirection);
            w.Write((sbyte)p.HeldDirection);
        }

        w.Write((ushort)Traps.Length);
        foreach (var tr in Traps)
        {
            w.Write(tr.BlockIndex);
            w.Write((byte)tr.State);
            w.Write(tr.Timer);
        }

        w.Write((byte)Items.Length);
        foreach (var it in Items)
        {
            w.Write(it.Id);
            w.Write(it.X);
            w.Write(it.Y);
            w.Write((byte)it.Type);
        }

        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Inverse of <see cref="Serialize"/>. Throws on truncated/invalid data.</summary>
    public static MatchSnapshot Deserialize(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        int tick = r.ReadInt32();
        float top = r.ReadSingle();
        var outcome = (OutcomeKind)r.ReadByte();
        sbyte winner = r.ReadSByte();
        var reason = (OutcomeReason)r.ReadByte();
        bool contested = r.ReadBoolean();
        sbyte goalHolder = r.ReadSByte();
        byte sector = r.ReadByte();
        int n = r.ReadByte();
        if (n > 4) throw new InvalidDataException("Too many players in snapshot.");

        var ps = new PlayerSnapshot[n];
        for (int i = 0; i < n; i++)
        {
            float x = r.ReadSingle();
            float y = r.ReadSingle();
            sbyte facing = r.ReadSByte();
            float chargeQ = r.ReadSingle();
            byte flags = r.ReadByte();
            var status = (PlayerStatus)r.ReadByte();
            byte lives = r.ReadByte();
            float goalTime = r.ReadSingle();
            float nullifierLeft = r.ReadSingle();
            float lockLeft = r.ReadSingle();
            sbyte lockedDir = r.ReadSByte();
            sbyte heldDir = r.ReadSByte();
            ps[i] = new PlayerSnapshot(
                x, y, facing, chargeQ,
                (flags & 1) != 0,
                status, lives, goalTime,
                (flags & 2) != 0,
                (flags & 4) != 0,
                (flags & 8) != 0,
                (flags & 16) != 0 ? CharacterGender.Female : CharacterGender.Male,
                nullifierLeft, lockLeft, lockedDir, heldDir);
        }

        ushort tn = r.ReadUInt16();
        if (tn > 128) throw new InvalidDataException("Too many traps in snapshot.");
        var traps = new TrapSnapshot[tn];
        for (int i = 0; i < tn; i++)
            traps[i] = new TrapSnapshot(r.ReadInt32(), (TrapState)r.ReadByte(), r.ReadSingle());

        byte itn = r.ReadByte();
        if (itn > 64) throw new InvalidDataException("Too many items in snapshot.");
        var items = new ItemSnapshot[itn];
        for (int i = 0; i < itn; i++)
            items[i] = new ItemSnapshot(r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), (ItemEffectType)r.ReadByte());

        return new MatchSnapshot(tick, top, outcome, winner, reason, contested, goalHolder, sector, ps, traps, items);
    }

    /// <summary>Serialize a batch of semantic events tagged with authoritative tick id for reliable deduplicated LAN delivery.</summary>
    public static byte[] SerializeEvents(ReadOnlySpan<CoreEvent> events, int tick = 0)
    {
        using var ms = new MemoryStream(8 + events.Length * 11);
        using var w = new BinaryWriter(ms);
        w.Write(tick);
        w.Write((ushort)events.Length);
        foreach (var e in events)
        {
            w.Write((byte)e.Kind);
            w.Write(e.PlayerIndex);
            w.Write(e.TargetIndex);
            w.Write(e.Value);
            w.Write(e.Magnitude);
        }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Deserialize a batch of semantic events along with its simulation tick.</summary>
    public static CoreEvent[] DeserializeEvents(byte[] data, out int tick)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        tick = r.ReadInt32();
        ushort count = r.ReadUInt16();
        if (count > 256) throw new InvalidDataException("Too many events in batch.");
        var list = new CoreEvent[count];
        for (int i = 0; i < count; i++)
            list[i] = new CoreEvent((CoreEventKind)r.ReadByte(), r.ReadSByte(), r.ReadSByte(), r.ReadInt32(), r.ReadSingle());
        return list;
    }

    /// <summary>Deserialize a batch of semantic events (tick discarded).</summary>
    public static CoreEvent[] DeserializeEvents(byte[] data) => DeserializeEvents(data, out _);
}
