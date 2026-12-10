using Coraline.Core;
using Coraline.GameLogic;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class PlaytestFixesTicket36Tests
{
    private sealed class StubInput : IInputProvider
    {
        public Vector2 Move { get; set; }
        public bool Sprint { get; set; }
        public bool Interact { get; set; }
        public Vector2 GetMovementAxes() => Move;
        public bool IsSprintHeld() => Sprint;
        public bool IsSeeingStoneHeld() => false;
        public bool IsToggleWorldPressed() => false;
        public bool IsDistractionPressed() => false;
        public bool IsInteractHeld() => Interact;
    }

    private static LevelMap LoadStoryMap()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json");
        return MapLoader.LoadFromFile(path);
    }

    private static void AdvanceToOtherWorldCozy(StoryDirector director, LevelMap map, StubInput input)
    {
        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        input.Interact = true;
        director.Step(0.016f, input);
        input.Interact = false;
        director.Step(StoryDirector.TunnelDurationSeconds + 0.05f, input);
        Assert.Equal(StoryPhase.OtherWorldCozy, director.CurrentPhase);
    }

    [Theory]
    [InlineData(19.6f, 11.6f)]
    [InlineData(18.1f, 13.15f)]
    [InlineData(21.2f, 13.15f)]
    [InlineData(19.6f, 14.5f)]
    public void Bed_CanTriggerSleep_FromAnySideOf3DCanopyBed(float px, float pz)
    {
        var map = LoadStoryMap();
        var director = new StoryDirector(map, new GameEventBus());
        var input = new StubInput();
        AdvanceToOtherWorldCozy(director, map, input);

        director.TeleportPlayer(new Vector2(px, pz));
        input.Interact = true;
        director.Step(0.016f, input);

        Assert.Equal(StoryPhase.SleepToReal, director.CurrentPhase);
    }

    [Fact]
    public void Portraits_GenerateDistinctCharacterHeads_AndOtherMotherSwapsInNightmareMood()
    {
        var coraline = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.Coraline);
        var realMom = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.RealMom);
        var realDad = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.RealDad);
        var otherMom = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.OtherMom);
        var otherDad = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.OtherDad);
        var beldam = CharacterPortraitGenerator.GenerateFor(DialoguePortraitKind.Beldam);

        const int expectedBytes = CharacterPortraitGenerator.PortraitSize * CharacterPortraitGenerator.PortraitSize * 4;
        Assert.Equal(expectedBytes, coraline.RgbaBytes.Length);
        Assert.Equal(expectedBytes, realMom.RgbaBytes.Length);
        Assert.Equal(expectedBytes, realDad.RgbaBytes.Length);
        Assert.Equal(expectedBytes, otherMom.RgbaBytes.Length);
        Assert.Equal(expectedBytes, otherDad.RgbaBytes.Length);
        Assert.Equal(expectedBytes, beldam.RgbaBytes.Length);

        Assert.False(coraline.RgbaBytes.AsSpan().SequenceEqual(realMom.RgbaBytes));
        Assert.False(realMom.RgbaBytes.AsSpan().SequenceEqual(realDad.RgbaBytes));
        Assert.False(otherMom.RgbaBytes.AsSpan().SequenceEqual(beldam.RgbaBytes));
        Assert.False(otherMom.RgbaBytes.AsSpan().SequenceEqual(otherDad.RgbaBytes));

        var cozyLayout = DialogueOverlayRenderer.ComputeLayout(new RenderSnapshot
        {
            ActiveMood = WorldMood.OtherCozy,
            ActiveDialogue = new DialogueSnapshot(true, "Other Mother", "Welcome home, pumpkin!", Array.Empty<string>())
        });
        var nightmareLayout = DialogueOverlayRenderer.ComputeLayout(new RenderSnapshot
        {
            ActiveMood = WorldMood.OtherNightmare,
            ActiveDialogue = new DialogueSnapshot(true, "Other Mother", "You won't leave me!", Array.Empty<string>())
        });

        Assert.Equal(DialoguePortraitKind.OtherMom, cozyLayout.PortraitKind);
        Assert.Equal(DialoguePortraitKind.Beldam, nightmareLayout.PortraitKind);
    }

    [Fact]
    public void Parents_WalkAroundInRealAndCozyWorlds_AndPauseFacingCoralineDuringDialogue()
    {
        var map = LoadStoryMap();
        var director = new StoryDirector(map, new GameEventBus());
        var input = new StubInput();

        var snap0 = director.CreateSnapshot();
        var momStart = snap0.Entities.First(e => e.Type == EntityType.RealMom).Position;
        var dadStart = snap0.Entities.First(e => e.Type == EntityType.RealDad).Position;

        for (var i = 0; i < 60; i++)
            director.Step(0.03f, input);

        var snap1 = director.CreateSnapshot();
        var momMoved = snap1.Entities.First(e => e.Type == EntityType.RealMom).Position;
        var dadMoved = snap1.Entities.First(e => e.Type == EntityType.RealDad).Position;
        Assert.True((momMoved - momStart).Length > 0.5f, "RealMom should walk along her room waypoints.");
        Assert.True((dadMoved - dadStart).Length > 0.5f, "RealDad should walk along his study waypoints.");

        // Start dialogue next to RealMom and verify she pauses & turns toward Coraline
        var talkPlayerPos = momMoved + new Vector2(0.8f, 0.2f);
        director.TeleportPlayer(talkPlayerPos);
        input.Interact = true;
        director.Step(0.016f, input);
        input.Interact = false;
        Assert.True(director.Dialogue.IsActive);

        var momPosAtTalk = director.CreateSnapshot().Entities.First(e => e.Type == EntityType.RealMom).Position;
        for (var i = 0; i < 15; i++)
            director.Step(0.03f, input);

        var momDuringTalk = director.CreateSnapshot().Entities.First(e => e.Type == EntityType.RealMom);
        Assert.True((momDuringTalk.Position - momPosAtTalk).Length < 0.01f, "Talking parent should pause movement while speaking.");
        var expectedFacing = MathF.Atan2(talkPlayerPos.Y - momDuringTalk.Position.Y, talkPlayerPos.X - momDuringTalk.Position.X);
        Assert.Equal(expectedFacing, momDuringTalk.RotationRad, 2);

        // Dismiss dialogue and advance to Other World Cozy to check OtherMom & OtherDad walk too
        while (director.Dialogue.IsActive)
        {
            input.Interact = true; director.Step(0.016f, input);
            input.Interact = false; director.Step(0.016f, input);
        }

        AdvanceToOtherWorldCozy(director, map, input);
        var cozy0 = director.CreateSnapshot();
        var otherMom0 = cozy0.Entities.First(e => e.Type == EntityType.OtherMom).Position;
        var otherDad0 = cozy0.Entities.First(e => e.Type == EntityType.OtherDad).Position;

        for (var i = 0; i < 60; i++)
            director.Step(0.03f, input);

        var cozy1 = director.CreateSnapshot();
        var otherMom1 = cozy1.Entities.First(e => e.Type == EntityType.OtherMom).Position;
        var otherDad1 = cozy1.Entities.First(e => e.Type == EntityType.OtherDad).Position;
        Assert.True((otherMom1 - otherMom0).Length > 0.5f, "OtherMom should walk around the cozy house.");
        Assert.True((otherDad1 - otherDad0).Length > 0.5f, "OtherDad should walk around the magical garden.");
    }

    [Fact]
    public void WaypointGuidance_EmitsBeaconsAndInteractionPrompts_AndSpiderBossMarksWebTargets()
    {
        var map = LoadStoryMap();
        var director = new StoryDirector(map, new GameEventBus());
        var input = new StubInput();

        var introSnap = director.CreateSnapshot();
        Assert.Contains(WaypointGuidanceHelper.ResolveBeacons(introSnap), b => (b.Position - new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f)).Length < 0.01f);

        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        var nearDoorLayout = StoryHudOverlayRenderer.ComputeBannerLayout(director.CreateSnapshot(), GamePlayMode.StoryMode);
        Assert.Equal("[E] OPEN SMALL DOOR", nearDoorLayout.ActionPrompt);

        AdvanceToOtherWorldCozy(director, map, input);
        Assert.Contains(WaypointGuidanceHelper.ResolveBeacons(director.CreateSnapshot()), b => (b.Position - StoryNpcWalker.CanopyBedCenter).Length < 0.01f);
        director.TeleportPlayer(new Vector2(19.6f, 11.7f));
        Assert.Equal("[E] GO TO SLEEP", StoryHudOverlayRenderer.ComputeBannerLayout(director.CreateSnapshot(), GamePlayMode.StoryMode).ActionPrompt);

        var bossMap = SpiderEscapeController.LoadDefaultBossMap();
        var escape = new SpiderEscapeController(bossMap, new GameEventBus());
        escape.Boss.Teleport(new Vector2(16.5f, 6.5f));
        var playerPos = new Vector2(8.5f, 6.5f);
        for (var i = 0; i < 65; i++) escape.Step(0.03f, false, playerPos);

        var bossSnap = escape.CreateSnapshot(playerPos, 0f, "Sneak", 3, "Escape");
        Assert.Contains(bossSnap.Entities, e => e.Type == EntityType.WebProjectile);
        Assert.Contains(bossSnap.Entities, e => e.Type == EntityType.WebTrap && (e.Position - playerPos).Length < 0.05f);

        // Real garden is dead muddy dirt while Cozy Other World garden is lush emerald turf with >= 100 blooming props
        var realMud = MoodPalette.GetFloorColor(new TileRenderState(4, 18, true, false), WorldMood.RealBoring);
        var cozyTurf = MoodPalette.GetFloorColor(new TileRenderState(4, 18, true, false), WorldMood.OtherCozy);
        Assert.True(realMud.X > realMud.Y && realMud.Y > realMud.Z, "Real garden should be dead muddy brown dirt.");
        Assert.True(cozyTurf.Y > realMud.Y * 2.0f, "Cozy Other World garden should be dramatically greener than Real World.");
        Assert.True(GardenPropsLayout.BuildGardenProps(WorldMood.OtherCozy).Count >= 100);
    }
}
