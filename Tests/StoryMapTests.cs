using Coraline.AI;
using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class StoryMapTests
{
    private static LevelMap LoadStoryMap()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json");
        return MapLoader.LoadFromFile(path);
    }

    [Fact]
    public void StoryMap_Loads24x22GridWithFourRoomsIncludingGarden()
    {
        var map = LoadStoryMap();

        Assert.Equal("story_house_garden", map.LevelId);
        Assert.Equal(24, map.Width);
        Assert.Equal(22, map.Height);
        Assert.Equal(24 * 22, map.Tiles.Count);
        Assert.Contains("DrawingRoom", map.Rooms);
        Assert.Contains("Kitchen", map.Rooms);
        Assert.Contains("Bedroom", map.Rooms);
        Assert.Contains("Garden", map.Rooms);
    }

    [Fact]
    public void StoryMap_GardenGateConnectsKitchenToEnclosedGarden()
    {
        var map = LoadStoryMap();

        // Gate at (12, 15) -> (12, 16) is walkable in both dimensions
        Assert.True(map.IsWalkable(12, 15, WorldDimension.RealWorld));
        Assert.True(map.IsWalkable(12, 15, WorldDimension.OtherWorld));
        Assert.True(map.IsWalkable(12, 16, WorldDimension.RealWorld));
        Assert.True(map.IsWalkable(12, 16, WorldDimension.OtherWorld));
        Assert.Equal("Garden", map.GetTile(12, 18)!.Room);

        // Outer garden perimeter walls block movement
        Assert.False(map.IsWalkable(0, 18, WorldDimension.RealWorld));
        Assert.False(map.IsWalkable(23, 18, WorldDimension.OtherWorld));
        Assert.False(map.IsWalkable(12, 21, WorldDimension.RealWorld));
        Assert.False(map.IsWalkable(12, 21, WorldDimension.OtherWorld));
    }

    [Fact]
    public void StoryMap_AllStoryPointsSitOnWalkableTiles()
    {
        var map = LoadStoryMap();
        string[] requiredTags = ["Bed", "FeastTable", "ButtonTable", "GardenGate", "GardenCenter"];

        foreach (var tag in requiredTags)
        {
            var point = map.GetStoryPoint(tag);
            Assert.NotNull(point);
            Assert.True(map.IsWalkable(point!.X, point.Y, WorldDimension.RealWorld), $"{tag} must be walkable in RealWorld");
            Assert.True(map.IsWalkable(point.X, point.Y, WorldDimension.OtherWorld), $"{tag} must be walkable in OtherWorld");
        }
    }

    [Fact]
    public void StoryMap_AllFourParentNpcSpawnsAreValidAndWalkable()
    {
        var map = LoadStoryMap();

        Assert.Equal(4, map.NpcSpawns.Count);
        Assert.Contains(map.NpcSpawns, n => n.Type == EntityType.RealMom && n.Dimension == WorldDimension.RealWorld);
        Assert.Contains(map.NpcSpawns, n => n.Type == EntityType.RealDad && n.Dimension == WorldDimension.RealWorld);
        Assert.Contains(map.NpcSpawns, n => n.Type == EntityType.OtherMom && n.Dimension == WorldDimension.OtherWorld);
        Assert.Contains(map.NpcSpawns, n => n.Type == EntityType.OtherDad && n.Dimension == WorldDimension.OtherWorld);

        foreach (var npc in map.NpcSpawns)
        {
            Assert.True(map.IsWalkable(npc.X, npc.Y, npc.Dimension), $"{npc.Type} at ({npc.X},{npc.Y}) must be walkable in {npc.Dimension}");
        }
    }

    [Fact]
    public void StoryMap_AStarRoutesFromDrawingRoomToGardenInRealWorld()
    {
        var map = LoadStoryMap();
        var start = new Vector2(map.PlayerSpawn.X + 0.5f, map.PlayerSpawn.Y + 0.5f);
        var garden = map.GetStoryPoint("GardenCenter")!;
        var goal = new Vector2(garden.X + 0.5f, garden.Y + 0.5f);

        var path = AStarPathfinder.FindPath(map, start, goal, WorldDimension.RealWorld);

        Assert.NotEmpty(path);
        Assert.Contains(path, p => (int)MathF.Floor(p.X) == 12 && (int)MathF.Floor(p.Y) == 15);
    }

    [Fact]
    public void ClassicLevel1Map_StillLoadsWithZeroRegressions()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "level1_other_house.json");
        var map = MapLoader.LoadFromFile(path);

        Assert.Equal(24, map.Width);
        Assert.Equal(16, map.Height);
        Assert.Equal(24 * 16, map.Tiles.Count);
        Assert.Empty(map.StoryPoints);
        Assert.Empty(map.NpcSpawns);
    }
}
