using Coraline.Core;
using Coraline.GameLogic;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class TitleAndStoryHudTests
{
    private sealed class MockInput : IInputProvider
    {
        public Vector2 Move { get; set; } = Vector2.Zero;
        public bool Interact { get; set; }
        public Vector2 GetMovementAxes() => Move;
        public bool IsSprintHeld() => false;
        public bool IsToggleWorldPressed() => false;
        public bool IsInteractHeld() => Interact;
        public bool IsDistractionPressed() => false;
    }

    private static void TapInteract(StoryDirector d) { d.Step(0.016f, new MockInput { Interact = false }); d.Step(0.016f, new MockInput { Interact = true }); }

    private static (StoryDirector Director, LevelMap Map) AdvanceToNightmareHunt()
    {
        var map = MapLoader.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "story_house_garden.json"));
        var d = new StoryDirector(map, new GameEventBus());
        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        d.TeleportPlayer(door); TapInteract(d); d.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        var bed = map.GetStoryPoint("Bed")!;
        d.TeleportPlayer(new Vector2(bed.X + 0.5f, bed.Y + 0.5f)); TapInteract(d); d.Step(StoryDirector.SleepFadeDurationSeconds + 0.1f, new MockInput());
        d.TeleportPlayer(door); TapInteract(d); d.Step(StoryDirector.TunnelDurationSeconds + 0.1f, new MockInput());
        TapInteract(d); TapInteract(d);
        return (d, map);
    }

    [Fact]
    public void StoryDirector_RetryCurrentAct_ResetsNightmareHuntWithoutRestartingCampaign()
    {
        var (d, map) = AdvanceToNightmareHunt();
        var eye = map.GhostEyes[0];
        d.TeleportPlayer(new Vector2(eye.X + 0.5f, eye.Y + 0.5f));
        d.Step(0.016f, new MockInput());
        Assert.Equal(1, d.Hunt.CollectedEyes);

        d.Hunt.SetDetectionPercent(100f);
        d.Hunt.Guards[0].Teleport(d.PlayerPosition + new Vector2(0.15f, 0f));
        d.Step(0.016f, new MockInput());
        Assert.True(d.IsGameOver);

        d.RetryCurrentAct();

        Assert.False(d.IsGameOver);
        Assert.Equal(StoryPhase.NightmareHunt, d.CurrentPhase);
        Assert.True(d.IsSmallDoorLocked);
        Assert.Equal(0, d.Hunt.CollectedEyes);
        Assert.Equal(0f, d.Hunt.DetectionPercent);
    }

    [Fact]
    public void StoryDirector_RetryCurrentAct_ResetsSpiderBossEscapeInAct5()
    {
        var (d, map) = AdvanceToNightmareHunt();
        foreach (var eye in map.GhostEyes) { d.TeleportPlayer(new Vector2(eye.X + 0.5f, eye.Y + 0.5f)); d.Step(0.016f, new MockInput()); }
        d.TeleportPlayer(new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f));
        d.Step(1.1f, new MockInput { Interact = true });
        Assert.Equal(StoryPhase.SpiderBossEscape, d.CurrentPhase);

        d.BossEscape!.Boss.Teleport(d.PlayerPosition + new Vector2(0.2f, 0f));
        d.Step(0.016f, new MockInput());
        Assert.True(d.IsGameOver);

        d.RetryCurrentAct();

        Assert.False(d.IsGameOver);
        Assert.Equal(StoryPhase.SpiderBossEscape, d.CurrentPhase);
        Assert.Equal(WorldMood.SpiderWebWorld, d.ActiveMood);
        Assert.False(d.BossEscape.IsEscaped);
    }

    [Fact]
    public void GameSessionController_SwitchesModesTitleAndRetryCorrectly()
    {
        var session = new GameSessionController(new GameEventBus());
        Assert.Equal(GamePlayMode.TitleScreen, session.ActiveMode);

        session.StartClassicMode();
        Assert.Equal(GamePlayMode.ClassicStealth, session.ActiveMode);
        Assert.NotNull(session.Classic);

        session.StartStoryMode();
        Assert.Equal(GamePlayMode.StoryMode, session.ActiveMode);
        Assert.Equal(StoryPhase.RealWorldIntro, session.CreateSnapshot().CurrentPhase);

        session.ReturnToTitle();
        Assert.Equal(GamePlayMode.TitleScreen, session.ActiveMode);
    }

    [Fact]
    public void StoryHudOverlayRenderer_ComputesLayoutsAndRasterizesVisibleTextures()
    {
        var title = StoryHudOverlayRenderer.ComputeBannerLayout(new RenderSnapshot(), GamePlayMode.TitleScreen);
        var act4Fail = StoryHudOverlayRenderer.ComputeBannerLayout(
            new RenderSnapshot { CurrentPhase = StoryPhase.NightmareHunt, ActiveMood = WorldMood.OtherNightmare, IsGameOver = true, ObjectiveHint = "Find 3 Ghost Eyes" },
            GamePlayMode.StoryMode);
        var classic = StoryHudOverlayRenderer.ComputeBannerLayout(new RenderSnapshot { CollectedEyes = 2 }, GamePlayMode.ClassicStealth);

        Assert.True(title.ShowTitleMenu);
        Assert.Contains("ACT 4", act4Fail.ChapterLabel);
        Assert.Contains("RETRY ACT", act4Fail.ActionPrompt);
        Assert.Equal("CLASSIC STEALTH", classic.ChapterLabel);
        Assert.Contains("(2/3)", classic.ObjectiveText);

        Assert.True(StoryHudOverlayRenderer.RenderTitleMenuTexture().RgbaBytes.Where((_, idx) => idx % 4 == 3).Count(a => a == 255) > 500);
        Assert.True(StoryHudOverlayRenderer.RenderBannerTexture(act4Fail).RgbaBytes.Where((_, idx) => idx % 4 == 3).Count(a => a == 255) > 200);
        Assert.True(StoryHudOverlayRenderer.RenderPromptTexture(act4Fail.ActionPrompt).RgbaBytes.Where((_, idx) => idx % 4 == 3).Count(a => a == 255) > 100);
    }
}
