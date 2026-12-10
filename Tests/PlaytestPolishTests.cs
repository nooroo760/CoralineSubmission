using Coraline.Core;
using Coraline.GameLogic;
using Coraline.OpenGLCore;
using Coraline.Rendering;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Xunit;

namespace Coraline.Tests;

public sealed class PlaytestPolishTests
{
    private sealed class MockInput : IInputProvider
    {
        public Vector2 Move { get; set; }
        public bool Sprint { get; set; }
        public bool Toggle { get; set; }

        public Vector2 GetMovementAxes() => Move;
        public bool IsSprintHeld() => Sprint;
        public bool IsToggleWorldPressed() => Toggle;
        public bool IsInteractHeld() => false;
        public bool IsDistractionPressed() => false;
    }

    private static (GameWorldState World, LevelMap Map) CreateWorld()
    {
        var mapPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "level1_other_house.json");
        var map = MapLoader.LoadFromFile(mapPath);
        return (new GameWorldState(map, new GameEventBus()), map);
    }

    [Fact]
    public void WallCollision_MaintainsCharacterRadiusClearance()
    {
        var (world, _) = CreateWorld();
        world.TeleportPlayer(new Vector2(2.5f, 1.5f));
        var input = new MockInput { Move = new Vector2(0f, -1f), Sprint = true };

        for (var i = 0; i < 15; i++) world.Step(0.05f, input);

        Assert.InRange(world.PlayerPosition.Y, 1.0f + CollisionResolver.PlayerCollisionRadius - 0.01f, 1.30f);
    }

    [Theory]
    [InlineData(4.4f, 3.9f, 0f, 1f, 4.76f, 0.45f)]    // Drawing Room Sofa
    [InlineData(12.2f, 6.2f, 0f, 1f, 8.00f, 0.675f)]  // Kitchen Dining Table
    [InlineData(19.64f, 11.8f, 0f, 1f, 13.15f, 0.77f)] // Bedroom Canopy Bed
    public void FurnitureCollision_BlocksPlayerFromPhasingThroughProps(
        float startX, float startY, float dirX, float dirY, float propCenterY, float propHalfD)
    {
        var (world, _) = CreateWorld();
        world.TeleportPlayer(new Vector2(startX, startY));
        var input = new MockInput { Move = new Vector2(dirX, dirY), Sprint = true };

        for (var i = 0; i < 20; i++) world.Step(0.05f, input);

        var maxAllowedY = propCenterY - propHalfD - CollisionResolver.PlayerCollisionRadius + 0.01f;
        Assert.True(world.PlayerPosition.Y <= maxAllowedY,
            $"Player phased into furniture: Y={world.PlayerPosition.Y:F3} > {maxAllowedY:F3}");
    }

    [Fact]
    public void FurnitureColliders_CoverSolidFloorPropsAndKeepKeyPointsClear()
    {
        var (_, map) = CreateWorld();
        var props = PropPlacementLayout.BuildRoomFurniture(WorldDimension.RealWorld);

        foreach (var part in props)
        {
            var bottomY = part.Position.Y - part.Scale.Y * 0.5f;
            if (!part.CastOutline || bottomY >= 0.72f) continue;

            var pt = new Vector2(part.Position.X, part.Position.Z);
            var covered = RoomObstacleLayout.Furniture.Any(box => box.ComputeCirclePenetration(pt, 0.25f) > 0f);
            Assert.True(covered, $"Floor furniture part at {pt} (scale {part.Scale}) is missing a collider.");
        }

        Assert.Equal(0f, CollisionResolver.ComputeMaxPenetration(map, WorldDimension.RealWorld,
            new Vector2(map.PlayerSpawn.X + 0.5f, map.PlayerSpawn.Y + 0.5f), CollisionResolver.PlayerCollisionRadius));
        Assert.Equal(0f, CollisionResolver.ComputeMaxPenetration(map, WorldDimension.RealWorld,
            new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f), CollisionResolver.PlayerCollisionRadius));

        foreach (var eye in map.GhostEyes)
        {
            Assert.Equal(0f, CollisionResolver.ComputeMaxPenetration(map, WorldDimension.OtherWorld,
                new Vector2(eye.X + 0.5f, eye.Y + 0.5f), CollisionResolver.PlayerCollisionRadius));
        }

        foreach (var wp in map.Guards.SelectMany(g => g.Waypoints))
            Assert.Equal(0f, CollisionResolver.ComputeMaxPenetration(map, WorldDimension.OtherWorld, new Vector2(wp.X + 0.5f, wp.Y + 0.5f), 0.10f));

        foreach (var door in new[] { new Vector2(8.5f, 4.5f), new Vector2(8.5f, 11.5f), new Vector2(16.5f, 5.5f), new Vector2(16.5f, 12.5f) })
        {
            foreach (var dx in new[] { -1f, 0f, 1f })
                Assert.True(RoomObstacleLayout.Furniture.All(f => f.ComputeCirclePenetration(door + new Vector2(dx, 0f), 0.40f) == 0f),
                    $"Furniture pinches doorway approach near {door + new Vector2(dx, 0f)}");
        }
    }

    [Fact]
    public void CharacterAnimator_FlipsLeftRightAndAnimatesWalkVsIdle()
    {
        var mesh = PrimitiveMeshBuilder.CreateSubdividedQuad(2.4f, 1.8f, cols: 16, rows: 24);
        Assert.Equal(16 * 24 * 6, mesh.VertexCount);

        var animator = new CharacterAnimator();
        var camera = new TacticalCamera3D();
        var camRight = camera.Right;

        // Spawn idle
        var idlePose = animator.SamplePose(
            new EntityRenderState(1, EntityType.Player, new Vector2(3f, 3f), 0f, "Sneak", WorldDimension.RealWorld),
            camRight, elapsedTime: 0.4f, deltaTime: 0.016f);
        Assert.Equal(0f, idlePose.StrideAmount);
        Assert.False(idlePose.FlipX);
        Assert.False(idlePose.IsBeldam);

        // Move left (-X) relative to isometric camera (+0.707, 0, +0.707) -> flips sprite left & builds articulated stride
        CharacterAnimPose moveLeftPose = default;
        for (var i = 1; i <= 12; i++)
        {
            moveLeftPose = animator.SamplePose(
                new EntityRenderState(1, EntityType.Player, new Vector2(3f - i * 0.09f, 3f), MathF.PI, "Sprint", WorldDimension.RealWorld),
                camRight, elapsedTime: 0.4f + i * 0.016f, deltaTime: 0.016f);
        }

        Assert.True(moveLeftPose.FlipX);
        Assert.True(moveLeftPose.StrideAmount > 0.4f);
        Assert.InRange(moveLeftPose.WalkFrame, 0, 3);
        Assert.True(moveLeftPose.ShadowScale <= 1.0f);

        var idleTex = TextureLoader.DecodeImage(TextureLoader.ResolveAssetPath("coraline_player.jpg"), exteriorCutoutTolerance: 0.14f);
        Assert.Equal(0, idleTex.RgbaBytes[3]); // exterior top-left/bottom-left corner removed
        var centerIdx = ((idleTex.Height / 2) * idleTex.Width + idleTex.Width / 2) * 4;
        var bootIdx = ((int)(idleTex.Height * 0.22f) * idleTex.Width + (int)(idleTex.Width * 0.48f)) * 4;
        Assert.Equal(255, idleTex.RgbaBytes[centerIdx + 3]); // torso solid opaque
        Assert.Equal(255, idleTex.RgbaBytes[bootIdx + 3]);   // boots solid opaque (no holes)

        var sheet = TextureLoader.DecodeImage(TextureLoader.ResolveAssetPath("coraline_walk_sheet.png"));
        Assert.Equal(2048, sheet.Width);
        Assert.Equal(384, sheet.Height);
    }

    [Fact]
    public void InputAndTabBuffer_RegistersQuickTapAndMapsHudChargeRatio()
    {
        var provider = new OpenTkInputProvider();
        provider.NotifyKeyDown(Keys.Tab, isRepeat: true);
        Assert.False(provider.IsToggleWorldPressed());

        provider.NotifyKeyDown(Keys.Tab, isRepeat: false);
        Assert.True(provider.IsToggleWorldPressed());
        provider.ConsumeQueuedActions();
        Assert.False(provider.IsToggleWorldPressed());

        var (world, _) = CreateWorld();
        var input = new MockInput { Toggle = true };
        world.Step(0.016f, input); input.Toggle = false;
        Assert.Equal(WorldDimension.OtherWorld, world.ActiveWorld);
        for (var i = 0; i < 48; i++) world.Step(0.016f, input);
        input.Toggle = true; world.Step(0.016f, input); input.Toggle = false;
        for (var i = 0; i < 15; i++) world.Step(0.016f, input);
        Assert.Equal(WorldDimension.RealWorld, world.ActiveWorld);

        var hud = QuadHudRenderer.ComputeLayout(new RenderSnapshot { SeeingStoneChargePercent = 50f });
        Assert.InRange(hud.SeeingStoneChargeRatio, 0.499f, 0.501f);
    }

    [Fact]
    public void Detection_ReducedVisionConeAndExpandedProximitySpotAt90Percent()
    {
        var (world, _) = CreateWorld();
        world.ToggleWorld();
        var guard = world.Guards[0]; // initially facing +X
        guard.Teleport(new Vector2(10.0f, 5.5f));

        // Beyond reduced 5.0f cone (5.8 units East) -> unspotted
        world.TeleportPlayer(new Vector2(15.8f, 5.5f));
        world.Step(0.5f, new MockInput());
        Assert.Equal(0f, world.DetectionPercent);

        // Inside 5.0f cone (4.2 units East) -> 90%/s * 0.5s = 45%
        world.TeleportPlayer(new Vector2(14.2f, 5.5f));
        world.Step(0.5f, new MockInput());
        Assert.InRange(world.DetectionPercent, 44.5f, 45.5f);

        // Inside 2.5f proximity (2.2 units North behind guard) -> 90%/s * 0.5s = 45%
        world.SetDetectionPercent(0f);
        world.TeleportPlayer(guard.Position + new Vector2(0f, -2.2f));
        world.Step(0.5f, new MockInput());
        Assert.InRange(world.DetectionPercent, 44.5f, 45.5f);
    }
}
