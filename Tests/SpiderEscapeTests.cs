using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class SpiderEscapeTests
{
    private sealed class MockInput : IInputProvider
    {
        public Vector2 Move { get; set; } = Vector2.Zero;
        public bool Sprint { get; set; }
        public bool Toggle { get; set; }
        public bool Interact { get; set; }
        public bool Distract { get; set; }

        public Vector2 GetMovementAxes() => Move;
        public bool IsSprintHeld() => Sprint;
        public bool IsToggleWorldPressed() => Toggle;
        public bool IsInteractHeld() => Interact;
        public bool IsDistractionPressed() => Distract;
    }

    private static (StoryDirector Director, LevelMap HouseMap, GameEventBus Bus) AdvanceToSpiderBoss()
    {
        var housePath = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json");
        var houseMap = MapLoader.LoadFromFile(housePath);
        var bus = new GameEventBus();
        var director = new StoryDirector(houseMap, bus);
        var door = new Vector2(houseMap.SmallDoor.X + 0.5f, houseMap.SmallDoor.Y + 0.5f);

        // Act 1 -> Tunnel -> Act 2
        director.TeleportPlayer(door);
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        // Bed sleep -> RealWorldReturn
        var bed = houseMap.GetStoryPoint("Bed")!;
        director.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.SleepFadeDurationSeconds + 0.1f, new MockInput());

        // Second visit -> ButtonOffer -> Refuse -> NightmareHunt
        director.TeleportPlayer(door);
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });

        // Collect all 3 Ghost Eyes & hold E at Small Door -> SpiderBossEscape
        foreach (var eye in houseMap.GhostEyes)
        {
            director.TeleportPlayer(new Vector2(eye.X + 0.5f, eye.Y + 0.5f));
            director.Step(0.016f, new MockInput());
        }
        director.TeleportPlayer(door);
        director.Step(1.1f, new MockInput { Interact = true });
        director.Step(0.016f, new MockInput { Interact = false });

        return (director, houseMap, bus);
    }

    [Fact]
    public void Act5_EnteringSpiderBoss_LoadsLairMapAndActivatesBossSnapshot()
    {
        var (director, _, _) = AdvanceToSpiderBoss();
        var snap = director.CreateSnapshot();

        Assert.Equal(StoryPhase.SpiderBossEscape, snap.CurrentPhase);
        Assert.Equal(WorldMood.SpiderWebWorld, snap.ActiveMood);
        Assert.Equal(24 * 12, snap.Tiles.Count);
        Assert.NotNull(snap.BossState);
        Assert.True(snap.BossState!.Value.IsActive);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.SpiderBeldam);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.SmallDoor);
    }

    [Fact]
    public void Act5_StickyWebZone_SlowsPlayerMovementTo45Percent()
    {
        var bossMap = SpiderEscapeController.LoadDefaultBossMap();
        var controller = new SpiderEscapeController(bossMap, new GameEventBus());
        var sneak = new SneakStance();
        var rot = 0f;

        // Measure normal movement speed outside webs
        var clearStart = new Vector2(4.5f, 6.5f);
        var clearEnd = controller.ResolveArenaMove(clearStart, Vector2.UnitX, sneak, 0.25f, ref rot);
        var normalDist = (clearEnd - clearStart).Length;
        Assert.False(controller.IsSlowedByWeb);

        // Let boss shoot a web onto (9.5, 6.5) from across the corridor without catching player
        var webPos = new Vector2(9.5f, 6.5f);
        controller.Boss.Teleport(new Vector2(17.5f, 6.5f));
        for (var i = 0; i < 28; i++) controller.Step(0.1f, false, webPos);
        Assert.False(controller.IsGameOver);
        Assert.True(controller.Boss.IsPointInStickyWeb(webPos));

        // Measure movement inside sticky web
        var slowedEnd = controller.ResolveArenaMove(webPos, Vector2.UnitX, sneak, 0.25f, ref rot);
        var slowedDist = (slowedEnd - webPos).Length;

        Assert.True(controller.IsSlowedByWeb);
        Assert.InRange(slowedDist / normalDist, 0.40f, 0.50f);
    }

    [Fact]
    public void Act5_SpiderBossContact_TriggersGameOverAndTakesPrecedenceOverEscape()
    {
        var (director, _, _) = AdvanceToSpiderBoss();
        var bossMap = director.BossEscape!.BossMap;
        var exitDoor = new Vector2(bossMap.SmallDoor.X + 0.5f, bossMap.SmallDoor.Y + 0.5f);

        director.TeleportPlayer(exitDoor);
        director.BossEscape.Boss.Teleport(exitDoor + new Vector2(-0.3f, 0f));
        director.Step(1.1f, new MockInput { Interact = true });

        Assert.True(director.IsGameOver);
        Assert.False(director.IsGameWon);
        Assert.True(director.CreateSnapshot().IsGameOver);
    }

    [Fact]
    public void Act5_HoldingInteractAtEscapeDoor_WinsStoryMode_AndResetOnEarlyRelease()
    {
        var (director, _, bus) = AdvanceToSpiderBoss();
        StoryPhaseChangedEvent? victoryEvt = null;
        bus.Subscribe<StoryPhaseChangedEvent>(e => { if (e.NewPhase == StoryPhase.Victory) victoryEvt = e; });

        var bossMap = director.BossEscape!.BossMap;
        var exitDoor = new Vector2(bossMap.SmallDoor.X + 0.5f, bossMap.SmallDoor.Y + 0.5f);
        director.BossEscape.Boss.Teleport(new Vector2(3.5f, 2.5f)); // Keep boss far away
        director.TeleportPlayer(exitDoor);

        // Partial hold + release resets progress
        director.Step(0.6f, new MockInput { Interact = true });
        Assert.False(director.IsGameWon);
        director.Step(0.1f, new MockInput { Interact = false });
        Assert.Equal(0f, director.BossEscape.EscapeHoldProgress);

        // Full 1.0s hold completes escape into StoryPhase.Victory
        director.Step(0.6f, new MockInput { Interact = true });
        Assert.False(director.IsGameWon);
        director.Step(0.5f, new MockInput { Interact = true });

        var snap = director.CreateSnapshot();
        Assert.True(director.IsGameWon);
        Assert.True(snap.IsGameWon);
        Assert.Equal(StoryPhase.Victory, snap.CurrentPhase);
        Assert.Equal(WorldDimension.RealWorld, snap.ActiveWorld);
        Assert.Equal(WorldMood.RealBoring, snap.ActiveMood);
        Assert.NotNull(victoryEvt);
    }
}
