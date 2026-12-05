using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// LAN session over ENet (GDD v1.0.1 §1.7.3: host-authoritative, port 7777, 2–4 players):
/// - Host owns lobby (human slots, bot slots, P1..P4 genders, Map Combination, Seed &amp; CatalogVersion contract)
/// - Clients send packed <see cref="InputFrame"/> bytes (incl. sub-tick order) per tick
/// - Host broadcasts <see cref="MatchSnapshot"/> (UnreliableOrdered) AND <see cref="CoreEvent"/> bursts (Reliable).
/// </summary>
public partial class NetSession : Node
{
    public const int MaxPlayers = 4;

    private ENetMultiplayerPeer? _peer;
    // Host side: per-peer FIFO of packed InputFrames (one sent per client tick). Keeping a queue instead
    // of "latest byte wins" means bursts of packets no longer swallow short jump taps / release captures.
    private readonly Dictionary<long, Queue<byte>> _inputs = new();
    private readonly Dictionary<long, byte> _lastInput = new();
    private const int MaxInputQueue = 8;
    private const int InputQueueTarget = 2;
    private const byte HeldKeysMask = 0b0000_0111;  // Left | Right | Jump
    private const byte OneShotMask = 0b0111_1000;   // same-tick dir order + jump release capture
    private readonly HashSet<long> _leftSinceMatchStart = new();
    private bool _inMatch;
    private bool _matchSessionActive;

    public List<long> Slots { get; } = new();
    public List<CharacterGender> Genders { get; } = new();
    public MapCombination LobbyCombination { get; set; } = MapCombination.Random;
    public BotDifficulty LobbyBotDifficulty { get; set; } = BotDifficulty.Medium;
    public int ActivePort { get; private set; } = 7777;

    public bool IsHost { get; private set; }
    public bool IsOnline => _peer is not null;
    public long LocalId => IsOnline ? Multiplayer.GetUniqueId() : 1;
    public bool HasPeerLeftSinceMatchStart => _leftSinceMatchStart.Count > 0;
    public int LeftPeerCountSinceMatchStart => _leftSinceMatchStart.Count;
    public bool CanStartMatch => IsHost && Slots.Count >= 2;

    public event Action? LobbyChanged;
    public event Action<string>? Failed;
    public event Action<long[], CharacterGender[], MapCombination, BotDifficulty, int>? MatchStarted;
    public event Action<byte[]>? SnapshotReceived;
    public event Action<int, CoreEvent[]>? EventsReceived;
    public event Action<long>? PeerLeft;
    public event Action? HostLost;
    public event Action? ReturnedToLobby;

    public Error Host(int port, CharacterGender hostGender, MapCombination combo, BotDifficulty botDifficulty = BotDifficulty.Medium)
    {
        Leave();
        var peer = new ENetMultiplayerPeer();
        Error err = peer.CreateServer(port, MaxPlayers - 1);
        if (err != Error.Ok) return err;
        Attach(peer);
        ActivePort = port;
        IsHost = true;
        _matchSessionActive = false;
        _leftSinceMatchStart.Clear();
        LobbyCombination = combo;
        LobbyBotDifficulty = botDifficulty;
        Slots.Clear();
        Genders.Clear();
        Slots.Add(1);
        Genders.Add(hostGender);
        LobbyChanged?.Invoke();
        return Error.Ok;
    }

    public Error Join(string address, int port, CharacterGender localGender)
    {
        Leave();
        var peer = new ENetMultiplayerPeer();
        Error err = peer.CreateClient(address.Trim(), port);
        if (err != Error.Ok) return err;
        Attach(peer);
        ActivePort = port;
        IsHost = false;
        _pendingJoinGender = localGender;
        return Error.Ok;
    }

    private CharacterGender _pendingJoinGender;

    public void Leave()
    {
        if (_peer is not null)
        {
            Multiplayer.PeerConnected -= OnPeerConnected;
            Multiplayer.PeerDisconnected -= OnPeerDisconnected;
            Multiplayer.ConnectedToServer -= OnConnectedToServer;
            Multiplayer.ConnectionFailed -= OnConnectionFailed;
            Multiplayer.ServerDisconnected -= OnServerDisconnected;
            _peer.Close();
            Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
            _peer = null;
        }
        IsHost = false;
        _inMatch = false;
        _matchSessionActive = false;
        _leftSinceMatchStart.Clear();
        Slots.Clear();
        Genders.Clear();
        _inputs.Clear(); _lastInput.Clear();
    }

