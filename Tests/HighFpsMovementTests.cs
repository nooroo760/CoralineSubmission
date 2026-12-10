using Coraline.Core;
using Coraline.GameLogic;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class HighFpsMovementTests
{
    private sealed class IdleInput : IInputProvider
    {
        public Vector2 GetMovementAxes() => Vector2.Zero;
        public bool IsSprintHeld() => false;
        public bool IsToggleWorldPressed() => false;
        public bool IsInteractHeld() => false;
        public bool IsDistractionPressed() => false;
    }

    [Fact]
    public void StoryNpcWalker_ParentsPatrolContinuously_At667FpsMicroSteps()
    {
        var map = MapLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json"));
        var director = new StoryDirector(map, new GameEventBus());
        var input = new IdleInput();

        var snap0 = director.CreateSnapshot();
        var mom0 = snap0.Entities.First(e => e.Type == EntityType.RealMom).Position;
        var dad0 = snap0.Entities.First(e => e.Type == EntityType.RealDad).Position;

        // Simulate 1.8 seconds at ~667 FPS (dt = 0.0015s -> step^2 < 1e-5!)
        for (var i = 0; i < 1200; i++)
            director.Step(0.0015f, input);

        var snap1 = director.CreateSnapshot();
        var mom1 = snap1.Entities.First(e => e.Type == EntityType.RealMom).Position;
        var dad1 = snap1.Entities.First(e => e.Type == EntityType.RealDad).Position;

        Assert.True((mom1 - mom0).Length > 1.2f, $"RealMom moved only {(mom1 - mom0).Length:F4} units at 667 FPS.");
        Assert.True((dad1 - dad0).Length > 1.2f, $"RealDad moved only {(dad1 - dad0).Length:F4} units at 667 FPS.");
    }

    [Fact]
    public void CharacterAnimator_BuildsWalkStrideSmoothly_At667FpsMicroSteps()
    {
        var animator = new CharacterAnimator();
        var camRight = new Vector3(1f, 0f, 1f).Normalized();
        var pos = new Vector2(10.5f, 4.5f);
        CharacterAnimPose lastPose = default;

        for (var i = 0; i < 200; i++)
        {
            pos.X += 1.18f * 0.0015f;
            lastPose = animator.SamplePose(new(201, EntityType.RealMom, pos, 0f, "Busy", WorldDimension.RealWorld), camRight, i * 0.0015f, 0.0015f);
        }

        Assert.True(lastPose.StrideAmount > 0.20f, $"Expected animated walk stride at 667 FPS, got {lastPose.StrideAmount}.");
    }
}
