using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// LAN session over ENet (GDD v1.0.1 §1.7: host-authoritative, port 7777, 2–4 players).
/// The host owns the lobby (humans + bot slots) and the simulation; clients send
/// one input byte per tick and draw the snapshots the host broadcasts.
///
/// Lives at /root/Main/NetSession on every peer so RPC paths match.
/// Slot encoding on the wire: peer id per slot, 0 = bot.
/// </summary>
public partial class NetSession : Node
{
    /// <summary>Most players in a match.</summary>
    public const int MaxPlayers = 4;

    private ENetMultiplayerPeer? _peer;
    private readonly Dictionary<long, byte> _inputs = new();
    private bool _inMatch;

    /// <summary>Lobby slots in player order: peer id, or 0 for a bot. Host is 1.</summary>
    public List<long> Slots { get; } = new();

    /// <summary>True while hosting.</summary>
    public bool IsHost { get; private set; }

    /// <summary>True while hosting or connected/connecting as a client.</summary>
    public bool IsOnline => _peer is not null;

    /// <summary>This peer's id (1 on the host).</summary>
    public long LocalId => IsOnline ? Multiplayer.GetUniqueId() : 1;

    /// <summary>Lobby changed (host: after any change; client: when the host broadcasts).</summary>
    public event Action? LobbyChanged;

    /// <summary>Connection could not be made, or was refused.</summary>
    public event Action<string>? Failed;

    /// <summary>The host started a match with these slots.</summary>
    public event Action<long[]>? MatchStarted;

    /// <summary>Client: a snapshot arrived.</summary>
    public event Action<byte[]>? SnapshotReceived;

    /// <summary>Host: a client left during a match (its peer id).</summary>
    public event Action<long>? PeerLeft;

    /// <summary>Client: the host went away.</summary>
    public event Action? HostLost;

    /// <summary>Open a server on <paramref name="port"/>.</summary>
    public Error Host(int port)
    {
        Leave();
        var peer = new ENetMultiplayerPeer();
        Error err = peer.CreateServer(port, MaxPlayers - 1);
        if (err != Error.Ok) return err;
        Attach(peer);
        IsHost = true;
        Slots.Clear();
        Slots.Add(1);
        LobbyChanged?.Invoke();
        return Error.Ok;
    }

    /// <summary>Connect to a host.</summary>
    public Error Join(string address, int port)
    {
        Leave();
        var peer = new ENetMultiplayerPeer();
        Error err = peer.CreateClient(address, port);
        if (err != Error.Ok) return err;
        Attach(peer);
        IsHost = false;
        return Error.Ok;
    }

    /// <summary>Close the connection and forget the lobby.</summary>
    public void Leave()
    {
        if (_peer is not null)
        {
            Multiplayer.PeerConnected -= OnPeerConnected;
            Multiplayer.PeerDisconnected -= OnPeerDisconnected;
            Multiplayer.ConnectionFailed -= OnConnectionFailed;
            Multiplayer.ServerDisconnected -= OnServerDisconnected;
            _peer.Close();
            Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
            _peer = null;
        }
        IsHost = false;
        _inMatch = false;
        Slots.Clear();
        _inputs.Clear();
    }

    /// <summary>Host: add a bot slot if there is room.</summary>
    public void AddBot()
    {
        if (!IsHost || _inMatch || Slots.Count >= MaxPlayers) return;
        Slots.Add(0);
        BroadcastLobby();
    }

    /// <summary>Host: remove the last bot slot.</summary>
    public void RemoveBot()
    {
        if (!IsHost || _inMatch) return;
        int i = Slots.LastIndexOf(0);
        if (i < 0) return;
        Slots.RemoveAt(i);
        BroadcastLobby();
    }

    /// <summary>Host: start (or restart) a match for everyone.</summary>
    public void StartMatch()
    {
        if (!IsHost || Slots.Count < 2) return;
        Rpc(MethodName.ReceiveStart, Slots.ToArray());
    }

    /// <summary>Host: back to the lobby state after a match.</summary>
    public void EndMatch() => _inMatch = false;

    /// <summary>Client: send this tick's keys to the host.</summary>
    public void SendInput(byte keys)
    {
        if (IsOnline && !IsHost) RpcId(1, MethodName.ReceiveInput, keys);
    }

    /// <summary>Host: last keys received from a peer (0 if none).</summary>
    public byte InputOf(long peerId) => _inputs.TryGetValue(peerId, out byte b) ? b : (byte)0;

    /// <summary>Host: broadcast a snapshot to every client.</summary>
    public void SendSnapshot(byte[] data)
    {
        if (IsHost && Multiplayer.GetPeers().Length > 0) Rpc(MethodName.ReceiveSnapshot, data);
    }

    private void Attach(ENetMultiplayerPeer peer)
    {
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    private void OnPeerConnected(long id)
    {
        if (!IsHost || id == 1) return;
        if (_inMatch || Slots.Count >= MaxPlayers)
        {
            _peer?.DisconnectPeer((int)id);
            return;
        }
        Slots.Add(id);
        BroadcastLobby();
    }

    private void OnPeerDisconnected(long id)
    {
        if (!IsHost) return;
        _inputs.Remove(id);
        if (_inMatch) { PeerLeft?.Invoke(id); return; }
        Slots.Remove(id);
        BroadcastLobby();
    }

    private void OnConnectionFailed()
    {
        Leave();
        Failed?.Invoke("Không kết nối được tới host.");
    }

    private void OnServerDisconnected()
    {
        Leave();
        HostLost?.Invoke();
    }

    private void BroadcastLobby()
    {
        LobbyChanged?.Invoke();
        if (Multiplayer.GetPeers().Length > 0) Rpc(MethodName.ReceiveLobby, Slots.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveLobby(long[] slots)
    {
        Slots.Clear();
        Slots.AddRange(slots);
        LobbyChanged?.Invoke();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveStart(long[] slots)
    {
        _inMatch = true;
        _inputs.Clear();
        if (!IsHost) { Slots.Clear(); Slots.AddRange(slots); }
        MatchStarted?.Invoke(slots.ToArray());
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
    private void ReceiveInput(byte keys)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (Slots.Contains(sender)) _inputs[sender] = keys;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    private void ReceiveSnapshot(byte[] data) => SnapshotReceived?.Invoke(data);
}