    public void AddBot()
    {
        if (!IsHost || _inMatch || Slots.Count >= MaxPlayers) return;
        Slots.Add(0);
        Genders.Add((Slots.Count % 2 == 0) ? CharacterGender.Female : CharacterGender.Male);
        BroadcastLobby();
    }

    public void RemoveBot()
    {
        if (!IsHost || _inMatch) return;
        int i = Slots.LastIndexOf(0);
        if (i < 0) return;
        Slots.RemoveAt(i);
        Genders.RemoveAt(i);
        BroadcastLobby();
    }

    public void ToggleLocalGender()
    {
        if (IsHost)
        {
            if (Genders.Count > 0)
            {
                Genders[0] = Genders[0] == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male;
                BroadcastLobby();
            }
        }
        else if (IsOnline)
        {
            RpcId(1, MethodName.RequestToggleGender);
        }
    }

    public void SetCombination(MapCombination combo)
    {
        if (!IsHost || _inMatch) return;
        LobbyCombination = combo;
        BroadcastLobby();
    }

    public void SetBotDifficulty(BotDifficulty difficulty)
    {
        if (!IsHost || _inMatch) return;
        LobbyBotDifficulty = difficulty;
        BroadcastLobby();
    }

    public void StartMatch(int seed)
    {
        if (!IsHost || Slots.Count < 2) return;
        Rpc(MethodName.ReceiveStart,
            Slots.ToArray(),
            Genders.Select(g => (byte)g).ToArray(),
            (byte)LobbyCombination,
            (byte)LobbyBotDifficulty,
            seed,
            LevelData.CurrentCatalogVersion);
    }

    public void EndMatch() => _inMatch = false;

    public void ReturnToLobby()
    {
        if (!IsHost) return;
        _inMatch = false;
        _matchSessionActive = false;
        _leftSinceMatchStart.Clear();
        _inputs.Clear(); _lastInput.Clear();
        BroadcastLobby();
        if (Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.ReceiveReturnToLobby);
        ReturnedToLobby?.Invoke();
    }

    internal void SimulateMatchActiveForVerify()
    {
        _inMatch = true;
        _matchSessionActive = true;
        _leftSinceMatchStart.Clear();
    }

    public void SendInput(byte keys)
    {
        if (IsOnline && !IsHost) RpcId(1, MethodName.ReceiveInput, keys);
    }

    /// <summary>
    /// Host: consume this tick's input for a peer. Call exactly once per simulation tick per peer.
    /// Pops one queued frame; if a backlog builds up it merges extra frames (never across a Jump
    /// press/release edge) so input latency stays low. With no fresh packet the held keys repeat but
    /// one-shot bits are cleared so they are not applied twice.
    /// </summary>
    public byte InputOf(long peerId)
    {
        if (_inputs.TryGetValue(peerId, out var q) && q.Count > 0)
        {
            byte b = q.Dequeue();
            while (q.Count > InputQueueTarget && ((q.Peek() ^ b) & 0b100) == 0)
            {
                byte next = q.Dequeue();
                if ((next & OneShotMask) == 0) next |= (byte)(b & OneShotMask);
                b = next;
            }
            _lastInput[peerId] = b;
            return b;
        }

        byte held = _lastInput.TryGetValue(peerId, out byte last) ? (byte)(last & HeldKeysMask) : (byte)0;
        _lastInput[peerId] = held;
        return held;
    }

    public void SendSnapshot(byte[] data)
    {
        if (IsHost && Multiplayer.GetPeers().Length > 0) Rpc(MethodName.ReceiveSnapshot, data);
    }

    public void SendEvents(byte[] data)
    {
        if (IsHost && Multiplayer.GetPeers().Length > 0) Rpc(MethodName.ReceiveEvents, data);
    }

