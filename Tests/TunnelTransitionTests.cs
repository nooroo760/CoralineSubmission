using Coraline.Core;
using Coraline.Rendering;
using Xunit;

namespace Coraline.Tests;

public sealed class TunnelTransitionTests
{
    [Fact]
    public void ComputeState_IsInactive_DuringNormalGameplay()
    {
        var state = TunnelTransitionRenderer.ComputeState(new RenderSnapshot
        {
            CurrentPhase = StoryPhase.RealWorldIntro,
            TunnelTransitionProgress = 0f,
            SleepFadeProgress = 0f
        });

        Assert.False(state.IsTunnelActive);
        Assert.False(state.IsSleepActive);
        Assert.Equal(0f, state.TunnelAlpha);
        Assert.Equal(0f, state.SleepAlpha);
    }

    [Fact]
    public void ComputeState_AnimatesCoralineAndAlpha_DuringTunnelTransition()
    {
        var early = TunnelTransitionRenderer.ComputeState(new RenderSnapshot
        {
            CurrentPhase = StoryPhase.TunnelToOther,
            TunnelTransitionProgress = 0.20f
        });
        var late = TunnelTransitionRenderer.ComputeState(new RenderSnapshot
        {
            CurrentPhase = StoryPhase.TunnelToOther,
            TunnelTransitionProgress = 0.80f
        });

        Assert.True(early.IsTunnelActive);
        Assert.True(late.IsTunnelActive);
        Assert.False(early.IsSleepActive);
        Assert.True(early.TunnelAlpha > 0.2f);
        Assert.True(late.CoralineScale < early.CoralineScale);
        Assert.InRange(early.CoralineWalkFrame, 0, 3);
        Assert.InRange(late.CoralineWalkFrame, 0, 3);
    }

    [Fact]
    public void ComputeState_ActivatesSleepFade_AndClampsOutOfRangeValues()
    {
        var sleep = TunnelTransitionRenderer.ComputeState(new RenderSnapshot
        {
            CurrentPhase = StoryPhase.SleepToReal,
            SleepFadeProgress = 0.65f
        });
        var clamped = TunnelTransitionRenderer.ComputeState(new RenderSnapshot
        {
            CurrentPhase = StoryPhase.TunnelToOther,
            TunnelTransitionProgress = 2.5f,
            SleepFadeProgress = -1.0f
        });

        Assert.True(sleep.IsSleepActive);
        Assert.False(sleep.IsTunnelActive);
        Assert.True(sleep.SleepAlpha > 0.5f);

        Assert.Equal(1.0f, clamped.TunnelProgress);
        Assert.False(clamped.IsSleepActive);
        Assert.Equal(0f, clamped.SleepAlpha);
    }

    [Theory]
    [InlineData("tunnel_vertex.glsl")]
    [InlineData("tunnel_fragment.glsl")]
    public void TunnelShaders_ExistInOutputDirectory(string shaderFile)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders", shaderFile);
        Assert.True(File.Exists(path), $"Expected tunnel shader at {path}");
    }
}
