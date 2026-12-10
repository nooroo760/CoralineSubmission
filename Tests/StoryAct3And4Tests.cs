using Coraline.AI;
using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class StoryAct3And4Tests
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

    private static (StoryDirector Director, LevelMap Map, GameEventBus Bus) AdvanceToSecondVisit()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json");
        var map = MapLoader.LoadFromFile(path);
        var bus = new GameEventBus();
        var director = new StoryDirector(map, bus);

        // First visit through Small Door -> Cozy Other World
        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        director.TeleportPlayer(door);
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        // Sleep in Bed -> RealWorldReturn
        var bed = map.GetStoryPoint("Bed")!;
        director.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.SleepFadeDurationSeconds + 0.1f, new MockInput());

        // Return through Small Door -> ButtonOffer
        director.TeleportPlayer(door);
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        return (director, map, bus);
    }

    private static void RefuseButtonOffer(StoryDirector director)
    {
        // Advance through both lines of Button Offer script
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
    }

    [Fact]
    public void Act3_SecondVisitThroughTunnel_TriggersButtonOfferWithButtonProp()
    {
        var (director, _, _) = AdvanceToSecondVisit();
        var snap = director.CreateSnapshot();

        Assert.Equal(StoryPhase.ButtonOffer, snap.CurrentPhase);
        Assert.Equal(WorldDimension.OtherWorld, snap.ActiveWorld);
        Assert.NotNull(snap.ActiveDialogue);
        Assert.Equal("Other Mother", snap.ActiveDialogue!.Speaker);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.ButtonProp);
    }

    [Fact]
    public void Act3_RefusingButtons_LocksDoorSwitchesToNightmareAndSpawnsMonsters()
    {
        var (director, _, bus) = AdvanceToSecondVisit();
        ButtonOfferRefusedEvent? refused = null;
        bus.Subscribe<ButtonOfferRefusedEvent>(e => refused = e);

        RefuseButtonOffer(director);
        var snap = director.CreateSnapshot();

        Assert.NotNull(refused);
        Assert.True(refused!.Value.DoorLocked);
        Assert.True(snap.IsSmallDoorLocked);
        Assert.Equal(StoryPhase.NightmareHunt, snap.CurrentPhase);
        Assert.Equal(WorldMood.OtherNightmare, snap.ActiveMood);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.Guard);
        Assert.Equal(3, snap.Entities.Count(e => e.Type == EntityType.GhostEye));
    }

    [Fact]
    public void Act4_TabDuringNightmareHunt_StaysTrappedInOtherWorldAndTogglesXRay()
    {
        var (director, _, _) = AdvanceToSecondVisit();
        RefuseButtonOffer(director);

        Assert.False(director.Hunt.IsSeeingStoneXRayActive);
        director.Step(0.016f, new MockInput { Toggle = true });

        Assert.Equal(WorldDimension.OtherWorld, director.ActiveWorld);
        Assert.True(director.Hunt.IsSeeingStoneXRayActive);
        Assert.Equal(0f, director.Hunt.SeeingStoneChargePercent);
    }

    [Fact]
    public void Act4_LockedDoorBlocksEscape_UntilAllThreeEyesAreCollected()
    {
        var (director, map, _) = AdvanceToSecondVisit();
        RefuseButtonOffer(director);

        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        director.TeleportPlayer(door);
        director.Step(1.5f, new MockInput { Interact = true });

        Assert.True(director.IsSmallDoorLocked);
        Assert.Equal(StoryPhase.NightmareHunt, director.CurrentPhase);
    }

    [Fact]
    public void Act4_MonsterGuardsRespondToDistraction_AndCatchPlayerInAlertChase()
    {
        var (director, _, _) = AdvanceToSecondVisit();
        RefuseButtonOffer(director);

        var guard = director.Hunt.Guards[0];
        director.TeleportPlayer(new Vector2(10.5f, 6.5f));
        director.Step(0.016f, new MockInput { Distract = true });
        Assert.Equal(GuardBehaviorState.Investigating, guard.State);

        director.Hunt.SetDetectionPercent(100f);
        guard.Teleport(director.PlayerPosition + new Vector2(0.2f, 0f));
        director.Step(0.016f, new MockInput());

        Assert.True(director.IsGameOver);
        Assert.True(director.CreateSnapshot().IsGameOver);
    }

    [Fact]
    public void Act4_CollectingAllThreeEyes_UnlocksDoorAndTransitionsToSpiderBossEscape()
    {
        var (director, map, _) = AdvanceToSecondVisit();
        RefuseButtonOffer(director);

        foreach (var eye in map.GhostEyes)
        {
            director.TeleportPlayer(new Vector2(eye.X + 0.5f, eye.Y + 0.5f));
            director.Step(0.016f, new MockInput());
        }

        Assert.Equal(3, director.Hunt.CollectedEyes);
        Assert.False(director.IsSmallDoorLocked);

        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        director.TeleportPlayer(door);
        director.Step(0.5f, new MockInput { Interact = true });
        Assert.Equal(StoryPhase.NightmareHunt, director.CurrentPhase);

        director.Step(0.6f, new MockInput { Interact = true });
        var snap = director.CreateSnapshot();
        Assert.Equal(StoryPhase.SpiderBossEscape, snap.CurrentPhase);
        Assert.Equal(WorldMood.SpiderWebWorld, snap.ActiveMood);
    }
}
