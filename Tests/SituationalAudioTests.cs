using Coraline.Audio;
using Coraline.Core;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class SituationalAudioTests
{
    private sealed class RecordingAudio : IAudioService
    {
        public List<string> Played { get; } = [];
        public void Play(string soundName) => Played.Add(soundName);
    }

    private sealed class RecordingMusic : IMusicPlayer
    {
        public string? CurrentTrack { get; private set; }
        public float LastVolume { get; private set; }
        public List<string?> TrackHistory { get; } = [];
        public void SetTrack(string? trackName, float volume = 0.34f)
        {
            if (CurrentTrack != trackName) TrackHistory.Add(trackName);
            CurrentTrack = trackName;
            LastVolume = volume;
        }
        public void Dispose() { }
    }

    [Theory]
    [InlineData(true, true, StoryPhase.RealWorldIntro, WorldDimension.RealWorld, false, false, "bgm_title")]
    [InlineData(false, true, StoryPhase.RealWorldIntro, WorldDimension.RealWorld, false, false, "bgm_real_world")]
    [InlineData(false, true, StoryPhase.TunnelToOther, WorldDimension.RealWorld, false, false, "bgm_other_cozy")]
    [InlineData(false, true, StoryPhase.OtherWorldCozy, WorldDimension.OtherWorld, false, false, "bgm_other_cozy")]
    [InlineData(false, true, StoryPhase.ButtonOffer, WorldDimension.OtherWorld, false, false, "bgm_other_cozy")]
    [InlineData(false, true, StoryPhase.NightmareHunt, WorldDimension.OtherWorld, false, false, "bgm_nightmare")]
    [InlineData(false, true, StoryPhase.SpiderBossEscape, WorldDimension.OtherWorld, false, false, "bgm_boss")]
    [InlineData(false, true, StoryPhase.NightmareHunt, WorldDimension.OtherWorld, true, false, null)]
    [InlineData(false, true, StoryPhase.Victory, WorldDimension.RealWorld, false, true, "bgm_other_cozy")]
    [InlineData(false, false, StoryPhase.RealWorldIntro, WorldDimension.RealWorld, false, false, "bgm_real_world")]
    [InlineData(false, false, StoryPhase.RealWorldIntro, WorldDimension.OtherWorld, false, false, "bgm_nightmare")]
    public void ResolveMusicTrack_SelectsAppropriateTrackPerSituation(
        bool title, bool story, StoryPhase phase, WorldDimension world, bool over, bool won, string? expectedTrack)
    {
        var snap = new RenderSnapshot { CurrentPhase = phase, ActiveWorld = world, IsGameOver = over, IsGameWon = won };
        Assert.Equal(expectedTrack, SituationalAudioDirector.ResolveMusicTrack(snap, title, story));
    }

    [Fact]
    public void SituationalAudioDirector_PlaysWalkWebUnlockGameOverVictoryAndDucksMusic()
    {
        var sfx = new RecordingAudio();
        var music = new RecordingMusic();
        var director = new SituationalAudioDirector(sfx, music);

        static RenderSnapshot MakeSnap(float px, string state = "Sneak", bool locked = true, bool over = false, bool won = false, DialogueSnapshot? dlg = null) => new()
        {
            CurrentPhase = StoryPhase.NightmareHunt,
            ActiveWorld = WorldDimension.OtherWorld,
            IsSmallDoorLocked = locked,
            IsGameOver = over,
            IsGameWon = won,
            ActiveDialogue = dlg,
            Entities = [new(1, EntityType.Player, new(px, 3.0f), 0f, state, WorldDimension.OtherWorld)]
        };

        director.Update(MakeSnap(3.0f), isTitleScreen: false, isStoryMode: true, deltaTime: 0.016f);
        Assert.Equal("bgm_nightmare", music.CurrentTrack);

        director.Update(MakeSnap(3.3f), false, true, 0.40f);
        Assert.Contains("footstep_soft", sfx.Played);

        director.Update(MakeSnap(3.5f, state: "WebSlowed"), false, true, 0.40f);
        Assert.Contains("web_slow", sfx.Played);

        director.Update(MakeSnap(3.5f, locked: false), false, true, 0.016f);
        Assert.Contains("door_unlock", sfx.Played);

        director.Update(MakeSnap(3.5f, locked: false, dlg: new DialogueSnapshot(true, "Mom", "Hi", [])), false, true, 0.016f);
        Assert.True(music.LastVolume < 0.25f);

        director.Update(MakeSnap(3.5f, locked: false, over: true), false, true, 0.016f);
        Assert.Contains("game_over", sfx.Played);
        Assert.Null(music.CurrentTrack);

        director.Update(MakeSnap(3.5f, locked: false, won: true), false, true, 0.016f);
        Assert.Contains("victory_fanfare", sfx.Played);
    }

    [Fact]
    public void AudioTriggerSystem_PlaysDialogueSfxPerSpeaker()
    {
        var bus = new GameEventBus();
        var sfx = new RecordingAudio();
        using var system = new AudioTriggerSystem(bus, sfx);

        bus.Publish(new DialogueAdvancedEvent("Mom", "Go explore.", null));
        bus.Publish(new DialogueAdvancedEvent("Other Mother", "Buttons?", 0));

        Assert.Equal(["dialogue_advance", "dialogue_beldam"], sfx.Played);
    }

    [Theory]
    [InlineData("bgm_title.wav")]
    [InlineData("bgm_real_world.wav")]
    [InlineData("bgm_other_cozy.wav")]
    [InlineData("bgm_nightmare.wav")]
    [InlineData("bgm_boss.wav")]
    [InlineData("ui_click.wav")]
    [InlineData("dialogue_advance.wav")]
    [InlineData("dialogue_beldam.wav")]
    [InlineData("footstep_soft.wav")]
    [InlineData("web_slow.wav")]
    [InlineData("door_unlock.wav")]
    [InlineData("game_over.wav")]
    [InlineData("victory_fanfare.wav")]
    public void NewBgmAndInteractionWavs_ExistWithValidWaveHeaders(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", fileName);
        Assert.True(File.Exists(path), $"Expected audio file at {path}");
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 44);
        Assert.Equal((byte)'R', bytes[0]);
        Assert.Equal((byte)'W', bytes[8]);
    }
}
