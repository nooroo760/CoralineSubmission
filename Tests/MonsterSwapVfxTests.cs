using Coraline.Core;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class MonsterSwapVfxTests
{
    [Fact]
    public void ModelLibrary_SwapsOtherParentsToMonsterModels_ByWorldMoodOrStateTag()
    {
        var cozyMom = new EntityRenderState(203, EntityType.OtherMom, Vector2.Zero, 0f, "Cozy", WorldDimension.OtherWorld);
        var cozyDad = new EntityRenderState(204, EntityType.OtherDad, Vector2.Zero, 0f, "Cozy", WorldDimension.OtherWorld);
        var taggedMom = cozyMom with { StateTag = "Monster" };

        Assert.Equal(StoryModelManifest.OtherMom, ModelLibrary.ResolveModelFile(cozyMom, WorldMood.OtherCozy));
        Assert.Equal(StoryModelManifest.OtherDad, ModelLibrary.ResolveModelFile(cozyDad, WorldMood.OtherCozy));
        Assert.Equal(StoryModelManifest.OtherMomMonster, ModelLibrary.ResolveModelFile(cozyMom, WorldMood.OtherNightmare));
        Assert.Equal(StoryModelManifest.OtherDadMonster, ModelLibrary.ResolveModelFile(cozyDad, WorldMood.OtherNightmare));
        Assert.Equal(StoryModelManifest.OtherMomMonster, ModelLibrary.ResolveModelFile(taggedMom, WorldMood.OtherCozy));
    }

    [Fact]
    public void PropPlacementLayout_AddsLockedBarsAndChains_WhenSmallDoorIsLocked()
    {
        var doorPos = new Vector2(1.5f, 7.5f);
        var normal = PropPlacementLayout.BuildSmallDoorArch(doorPos, unlocked: false, WorldDimension.OtherWorld, isLocked: false);
        var locked = PropPlacementLayout.BuildSmallDoorArch(doorPos, unlocked: false, WorldDimension.OtherWorld, isLocked: true);

        Assert.Equal(5, normal.Count);
        Assert.Equal(12, locked.Count);
        Assert.Equal(3, locked.Skip(5).Count(p => p.Shape == PropShape.Cylinder && p.Scale.Y > 1.0f));
        Assert.True(locked[4].Color.X > locked[4].Color.Y);
    }

    [Fact]
    public void MonsterSwapVfxController_TriggersShakeAndFracture_WhenRefusalLocksDoorAndMoodShifts()
    {
        var vfx = new MonsterSwapVfxController();
        var offerSnap = new RenderSnapshot
        {
            CurrentPhase = StoryPhase.ButtonOffer,
            ActiveMood = WorldMood.OtherCozy,
            ActiveWorld = WorldDimension.OtherWorld,
            IsSmallDoorLocked = false
        };
        var trapSnap = new RenderSnapshot
        {
            CurrentPhase = StoryPhase.NightmareHunt,
            ActiveMood = WorldMood.OtherNightmare,
            ActiveWorld = WorldDimension.OtherWorld,
            IsSmallDoorLocked = true
        };

        var initial = vfx.Update(offerSnap, 0.016f);
        Assert.False(initial.IsActive);
        Assert.Equal(0.0f, initial.FractureIntensity);
        Assert.Equal(Vector3.Zero, initial.ShakeOffset);

        var burst = vfx.Update(trapSnap, 0.05f);
        Assert.True(burst.IsActive);
        Assert.True(burst.FractureIntensity > 0.8f);
        Assert.True(burst.ShakeOffset.LengthSquared > 0.0f);

        var settled = vfx.Update(trapSnap, MonsterSwapVfxController.BurstDurationSeconds + 0.1f);
        Assert.False(settled.IsActive);
        Assert.Equal(0.0f, settled.FractureIntensity);
        Assert.Equal(Vector3.Zero, settled.ShakeOffset);
    }

    [Fact]
    public void ColorDrainPostProcessor_ClampsFractureIntensity_AndShaderDeclaresUniform()
    {
        var snapshot = new RenderSnapshot { ActiveMood = WorldMood.OtherNightmare, DetectionPercent = 50f };

        Assert.Equal(0.75f, ColorDrainPostProcessor.ComputeEffects(snapshot, 0.75f).FractureIntensity);
        Assert.Equal(1.0f, ColorDrainPostProcessor.ComputeEffects(snapshot, 1.5f).FractureIntensity);
        Assert.Equal(0.0f, ColorDrainPostProcessor.ComputeEffects(snapshot, -0.2f).FractureIntensity);

        var shaderPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders", "post_colordrain.glsl");
        Assert.Contains("uFractureIntensity", File.ReadAllText(shaderPath));
    }
}
