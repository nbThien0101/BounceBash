using System;
using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Level;

public class LevelDataTests
{
    private const string TwoStepJson = """
    {
      "id": "test",
      "tile_size": 16,
      "width_tiles": 40,
      "height_tiles": 40,
      "spawn": { "x": 5, "y": 38 },
      "goal": { "x": 30, "y": 28, "w": 4, "h": 4 },
      "platforms": [
        { "x": 0, "y": 38, "w": 40, "h": 2, "kind": "ground" },
        { "x": 10, "y": 32, "w": 8, "kind": "S", "surface": "slick" },
        { "x": 24, "y": 26, "w": 8, "kind": "R" }
      ]
    }
    """;

    [Fact]
    public void Parse_SnakeCaseJson_ReadsAllFields()
    {
        var level = LevelData.Parse(TwoStepJson);

        Assert.Equal(16, level.TileSize);
        Assert.Equal(640f, level.WidthPx);
        Assert.Equal(3, level.Platforms.Count);
        Assert.Equal(SurfaceKind.Slick, level.Platforms[1].Surface);
    }

    [Fact]
    public void RespawnCandidates_AreTopCentresInPixels()
    {
        var level = LevelData.Parse(TwoStepJson);

        var c = level.RespawnCandidates();

        Assert.Equal(new RespawnCandidate(14 * 16, 32 * 16, true, 1), c[1]);
    }

    [Fact]
    public void Parse_PlatformOutsideMap_Throws()
    {
        string bad = TwoStepJson.Replace("\"x\": 24, \"y\": 26, \"w\": 8", "\"x\": 36, \"y\": 26, \"w\": 8");

        Assert.Throws<FormatException>(() => LevelData.Parse(bad));
    }

    [Fact]
    public void Validator_StepsOfSixTiles_AllReachable()
    {
        var level = LevelData.Parse(TwoStepJson);

        var problems = LevelValidator.FindUnreachable(level, Tuning.GddPreset());

        Assert.Empty(problems);
    }

    [Fact]
    public void Validator_PlatformTwelveTilesUp_IsUnreachable()
    {
        // 12 tiles = 192 px, above the ~149 px max rise.
        string tooHigh = TwoStepJson.Replace("\"x\": 24, \"y\": 26", "\"x\": 24, \"y\": 20");
        var level = LevelData.Parse(tooHigh);

        var problems = LevelValidator.FindUnreachable(level, Tuning.GddPreset());

        Assert.Single(problems);
    }

    [Fact]
    public void JumpLimits_MatchGddFigures()
    {
        var t = Tuning.GddPreset();

        Assert.Equal(148.6f, JumpLimits.MaxRise(t), 1);
        Assert.Equal(238f, JumpLimits.MaxReachLevel(t), 0);
    }
}
