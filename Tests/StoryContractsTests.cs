using Coraline.Core;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class StoryContractsTests
{
    [Fact]
    public void RenderSnapshot_DefaultsPreserveBackwardsCompatibility()
    {
        var snapshot = new RenderSnapshot();

        Assert.Equal(WorldDimension.RealWorld, snapshot.ActiveWorld);
        Assert.Equal(StoryPhase.RealWorldIntro, snapshot.CurrentPhase);
        Assert.Equal(WorldMood.RealBoring, snapshot.ActiveMood);
        Assert.Equal(0f, snapshot.TunnelTransitionProgress);
        Assert.Equal(0f, snapshot.SleepFadeProgress);
        Assert.False(snapshot.IsSmallDoorLocked);
        Assert.Null(snapshot.ActiveDialogue);
        Assert.Null(snapshot.BossState);
        Assert.Equal(string.Empty, snapshot.ObjectiveHint);
    }

    [Fact]
    public void RenderSnapshot_SupportsStoryDialogueBossAndNewEntities()
    {
        var dialogue = new DialogueSnapshot(
            IsActive: true,
            Speaker: "Other Mother",
            Line: "Just one tiny thing... black buttons for your eyes!",
            Choices: ["Refuse the buttons"]);

        var boss = new BossSnapshot(
            IsActive: true,
            StateTag: "SpiderLunge",
            ActiveAttack: BossAttackKind.SpiderLunge,
            TelegraphStart: new Vector2(5f, 5f),
            TelegraphEnd: new Vector2(10f, 5f));

        var entities = new List<EntityRenderState>
        {
            new(201, EntityType.RealMom, new Vector2(3f, 3f), 0f, "Busy", WorldDimension.RealWorld),
            new(202, EntityType.RealDad, new Vector2(4f, 3f), 0f, "Typing", WorldDimension.RealWorld),
            new(203, EntityType.OtherMom, new Vector2(11f, 5f), 0f, "Cozy", WorldDimension.OtherWorld),
            new(204, EntityType.OtherDad, new Vector2(12f, 5f), 0f, "Cozy", WorldDimension.OtherWorld),
            new(205, EntityType.SpiderBeldam, new Vector2(14f, 6f), 0f, "Stalk", WorldDimension.OtherWorld),
            new(206, EntityType.Bed, new Vector2(20f, 3f), 0f, "Sleep", WorldDimension.OtherWorld),
            new(207, EntityType.FeastTable, new Vector2(12f, 8f), 0f, "Glowing", WorldDimension.OtherWorld),
            new(208, EntityType.WebProjectile, new Vector2(9f, 5f), 0f, "Flying", WorldDimension.OtherWorld),
            new(209, EntityType.WebZone, new Vector2(8f, 5f), 0f, "Sticky", WorldDimension.OtherWorld),
            new(210, EntityType.ButtonProp, new Vector2(12f, 7f), 0f, "Offer", WorldDimension.OtherWorld)
        };

        var snapshot = new RenderSnapshot
        {
            ActiveWorld = WorldDimension.OtherWorld,
            CurrentPhase = StoryPhase.SpiderBossEscape,
            ActiveMood = WorldMood.SpiderWebWorld,
            TunnelTransitionProgress = 0.75f,
            SleepFadeProgress = 0.25f,
            IsSmallDoorLocked = true,
            ActiveDialogue = dialogue,
            BossState = boss,
            ObjectiveHint = "Escape Spider-Beldam and slam the Small Door!",
            Entities = entities
        };

        Assert.Equal(StoryPhase.SpiderBossEscape, snapshot.CurrentPhase);
        Assert.Equal(WorldMood.SpiderWebWorld, snapshot.ActiveMood);
        Assert.Equal(0.75f, snapshot.TunnelTransitionProgress);
        Assert.Equal(0.25f, snapshot.SleepFadeProgress);
        Assert.True(snapshot.IsSmallDoorLocked);
        Assert.Equal("Other Mother", snapshot.ActiveDialogue!.Speaker);
        Assert.Single(snapshot.ActiveDialogue.Choices);
        Assert.Equal(BossAttackKind.SpiderLunge, snapshot.BossState!.Value.ActiveAttack);
        Assert.Equal(10, snapshot.Entities.Count);
    }

    [Fact]
    public void GameEventBus_PublishesAllStoryEvents()
    {
        var bus = new GameEventBus();
        StoryPhaseChangedEvent? phaseEvt = null;
        DialogueAdvancedEvent? dialogueEvt = null;
        ButtonOfferRefusedEvent? refusedEvt = null;
        BossAttackEvent? bossEvt = null;

        bus.Subscribe<StoryPhaseChangedEvent>(e => phaseEvt = e);
        bus.Subscribe<DialogueAdvancedEvent>(e => dialogueEvt = e);
        bus.Subscribe<ButtonOfferRefusedEvent>(e => refusedEvt = e);
        bus.Subscribe<BossAttackEvent>(e => bossEvt = e);

        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.RealWorldIntro, StoryPhase.TunnelToOther, WorldMood.OtherCozy));
        bus.Publish(new DialogueAdvancedEvent("Coraline", "No way! You're not sewing buttons into my eyes!", 0));
        bus.Publish(new ButtonOfferRefusedEvent(DoorLocked: true));
        bus.Publish(new BossAttackEvent(BossAttackKind.WebShot, new Vector2(12f, 5f), new Vector2(6f, 5f)));

        Assert.NotNull(phaseEvt);
        Assert.Equal(StoryPhase.TunnelToOther, phaseEvt!.Value.NewPhase);
        Assert.Equal(WorldMood.OtherCozy, phaseEvt.Value.NewMood);

        Assert.NotNull(dialogueEvt);
        Assert.Equal(0, dialogueEvt!.Value.SelectedChoiceIndex);

        Assert.NotNull(refusedEvt);
        Assert.True(refusedEvt!.Value.DoorLocked);

        Assert.NotNull(bossEvt);
        Assert.Equal(BossAttackKind.WebShot, bossEvt!.Value.Attack);
    }

    [Fact]
    public void StoryModelManifest_AllGlbFilesExistInOutputAssetsModels()
    {
        var modelsDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Models");
        Assert.True(Directory.Exists(modelsDir), $"Expected models directory at {modelsDir}");

        foreach (var file in StoryModelManifest.AllFiles)
        {
            var fullPath = Path.Combine(modelsDir, file);
            Assert.True(File.Exists(fullPath), $"Missing .glb model asset: {fullPath}");
        }
    }
}