    private void Attach(ENetMultiplayerPeer peer)
    {
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    private void OnConnectedToServer()
    {
        RpcId(1, MethodName.RegisterClientGender, (byte)_pendingJoinGender);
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
        Genders.Add(CharacterGender.Female);
        BroadcastLobby();
    }

    private void OnPeerDisconnected(long id) => HandlePeerDisconnected(id);

    internal void HandlePeerDisconnected(long id)
    {
        if (!IsHost) return;
        _inputs.Remove(id);
        _lastInput.Remove(id);
        int idx = Slots.IndexOf(id);
        if (idx >= 0)
        {
            Slots.RemoveAt(idx);
            if (idx < Genders.Count) Genders.RemoveAt(idx);
        }
        if (_inMatch || _matchSessionActive) _leftSinceMatchStart.Add(id);
        PeerLeft?.Invoke(id);
        if (!_inMatch) BroadcastLobby();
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
        if (Multiplayer.GetPeers().Length > 0)
            Rpc(MethodName.ReceiveLobby, Slots.ToArray(), Genders.Select(g => (byte)g).ToArray(), (byte)LobbyCombination, (byte)LobbyBotDifficulty);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RegisterClientGender(byte gender)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        int idx = Slots.IndexOf(sender);
        if (idx >= 0)
        {
            Genders[idx] = gender == (byte)CharacterGender.Female ? CharacterGender.Female : CharacterGender.Male;
            BroadcastLobby();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestToggleGender()
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        int idx = Slots.IndexOf(sender);
        if (idx >= 0)
        {
            Genders[idx] = Genders[idx] == CharacterGender.Male ? CharacterGender.Female : CharacterGender.Male;
            BroadcastLobby();
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveLobby(long[] slots, byte[] genders, byte combo, byte botDifficulty)
    {
        Slots.Clear();
        Slots.AddRange(slots);
        Genders.Clear();
        foreach (byte g in genders) Genders.Add((CharacterGender)g);
        LobbyCombination = (MapCombination)combo;
        LobbyBotDifficulty = botDifficulty <= (byte)BotDifficulty.Hard ? (BotDifficulty)botDifficulty : BotDifficulty.Medium;
        LobbyChanged?.Invoke();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveStart(long[] slots, byte[] genders, byte combo, byte botDifficulty, int seed, string catalogVersion)
    {
        if (catalogVersion != LevelData.CurrentCatalogVersion)
        {
            Leave();
            Failed?.Invoke($"Sai phiên bản catalog bản đồ ({catalogVersion} != {LevelData.CurrentCatalogVersion}).");
            return;
        }
        _inMatch = true;
        _matchSessionActive = true;
        _leftSinceMatchStart.Clear();
        _inputs.Clear(); _lastInput.Clear();
        var gArr = genders.Select(b => (CharacterGender)b).ToArray();
        var resolvedDiff = botDifficulty <= (byte)BotDifficulty.Hard ? (BotDifficulty)botDifficulty : BotDifficulty.Medium;
        if (!IsHost)
        {
            Slots.Clear(); Slots.AddRange(slots);
            Genders.Clear(); Genders.AddRange(gArr);
            LobbyCombination = (MapCombination)combo;
            LobbyBotDifficulty = resolvedDiff;
        }
        MatchStarted?.Invoke(slots.ToArray(), gArr, (MapCombination)combo, resolvedDiff, seed);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveReturnToLobby()
    {
        _inMatch = false;
        _matchSessionActive = false;
        _leftSinceMatchStart.Clear();
        _inputs.Clear(); _lastInput.Clear();
        ReturnedToLobby?.Invoke();
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
    private void ReceiveInput(byte keys)
    {
        if (!IsHost) return;
        long sender = Multiplayer.GetRemoteSenderId();
        if (!Slots.Contains(sender)) return;
        if (!_inputs.TryGetValue(sender, out var q)) _inputs[sender] = q = new Queue<byte>();
        q.Enqueue(keys);
        while (q.Count > MaxInputQueue) q.Dequeue();
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 2)]
    private void ReceiveSnapshot(byte[] data) => SnapshotReceived?.Invoke(data);

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = false, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 3)]
    private void ReceiveEvents(byte[] data)
    {
        try
        {
            var events = MatchSnapshot.DeserializeEvents(data, out int tick);
            EventsReceived?.Invoke(tick, events);
        }
        catch { /* ignore malformed batch */ }
    }

    public static string GetLocalIpsText()
    {
        var list = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                    string ip = ua.Address.ToString();
                    if (!ip.StartsWith("169.254.") && !list.Contains(ip)) list.Add(ip);
                }
            }
        }
        catch { /* fallback */ }
        return list.Count > 0 ? string.Join(" | ", list) : "127.0.0.1";
    }
}
