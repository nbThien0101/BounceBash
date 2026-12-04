using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Camera;

/// <summary>Leader-follow, rise-only camera (team note 03/12/2026, GDD §1.4.2).</summary>
public class ClimbCameraTests
{
    private const float Dt = 1f / 60f;

    private static ClimbCamera Make(float smoothing = 0f, float scroll = 0f) =>
        new(roofTop: 0f, mapBottom: 1280f, viewHeight: 360f, leaderAnchor: 0.6f, smoothing: smoothing, autoScroll: scroll);

    [Fact]
    public void Start_BottomOnMapFloor()
    {
        var cam = Make();

        Assert.Equal(920f, cam.Top);
        Assert.Equal(1280f, cam.Bottom);
    }

    [Fact]
    public void LeaderClimbs_CameraRisesToKeepLeaderAtAnchor()
    {
        var cam = Make();

        cam.Tick(Dt, leaderFeetY: 900f);

        Assert.Equal(900f - 360f * 0.6f, cam.Top, 3);
    }

    [Fact]
    public void LeaderFallsBack_CameraNeverLowers()
    {
        var cam = Make();
        cam.Tick(Dt, 700f);
        float high = cam.Top;

        cam.Tick(Dt, 1200f);
        cam.Tick(Dt, null);

        Assert.Equal(high, cam.Top);
    }

    [Fact]
    public void LeaderNearFloor_CameraDoesNotMove()
    {
        var cam = Make();

        cam.Tick(Dt, 1248f);

        Assert.Equal(920f, cam.Top);
    }

    [Fact]
    public void Smoothing_MovesPartwayTowardLeader()
    {
        var cam = Make(smoothing: 8f);

        cam.Tick(Dt, 500f);

        Assert.True(cam.Top < 920f && cam.Top > 500f - 216f);
    }

    [Fact]
    public void AutoScroll_RisesEvenWithLeaderLow()
    {
        var cam = Make(scroll: 16f);

        for (int i = 0; i < 60; i++) cam.Tick(Dt, 1248f);

        Assert.Equal(920f - 16f, cam.Top, 2);
    }

    [Fact]
    public void RoofCap_StopsAtRoof()
    {
        var cam = Make();

        cam.Tick(Dt, -500f);

        Assert.Equal(0f, cam.Top);
        Assert.True(cam.AtRoofCap);
    }

    [Fact]
    public void FallOff_OnlyWhenColliderTopBelowBottom()
    {
        var cam = Make();

        Assert.False(cam.HasFallenOff(1280f));
        Assert.True(cam.HasFallenOff(1280.5f));
    }
}
