using Coraline.Audio;
using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class FullStoryCampaignIntegrationTests
{
    private sealed class MockInput : IInputProvider
    {
        public Vector2 Move { get; set; } = Vector2.Zero;
        public bool Sprint { get; set; } public bool Toggle { get; set; } public bool Interact { get; set; } public bool Distract { get; set; }
        public Vector2 GetMovementAxes() => Move;
        public bool IsSprintHeld() => Sprint;
        public bool IsToggleWorldPressed() => Toggle;
        public bool IsInteractHeld() => Interact;
        public bool IsDistractionPressed() => Distract;
    }

    private sealed class RecordingAudio : IAudioService { public List<string> Sounds { get; } = []; public void Play(string soundName) => Sounds.Add(soundName); }

    private static (StoryDirector Director, LevelMap Map, RecordingAudio Audio, AudioTriggerSystem Sfx) CreateCampaign()
    {
        var map = MapLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json"));
        var bus = new GameEventBus(); var audio = new RecordingAudio();
        return (new StoryDirector(map, bus), map, audio, new AudioTriggerSystem(bus, audio));
    }

    private static void TapInteract(StoryDirector director) { director.Step(0.016f, new MockInput { Interact = false }); director.Step(0.016f, new MockInput { Interact = true }); }

    [Fact]
    public void StoryCampaign_CompleteFiveActPlaythrough_FromRealWorldToVictory()
    {
        var (director, map, audio, sfx) = CreateCampaign();
        using var _ = sfx;

        // Act 1: Real World — talk to distracted Mom, visit dead garden, enter Small Door
        var realMom = map.NpcSpawns.First(n => n.Type == EntityType.RealMom);
        director.TeleportPlayer(new Vector2(realMom.X + 0.5f, realMom.Y + 0.5f));
        TapInteract(director);
        Assert.Equal("Mom", director.CreateSnapshot().ActiveDialogue!.Speaker);
        TapInteract(director);
        TapInteract(director);
        Assert.Null(director.CreateSnapshot().ActiveDialogue);

        var garden = map.GetStoryPoint("GardenCenter")!;
        director.TeleportPlayer(new Vector2(garden.X + 0.5f, garden.Y + 0.5f));
        director.Step(0.1f, new MockInput { Move = Vector2.UnitX });
        Assert.Equal(WorldMood.RealBoring, director.ActiveMood);

        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        director.TeleportPlayer(door);
        TapInteract(director);
        Assert.Equal(StoryPhase.TunnelToOther, director.CurrentPhase);
        Assert.Contains("tunnel_chime", audio.Sounds);

        // Act 2: Cozy Other World — greet Other Mom, then sleep in Bed -> auto-return to Real World
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        Assert.Equal(StoryPhase.OtherWorldCozy, director.CurrentPhase);
        Assert.Equal(WorldMood.OtherCozy, director.ActiveMood);
        Assert.Contains("cozy_bell", audio.Sounds);

        var bed = map.GetStoryPoint("Bed")!;
        director.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f));
        TapInteract(director);
        Assert.Equal(StoryPhase.SleepToReal, director.CurrentPhase);
        director.Step(StoryDirector.SleepFadeDurationSeconds + 0.1f, new MockInput());
        Assert.Equal(StoryPhase.RealWorldReturn, director.CurrentPhase);
        Assert.Equal(WorldDimension.RealWorld, director.ActiveWorld);

        // Act 3: Second Visit -> Button Offer -> Refuse -> Door Locks & Nightmare Begins
        director.TeleportPlayer(door);
        TapInteract(director);
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        Assert.Equal(StoryPhase.ButtonOffer, director.CurrentPhase);
        TapInteract(director);
        TapInteract(director);
        Assert.Equal(StoryPhase.NightmareHunt, director.CurrentPhase);
        Assert.True(director.IsSmallDoorLocked);
        Assert.Contains("door_lock", audio.Sounds);
        Assert.Contains("monster_sting", audio.Sounds);

        // Act 4: Collect all 3 Ghost Eyes (Tab stays trapped in OtherWorld), unlock & exit to Act 5
        director.Step(0.016f, new MockInput { Toggle = true });
        Assert.Equal(WorldDimension.OtherWorld, director.ActiveWorld);
        foreach (var eye in map.GhostEyes)
        {
            director.TeleportPlayer(new Vector2(eye.X + 0.5f, eye.Y + 0.5f));
            director.Step(0.016f, new MockInput());
        }
        Assert.Equal(3, audio.Sounds.Count(s => s == "ghost_eye"));
        Assert.False(director.IsSmallDoorLocked);

        director.TeleportPlayer(door);
        director.Step(1.1f, new MockInput { Interact = true });
        Assert.Equal(StoryPhase.SpiderBossEscape, director.CurrentPhase);

        // Act 5: Spider-Beldam Boss Escape — trigger web/lunge cues, dodge to Escape Door & hold E
        var boss = director.BossEscape!.Boss;
        var bossDoor = new Vector2(director.BossEscape.BossMap.SmallDoor.X + 0.5f, director.BossEscape.BossMap.SmallDoor.Y + 0.5f);
        boss.Teleport(new Vector2(18.5f, 6.5f));
        director.TeleportPlayer(new Vector2(6.5f, 6.5f));
        for (var i = 0; i < 45; i++) director.Step(0.1f, new MockInput());
        Assert.Contains("web_shot", audio.Sounds);

        boss.Teleport(new Vector2(3.5f, 2.5f));
        director.TeleportPlayer(bossDoor);
        director.Step(0.016f, new MockInput { Interact = false });
        director.Step(1.1f, new MockInput { Interact = true });

        Assert.True(director.IsGameWon);
        Assert.False(director.IsGameOver);
        Assert.Equal(StoryPhase.Victory, director.CurrentPhase);
        Assert.Equal(WorldDimension.RealWorld, director.ActiveWorld);
    }

    [Fact]
    public void StoryCampaign_Act4CaughtByMonster_FreezesSimulationAndPreventsVictory()
    {
        var (director, map, _, sfx) = CreateCampaign();
        using var _ = sfx;

        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        director.TeleportPlayer(door); TapInteract(director);
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        var bed = map.GetStoryPoint("Bed")!;
        director.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f)); TapInteract(director);
        director.Step(StoryDirector.SleepFadeDurationSeconds + 0.1f, new MockInput());
        director.TeleportPlayer(door); TapInteract(director);
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        TapInteract(director); TapInteract(director);

        var guard = director.Hunt.Guards[0];
        director.Hunt.SetDetectionPercent(100f);
        guard.Teleport(director.PlayerPosition + new Vector2(0.15f, 0f));
        director.Step(0.05f, new MockInput { Move = Vector2.UnitX });

        var frozenPos = director.PlayerPosition;
        director.Step(0.5f, new MockInput { Move = Vector2.UnitX, Interact = true });

        Assert.True(director.IsGameOver);
        Assert.False(director.IsGameWon);
        Assert.Equal(frozenPos, director.PlayerPosition);
    }

    [Fact]
    public void StoryCampaign_AllMapsModelsAndAudioAssets_ExistAndLoadHeadlessly()
    {
        string[] maps = ["level1_other_house.json", "story_house_garden.json", "level2_spider_lair.json"];
        foreach (var mapFile in maps)
        {
            var m = MapLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", mapFile));
            Assert.NotEmpty(m.Tiles);
        }

        foreach (var modelFile in StoryModelManifest.AllFiles)
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Models", modelFile)), $"Missing {modelFile}");

        string[] wavs = ["alert.wav", "cozy_bell.wav", "distraction.wav", "door_lock.wav", "footsteps.wav", "ghost_eye.wav", "monster_sting.wav", "spider_lunge.wav", "tunnel_chime.wav", "web_shot.wav", "world_shift.wav"];
        foreach (var wav in wavs)
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", wav)), $"Missing {wav}");
    }

    [Fact]
    public void StoryCampaign_SnapshotsAcrossAllPhases_MaintainCoreInvariants()
    {
        var (director, map, _, sfx) = CreateCampaign();
        using var _ = sfx;

        void AssertValidSnapshot(RenderSnapshot snap)
        {
            Assert.NotEmpty(snap.Tiles);
            Assert.Contains(snap.Entities, e => e.Type == EntityType.Player);
            Assert.Contains(snap.Entities, e => e.Type == EntityType.SmallDoor);
            Assert.False(string.IsNullOrWhiteSpace(snap.ObjectiveHint));
        }

        AssertValidSnapshot(director.CreateSnapshot());
        director.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        TapInteract(director);
        AssertValidSnapshot(director.CreateSnapshot());
        director.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        AssertValidSnapshot(director.CreateSnapshot());
    }
}
