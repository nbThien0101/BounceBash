using System.Collections.Generic;
using BounceBash.Core;
using Godot;

namespace BounceBash.Audio;

public enum BgmTrack
{
    None = 0,
    Sector1Forest = 1,
    Sector2Mountain = 2,
    Sector3Temple = 3,
    TemplePeak = 4
}

/// <summary>
/// Centralized Audio / Music / SFX / Voice controller (TV2 SFX-01..03, GDD v1.0.1 Section 1.6.4-1.6.5):
/// - Manages 3 dedicated Godot Audio Buses: Music, SFX, Voice.
/// - Enforces per-event cooldowns, impact velocity thresholds, and voice polyphony caps
///   to prevent audio spam in 2-4 player PvP/Bot/LAN matches.
/// - Handles dynamic Sector 1 -> Sector 2 -> Sector 3 (Temple) -> Temple GoalZone Peak looping BGM.
/// - Strictly presentation-only: contains ZERO gameplay or physics logic.
/// </summary>
public partial class AudioManager : Node
{
    public const string BusMusic = "Music";
    public const string BusSfx = "SFX";
    public const string BusVoice = "Voice";

    public BgmTrack ActiveBgmTrack { get; private set; } = BgmTrack.None;
    public int LastSfxTriggerCount { get; private set; }
    public int SuppressedSpamCount { get; private set; }

    private readonly Dictionary<string, AudioStream> _streams = [];
    private readonly List<AudioStreamPlayer> _sfxPool = [];
    private readonly List<AudioStreamPlayer> _voicePool = [];
    private AudioStreamPlayer _bgmPlayer = null!;

    private readonly Dictionary<string, ulong> _lastEventMsec = [];

    private static readonly string[] AllAudioKeys =
    [
        "sfx_charge", "sfx_jump", "sfx_bounce", "sfx_fall", "sfx_item", "sfx_victory",
        "sfx_land", "sfx_collision", "sfx_respawn", "sfx_recovery", "sfx_lock",
        "sfx_trap_warn", "sfx_trap_break", "sfx_trap_restore",
        "sfx_goal_tick", "sfx_contested", "sfx_goal_reset",
        "voice_male_jump", "voice_female_jump", "voice_male_oof", "voice_female_oof",
        "bgm_sector1_forest", "bgm_sector2_mountain", "bgm_sector3_temple", "bgm_temple_peak"
    ];

    public override void _Ready()
    {
        EnsureAudioBuses();
        LoadStreams();
        BuildPools();
        SyncBusVolumes(GameSession.Instance?.MusicVolume ?? 0.8f, GameSession.Instance?.SfxVolume ?? 0.85f);
    }

    private static void EnsureAudioBuses()
    {
        EnsureBusExists(BusMusic);
        EnsureBusExists(BusSfx);
        EnsureBusExists(BusVoice);
    }

