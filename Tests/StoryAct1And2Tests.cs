using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class StoryAct1And2Tests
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

    private static (StoryDirector Director, LevelMap Map, GameEventBus Bus) CreateStory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json");
        var map = MapLoader.LoadFromFile(path);
        var bus = new GameEventBus();
        return (new StoryDirector(map, bus), map, bus);
    }

    [Fact]
    public void Act1_StartsInRealWorldIntro_AndBlocksTabWorldTeleport()
    {
        var (director, _, _) = CreateStory();
        var input = new MockInput { Toggle = true };

        director.Step(0.1f, input);
        var snap = director.CreateSnapshot();

        Assert.Equal(StoryPhase.RealWorldIntro, snap.CurrentPhase);
        Assert.Equal(WorldDimension.RealWorld, snap.ActiveWorld);
        Assert.Equal(WorldMood.RealBoring, snap.ActiveMood);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.RealMom);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.RealDad);
        Assert.DoesNotContain(snap.Entities, e => e.Type == EntityType.Guard);
    }

    [Fact]
    public void Act1_TalkingToRealParents_PlaysDistractedDialogueAndPublishesEvents()
    {
        var (director, map, bus) = CreateStory();
        var events = new List<DialogueAdvancedEvent>();
        bus.Subscribe<DialogueAdvancedEvent>(e => events.Add(e));

        var realMom = map.NpcSpawns.First(n => n.Type == EntityType.RealMom);
        director.TeleportPlayer(new Vector2(realMom.X + 0.5f, realMom.Y + 0.5f));

        // Press E to open dialogue
        director.Step(0.016f, new MockInput { Interact = true });
        Assert.True(director.HasTalkedToRealParent);
        var snap1 = director.CreateSnapshot();
        Assert.NotNull(snap1.ActiveDialogue);
        Assert.Equal("Mom", snap1.ActiveDialogue!.Speaker);

        // Release E, press E to advance to line 2
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        Assert.NotNull(director.CreateSnapshot().ActiveDialogue);

        // Release E, press E to finish dialogue
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });
        Assert.Null(director.CreateSnapshot().ActiveDialogue);
        Assert.Equal(3, events.Count);
    }

    [Fact]
    public void Act1ToAct2_SmallDoorTriggersGlitteryTunnelTransitionIntoCozyOtherWorld()
    {
        var (director, map, bus) = CreateStory();
        var phases = new List<StoryPhaseChangedEvent>();
        bus.Subscribe<StoryPhaseChangedEvent>(e => phases.Add(e));

        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = true });

        Assert.Equal(StoryPhase.TunnelToOther, director.CurrentPhase);

        // Halfway through tunnel
        director.Step(StoryDirector.TunnelDurationSeconds * 0.5f, new MockInput());
        var midSnap = director.CreateSnapshot();
        Assert.Equal(StoryPhase.TunnelToOther, midSnap.CurrentPhase);
        Assert.InRange(midSnap.TunnelTransitionProgress, 0.45f, 0.55f);

        // Complete tunnel
        director.Step(StoryDirector.TunnelDurationSeconds * 0.6f, new MockInput());
        var endSnap = director.CreateSnapshot();
        Assert.Equal(StoryPhase.OtherWorldCozy, endSnap.CurrentPhase);
        Assert.Equal(WorldDimension.OtherWorld, endSnap.ActiveWorld);
        Assert.Equal(WorldMood.OtherCozy, endSnap.ActiveMood);
        Assert.Equal(0f, endSnap.TunnelTransitionProgress);
        Assert.Equal(2, phases.Count);
    }

    [Fact]
    public void Act2_CozyOtherWorld_SpawnsFriendlyParentsFeastAndBed_WithNoGuards()
    {
        var (director, map, _) = CreateStory();
        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        var snap = director.CreateSnapshot();
        Assert.Contains(snap.Entities, e => e.Type == EntityType.OtherMom && e.StateTag == "Cozy");
        Assert.Contains(snap.Entities, e => e.Type == EntityType.OtherDad && e.StateTag == "Cozy");
        Assert.Contains(snap.Entities, e => e.Type == EntityType.FeastTable);
        Assert.Contains(snap.Entities, e => e.Type == EntityType.Bed);
        Assert.DoesNotContain(snap.Entities, e => e.Type == EntityType.Guard);
    }

    [Fact]
    public void Act2_TalkingToOtherMom_PlaysWarmWelcomingDialogue()
    {
        var (director, map, _) = CreateStory();
        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        var otherMom = map.NpcSpawns.First(n => n.Type == EntityType.OtherMom);
        director.TeleportPlayer(new Vector2(otherMom.X + 0.5f, otherMom.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });

        Assert.True(director.HasTalkedToOtherParent);
        var dialogue = director.CreateSnapshot().ActiveDialogue;
        Assert.NotNull(dialogue);
        Assert.Equal("Other Mother", dialogue!.Speaker);
    }

    [Fact]
    public void Act2_SleepingInBed_AutoReturnsCoralineToRealWorld()
    {
        var (director, map, _) = CreateStory();
        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = true });
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());

        var bed = map.GetStoryPoint("Bed")!;
        director.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f));
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(0.016f, new MockInput { Interact = true });

        Assert.Equal(StoryPhase.SleepToReal, director.CurrentPhase);

        director.Step(StoryDirector.SleepFadeDurationSeconds * 0.5f, new MockInput());
        Assert.InRange(director.CreateSnapshot().SleepFadeProgress, 0.45f, 0.55f);

        director.Step(StoryDirector.SleepFadeDurationSeconds * 0.6f, new MockInput());
        var snap = director.CreateSnapshot();
        Assert.Equal(StoryPhase.RealWorldReturn, snap.CurrentPhase);
        Assert.Equal(WorldDimension.RealWorld, snap.ActiveWorld);
        Assert.Equal(WorldMood.RealBoring, snap.ActiveMood);
        Assert.Equal(0f, snap.SleepFadeProgress);
    }
}
