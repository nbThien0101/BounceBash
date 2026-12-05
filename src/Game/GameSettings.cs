using System;
using BounceBash.Core;
using Godot;

namespace BounceBash.Game;

/// <summary>
/// Shared user preferences (volume, brightness, trajectory preview, local gender, map combination).
/// </summary>
public sealed class GameSettings
{
    private float _musicVolume = 0.75f;
    private float _sfxVolume = 0.85f;
    private float _brightness = 1.0f;

    public AudioManager? Audio { get; set; }

    public event Action<float>? BrightnessChanged;

    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            _musicVolume = Mathf.Clamp(value, 0f, 1f);
            Audio?.SyncBusVolumes(_musicVolume, _sfxVolume);
        }
    }

    public float SfxVolume
    {
        get => _sfxVolume;
        set
        {
            _sfxVolume = Mathf.Clamp(value, 0f, 1f);
            Audio?.SyncBusVolumes(_musicVolume, _sfxVolume);
        }
    }

    public float Brightness
    {
        get => _brightness;
        set
        {
            _brightness = Mathf.Clamp(value, 0.65f, 1.30f);
            BrightnessChanged?.Invoke(_brightness);
        }
    }

    public bool ShowTrajectoryPreview { get; set; } = true;
    public CharacterGender LocalGender { get; set; } = CharacterGender.Male;
    public MapCombination SelectedCombination { get; set; } = MapCombination.Random;
    public BotDifficulty SelectedBotDifficulty { get; set; } = BotDifficulty.Medium;
}