    private static void EnsureBusExists(string busName)
    {
        if (AudioServer.GetBusIndex(busName) >= 0)
        {
            return;
        }
        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, busName);
        AudioServer.SetBusSend(idx, "Master");
    }

    private void LoadStreams()
    {
        foreach (string key in AllAudioKeys)
        {
            string path = $"res://Assets/Audio/{key}.wav";
            if (!ResourceLoader.Exists(path))
            {
                continue;
            }
            var stream = GD.Load<AudioStream>(path);
            if (stream != null)
            {
                if (key.StartsWith("bgm_") && stream is AudioStreamWav wav && wav.LoopMode == AudioStreamWav.LoopModeEnum.Disabled)
                {
                    wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                    wav.LoopBegin = 0;
                    if (wav.Format == AudioStreamWav.FormatEnum.Format16Bits)
                    {
                        wav.LoopEnd = wav.Data.Length / (wav.Stereo ? 4 : 2);
                    }
                }
                _streams[key] = stream;
            }
        }
    }

    private void BuildPools()
    {
        for (int i = 0; i < 8; i++)
        {
            var p = new AudioStreamPlayer { Bus = BusSfx };
            AddChild(p);
            _sfxPool.Add(p);
        }

        // Cap simultaneous vocal efforts to 3 voices (GDD 1.6.5: avoid vocal mud in 4P matches)
        for (int i = 0; i < 3; i++)
        {
            var p = new AudioStreamPlayer { Bus = BusVoice };
            AddChild(p);
            _voicePool.Add(p);
        }

        _bgmPlayer = new AudioStreamPlayer { Bus = BusMusic };
        AddChild(_bgmPlayer);
    }

    public void SyncBusVolumes(float musicLinear, float sfxLinear)
    {
        SetBusLinearVolume(BusMusic, musicLinear);
        SetBusLinearVolume(BusSfx, sfxLinear);
        SetBusLinearVolume(BusVoice, sfxLinear * 0.92f);
    }

    private static void SetBusLinearVolume(string busName, float linear)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx < 0)
        {
            return;
        }
        if (linear <= 0.01f)
        {
            AudioServer.SetBusMute(idx, true);
        }
        else
        {
            AudioServer.SetBusMute(idx, false);
            AudioServer.SetBusVolumeDb(idx, Mathf.LinearToDb(Mathf.Clamp(linear, 0.01f, 1.0f)));
        }
    }

    public void SetMusicForSector(int sectorIndex, bool isTemplePeak, bool isInMatch)
    {
        BgmTrack desired;
        if (!isInMatch)
        {
            desired = BgmTrack.Sector1Forest;
        }
        else if (isTemplePeak && sectorIndex >= 2)
        {
            desired = BgmTrack.TemplePeak;
        }
        else
        {
            desired = sectorIndex switch
            {
                >= 2 => BgmTrack.Sector3Temple,
                1 => BgmTrack.Sector2Mountain,
                _ => BgmTrack.Sector1Forest
            };
        }

        if (desired == ActiveBgmTrack && _bgmPlayer.Playing)
        {
            return;
        }

        ActiveBgmTrack = desired;
        string key = desired switch
        {
            BgmTrack.Sector1Forest => "bgm_sector1_forest",
            BgmTrack.Sector2Mountain => "bgm_sector2_mountain",
            BgmTrack.Sector3Temple => "bgm_sector3_temple",
            BgmTrack.TemplePeak => "bgm_temple_peak",
            _ => ""
        };

        if (!string.IsNullOrEmpty(key) && _streams.TryGetValue(key, out var stream))
        {
            _bgmPlayer.Stream = stream;
            _bgmPlayer.VolumeDb = isInMatch ? -6.0f : -11.0f;
            _bgmPlayer.Play();
        }
    }

    public void StopMusic()
    {
        ActiveBgmTrack = BgmTrack.None;
        _bgmPlayer.Stop();
    }

    // --- Event-Mapped Audio Cues (GDD v1.0.1 Section 1.6.4-1.6.5 & TV2 SFX-01..02) ---

    public void PlayChargePulse(float chargeRatio, bool increasing, bool isBot)
    {
        // Slightly quieter for AI bots so human charge feedback stays foregrounded
        float vol = isBot ? 0.14f : 0.28f;
        float pitch = increasing
            ? Mathf.Lerp(0.85f, 1.38f, chargeRatio)
            : Mathf.Lerp(0.80f, 1.28f, chargeRatio);
        PlayPooled(_sfxPool, "sfx_charge", "charge_pulse", 180, pitch, vol);
    }

    public void PlayJumpRelease(CharacterGender gender, float chargeRatio, bool isBot)
    {
        float volScale = isBot ? 0.62f : 1.0f;
        float pitch = Mathf.Lerp(0.92f, 1.24f, chargeRatio);
        PlayPooled(_sfxPool, "sfx_jump", isBot ? "jump_bot" : "jump_human", 70, pitch, 0.72f * volScale);

        string voiceKey = gender == CharacterGender.Female ? "voice_female_jump" : "voice_male_jump";
        PlayPooled(_voicePool, voiceKey, isBot ? "v_jump_bot" : "v_jump_human", 140, Mathf.Lerp(0.95f, 1.12f, chargeRatio), 0.52f * volScale);
    }

    public void PlayLand(float impactSpeed, bool isBot)
    {
        if (impactSpeed < 120f)
        {
            return;
        }
        float norm = Mathf.Clamp((impactSpeed - 120f) / 420f, 0.2f, 1.0f);
        float vol = (isBot ? 0.35f : 0.55f) * norm;
        PlayPooled(_sfxPool, "sfx_land", isBot ? "land_bot" : "land_human", 110, Mathf.Lerp(1.08f, 0.85f, norm), vol);
    }

    public void PlayWallBounce(float impactSpeed, bool isBot)
    {
        if (impactSpeed < 60f)
        {
            return;
        }
        float norm = Mathf.Clamp(impactSpeed / 360f, 0.35f, 1.0f);
        PlayPooled(_sfxPool, "sfx_bounce", "wall_bounce", 95, Mathf.Lerp(0.86f, 1.16f, norm), (isBot ? 0.48f : 0.72f) * norm);
    }

    public void PlayPlayerCollision(float impulseMagnitude, CharacterGender affectedGender)
    {
        if (impulseMagnitude < 95f)
        {
            return;
        }
        float norm = Mathf.Clamp(impulseMagnitude / 320f, 0.45f, 1.0f);
        PlayPooled(_sfxPool, "sfx_collision", "player_col", 120, Mathf.Lerp(0.90f, 1.18f, norm), 0.85f * norm);

        if (impulseMagnitude >= 135f)
        {
            string voiceKey = affectedGender == CharacterGender.Female ? "voice_female_oof" : "voice_male_oof";
            PlayPooled(_voicePool, voiceKey, "player_oof", 200, Mathf.Lerp(0.94f, 1.08f, norm), 0.65f * norm);
        }
    }

    public void PlayFallLostLife(CharacterGender gender)
    {
        PlayPooled(_sfxPool, "sfx_fall", "fall_sfx", 180, 1.0f, 0.85f);
        string voiceKey = gender == CharacterGender.Female ? "voice_female_oof" : "voice_male_oof";
        PlayPooled(_voicePool, voiceKey, "fall_voice", 220, 0.84f, 0.72f);
    }

    public void PlayRespawn()
    {
        PlayPooled(_sfxPool, "sfx_respawn", "respawn", 150, 1.0f, 0.68f);
    }

    public void PlayItemEffect(ItemEffectType type)
    {
        switch (type)
        {
            case ItemEffectType.Recovery:
                PlayPooled(_sfxPool, "sfx_recovery", "item_recovery", 120, 1.0f, 0.80f);
                break;
            case ItemEffectType.DirectionLock:
                PlayPooled(_sfxPool, "sfx_lock", "item_lock", 120, 1.0f, 0.82f);
                break;
            default:
                PlayPooled(_sfxPool, "sfx_item", "item_nullifier", 120, 1.15f, 0.80f);
                break;
        }
    }

    public void PlayTrapCue(string cue)
    {
        switch (cue)
        {
            case "warn":
                PlayPooled(_sfxPool, "sfx_trap_warn", "trap_warn", 200, 1.0f, 0.55f);
                break;
            case "break":
                PlayPooled(_sfxPool, "sfx_trap_break", "trap_break", 200, 1.0f, 0.72f);
                break;
            case "restore":
                PlayPooled(_sfxPool, "sfx_trap_restore", "trap_restore", 200, 1.0f, 0.50f);
                break;
        }
    }

    public void PlayGoalCue(string cue)
    {
        switch (cue)
        {
            case "tick":
                PlayPooled(_sfxPool, "sfx_goal_tick", "goal_tick", 900, 1.0f, 0.45f);
                break;
            case "contested":
                PlayPooled(_sfxPool, "sfx_contested", "goal_contested", 400, 1.0f, 0.75f);
                break;
            case "reset":
                PlayPooled(_sfxPool, "sfx_goal_reset", "goal_reset", 280, 1.0f, 0.65f);
                break;
            case "victory":
                PlayPooled(_sfxPool, "sfx_victory", "goal_victory", 400, 1.0f, 0.92f);
                break;
        }
    }

    public void PlayGenericSfx(string name, float pitchScale = 1.0f, float volumeMultiplier = 1.0f)
    {
        PlayPooled(_sfxPool, name, name, 60, pitchScale, volumeMultiplier);
    }

    private bool PlayPooled(
        List<AudioStreamPlayer> pool,
        string streamKey,
        string cooldownKey,
        ulong cooldownMs,
        float pitchScale,
        float volumeMultiplier)
    {
        if (!_streams.TryGetValue(streamKey, out var stream))
        {
            return false;
        }

        ulong now = Time.GetTicksMsec();
        if (_lastEventMsec.TryGetValue(cooldownKey, out ulong last) && now - last < cooldownMs)
        {
            SuppressedSpamCount++;
            return false;
        }

        foreach (var player in pool)
        {
            if (!player.Playing)
            {
                _lastEventMsec[cooldownKey] = now;
                player.Stream = stream;
                player.PitchScale = Mathf.Clamp(pitchScale, 0.5f, 2.2f);
                player.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(volumeMultiplier, 0.01f, 1.0f));
                player.Play();
                LastSfxTriggerCount++;
                return true;
            }
        }

        SuppressedSpamCount++;
        return false;
    }
}
