using Coraline.Core;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class ExteriorSurroundingsTests
{
    [Fact]
    public void GetTerrainGroundColor_DiffersAcrossWorldMoods()
    {
        var real = ExteriorSurroundingsLayout.GetTerrainGroundColor(WorldMood.RealBoring);
        var cozy = ExteriorSurroundingsLayout.GetTerrainGroundColor(WorldMood.OtherCozy);
        var nightmare = ExteriorSurroundingsLayout.GetTerrainGroundColor(WorldMood.OtherNightmare);

        Assert.NotEqual(real, cozy);
        Assert.True(cozy.Y > real.Y);
        Assert.True(nightmare.Z > nightmare.X);
    }

    [Fact]
    public void BuildSurroundings_PlacesPorchWellFenceAndTreesStrictlyOutsidePlayableMap()
    {
        var props = ExteriorSurroundingsLayout.BuildSurroundings(WorldMood.RealBoring, hasGarden: true, isSpiderArena: false);

        Assert.True(props.Count >= 60);
        Assert.Contains(props, p => p.Position.X < -1.0f); // West porch, walkway & Old Well
        Assert.Contains(props, p => p.Position.Z < -1.0f); // North fence & trees
        Assert.Contains(props, p => p.Position.X > 24.5f); // East forest border
        Assert.Contains(props, p => p.Position.Z > 22.5f); // South treeline

        foreach (var part in props)
        {
            var insideIndoorHouse = part.Position.X >= 0f && part.Position.X <= 24f && part.Position.Z >= 0f && part.Position.Z <= 22f;
            Assert.False(insideIndoorHouse, $"Exterior prop at {part.Position} clipped into map tiles.");
        }
    }

    [Fact]
    public void GatherAllProps_IncludesExteriorSurroundingsInHouseModes()
    {
        var houseOnly = new RenderSnapshot { ActiveMood = WorldMood.OtherCozy, CurrentPhase = StoryPhase.OtherWorldCozy };
        var parts = PrimitivePropsRenderer.GatherAllProps(houseOnly, WorldMood.OtherCozy);

        Assert.Contains(parts, p => p.Position.X < -4.0f);
    }
}
