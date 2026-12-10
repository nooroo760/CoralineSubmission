using Coraline.Core;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class MoodAndGardenVisualsTests
{
    [Fact]
    public void MoodPalette_ResolvesStoryAndClassicMoodsBackwardsCompatibly()
    {
        Assert.Equal(WorldMood.RealBoring, MoodPalette.ResolveEffectiveMood(
            new RenderSnapshot { ActiveWorld = WorldDimension.RealWorld, ActiveMood = WorldMood.RealBoring }));
        Assert.Equal(WorldMood.OtherNightmare, MoodPalette.ResolveEffectiveMood(
            new RenderSnapshot { ActiveWorld = WorldDimension.OtherWorld, ActiveMood = WorldMood.RealBoring }));
        Assert.Equal(WorldMood.OtherCozy, MoodPalette.ResolveEffectiveMood(
            new RenderSnapshot { ActiveWorld = WorldDimension.OtherWorld, ActiveMood = WorldMood.OtherCozy }));
        Assert.Equal(WorldMood.SpiderWebWorld, MoodPalette.ResolveEffectiveMood(
            new RenderSnapshot { ActiveWorld = WorldDimension.OtherWorld, ActiveMood = WorldMood.SpiderWebWorld }));
    }

    [Fact]
    public void MoodPalette_DrivesDistinctLightingFloorAndWallColorsAcrossMoods()
    {
        var boringLight = MoodPalette.GetLightSettings(WorldMood.RealBoring);
        var cozyLight = MoodPalette.GetLightSettings(WorldMood.OtherCozy);
        var nightmareLight = MoodPalette.GetLightSettings(WorldMood.OtherNightmare);

        Assert.NotEqual(boringLight.LightDirection, cozyLight.LightDirection);
        Assert.NotEqual(cozyLight.LightDirection, nightmareLight.LightDirection);
        Assert.NotEqual(boringLight.ClearColor, cozyLight.ClearColor);
        Assert.InRange(cozyLight.OtherWorldPostBlend, 0.1f, 0.4f);

        var gardenTurf = new TileRenderState(5, 17, IsWalkable: true, DiffersBetweenWorlds: false);
        var gardenWall = new TileRenderState(0, 18, IsWalkable: false, DiffersBetweenWorlds: false);

        var boringGrass = MoodPalette.GetFloorColor(gardenTurf, WorldMood.RealBoring);
        var cozyGrass = MoodPalette.GetFloorColor(gardenTurf, WorldMood.OtherCozy);
        var nightmareGrass = MoodPalette.GetFloorColor(gardenTurf, WorldMood.OtherNightmare);

        Assert.NotEqual(boringGrass, cozyGrass);
        Assert.NotEqual(cozyGrass, nightmareGrass);
        Assert.True(cozyGrass.Y > boringGrass.Y && cozyGrass.Z > boringGrass.Z); // lush glowing teal-green

        Assert.NotEqual(
            MoodPalette.GetWallColor(gardenWall, WorldMood.RealBoring),
            MoodPalette.GetWallColor(gardenWall, WorldMood.OtherCozy));
        Assert.NotEqual(
            MoodPalette.GetWallColor(gardenWall, WorldMood.OtherCozy),
            MoodPalette.GetWallColor(gardenWall, WorldMood.OtherNightmare));
    }

    [Fact]
    public void GardenPropsLayout_BuildsMoodSpecificGardenAndFeastWithoutBlockingWalkways()
    {
        var boringGarden = GardenPropsLayout.BuildGardenProps(WorldMood.RealBoring);
        var cozyGarden = GardenPropsLayout.BuildGardenProps(WorldMood.OtherCozy);
        var nightmareGarden = GardenPropsLayout.BuildGardenProps(WorldMood.OtherNightmare);

        Assert.True(boringGarden.Count >= 20);
        Assert.True(cozyGarden.Count >= 25);
        Assert.True(nightmareGarden.Count >= 25);

        // Blooming cozy flowers/lanterns have high luminance vs drab RealBoring shrubs
        Assert.Contains(cozyGarden, p => p.Color.Y > 0.90f);
        Assert.All(boringGarden, p => Assert.True(p.Color.X < 0.50f && p.Color.Y < 0.50f));
        // Nightmare briars include crimson thorn spikes
        Assert.Contains(nightmareGarden, p => p.Color.X > 0.65f && p.Color.Y < 0.25f);

        // GardenGate (12.5, 15.5) and GardenCenter (12.5, 18.5) remain unobstructed
        foreach (var clearPt in new[] { new Vector2(12.5f, 15.5f), new Vector2(12.5f, 18.5f) })
        {
            foreach (var part in cozyGarden)
            {
                Assert.True((new Vector2(part.Position.X, part.Position.Z) - clearPt).Length >= 1.2f);
            }
        }

        Assert.Empty(GardenPropsLayout.BuildMoodFeastProps(WorldMood.RealBoring));
        Assert.NotEmpty(GardenPropsLayout.BuildMoodFeastProps(WorldMood.OtherCozy));
        Assert.Empty(GardenPropsLayout.BuildMoodFeastProps(WorldMood.OtherNightmare));
    }

    [Fact]
    public void RoomFurnitureAndOutlines_AdaptAcrossAllWorldMoods()
    {
        var boring = PropPlacementLayout.BuildRoomFurniture(WorldMood.RealBoring);
        var cozy = PropPlacementLayout.BuildRoomFurniture(WorldMood.OtherCozy);
        var nightmare = PropPlacementLayout.BuildRoomFurniture(WorldMood.OtherNightmare);

        Assert.Equal(boring.Count, cozy.Count);
        Assert.Equal(cozy.Count, nightmare.Count);
        Assert.NotEqual(boring[0].Color, cozy[0].Color);
        Assert.NotEqual(cozy[0].Color, nightmare[0].Color);

        Assert.NotEqual(
            ComicOutlineRenderer.GetStyle(WorldMood.OtherCozy),
            ComicOutlineRenderer.GetStyle(WorldMood.OtherNightmare));
    }
}
