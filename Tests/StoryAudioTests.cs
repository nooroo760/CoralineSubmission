using Coraline.Audio;
using Coraline.Core;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class StoryAudioTests
{
    private sealed class RecordingAudioService : IAudioService
    {
        public List<string> Played { get; } = [];
        public void Play(string soundName) => Played.Add(soundName);
    }

    [Fact]
    public void StoryPhaseChanged_TriggersExpectedStoryAudioCues()
    {
        var bus = new GameEventBus();
        var audio = new RecordingAudioService();
        using var system = new AudioTriggerSystem(bus, audio);

        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.RealWorldIntro, StoryPhase.TunnelToOther, WorldMood.OtherCozy));
        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.TunnelToOther, StoryPhase.OtherWorldCozy, WorldMood.OtherCozy));
        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.ButtonOffer, StoryPhase.NightmareHunt, WorldMood.OtherNightmare));
        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.SpiderBossEscape, StoryPhase.Victory, WorldMood.RealBoring));

        Assert.Equal(["tunnel_chime", "cozy_bell", "monster_sting", "cozy_bell"], audio.Played);
    }

    [Fact]
    public void ButtonOfferRefused_PlaysDoorLockAndMonsterSting()
    {
        var bus = new GameEventBus();
        var audio = new RecordingAudioService();
        using var system = new AudioTriggerSystem(bus, audio);

        bus.Publish(new ButtonOfferRefusedEvent(DoorLocked: true));

        Assert.Equal(["door_lock", "monster_sting"], audio.Played);
    }

    [Fact]
    public void BossAttack_PlaysWebShotAndSpiderLunge()
    {
        var bus = new GameEventBus();
        var audio = new RecordingAudioService();
        using var system = new AudioTriggerSystem(bus, audio);

        bus.Publish(new BossAttackEvent(BossAttackKind.WebShot, Vector2.Zero, Vector2.UnitX));
        bus.Publish(new BossAttackEvent(BossAttackKind.SpiderLunge, Vector2.Zero, Vector2.UnitX));

        Assert.Equal(["web_shot", "spider_lunge"], audio.Played);
    }

    [Fact]
    public void GhostEyeCollected_PlaysGhostEyeChime()
    {
        var bus = new GameEventBus();
        var audio = new RecordingAudioService();
        using var system = new AudioTriggerSystem(bus, audio);

        bus.Publish(new GhostEyeCollectedEvent(1, 1));

        Assert.Contains("ghost_eye", audio.Played);
    }

    [Fact]
    public void Dispose_SuppressesSubsequentStoryAudioTriggers()
    {
        var bus = new GameEventBus();
        var audio = new RecordingAudioService();
        var system = new AudioTriggerSystem(bus, audio);
        system.Dispose();

        bus.Publish(new StoryPhaseChangedEvent(StoryPhase.RealWorldIntro, StoryPhase.TunnelToOther, WorldMood.OtherCozy));
        bus.Publish(new ButtonOfferRefusedEvent(DoorLocked: true));
        bus.Publish(new BossAttackEvent(BossAttackKind.SpiderLunge, Vector2.Zero, Vector2.UnitX));
        bus.Publish(new GhostEyeCollectedEvent(1, 1));

        Assert.Empty(audio.Played);
    }

    [Theory]
    [InlineData("tunnel_chime.wav")]
    [InlineData("cozy_bell.wav")]
    [InlineData("door_lock.wav")]
    [InlineData("monster_sting.wav")]
    [InlineData("spider_lunge.wav")]
    [InlineData("web_shot.wav")]
    [InlineData("ghost_eye.wav")]
    [InlineData("world_shift.wav")]
    public void StoryAudioClips_ExistInOutputDirectoryWithValidWaveHeader(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio", fileName);
        Assert.True(File.Exists(path), $"Expected audio asset at {path}");

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 44, $"{fileName} is too small to be a valid PCM WAV.");
        Assert.Equal((byte)'R', bytes[0]);
        Assert.Equal((byte)'I', bytes[1]);
        Assert.Equal((byte)'F', bytes[2]);
        Assert.Equal((byte)'F', bytes[3]);
        Assert.Equal((byte)'W', bytes[8]);
        Assert.Equal((byte)'A', bytes[9]);
        Assert.Equal((byte)'V', bytes[10]);
        Assert.Equal((byte)'E', bytes[11]);
    }
}
