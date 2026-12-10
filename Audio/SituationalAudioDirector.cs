using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Audio;

public sealed class SituationalAudioDirector
{
    private readonly IAudioService _sfx;
    private readonly IMusicPlayer _music;
    private bool _hasPlayerPos;
    private Vector2 _lastPlayerPos;
    private float _walkStepCooldown;
    private bool _wasTitleScreen = true;
    private bool _wasGameOver;
    private bool _wasGameWon;
    private bool _wasDoorLocked;

    public SituationalAudioDirector(IAudioService sfx, IMusicPlayer music)
    {
        _sfx = sfx;
        _music = music;
    }

    public static string? ResolveMusicTrack(RenderSnapshot snapshot, bool isTitleScreen, bool isStoryMode)
    {
        if (isTitleScreen) return "bgm_title";
        if (snapshot.IsGameOver) return null;
        if (snapshot.IsGameWon) return "bgm_other_cozy";

        if (!isStoryMode)
            return snapshot.ActiveWorld == WorldDimension.OtherWorld ? "bgm_nightmare" : "bgm_real_world";

        return snapshot.CurrentPhase switch
        {
            StoryPhase.SpiderBossEscape => "bgm_boss",
            StoryPhase.NightmareHunt => "bgm_nightmare",
            StoryPhase.OtherWorldCozy or StoryPhase.ButtonOffer or StoryPhase.TunnelToOther or StoryPhase.Victory => "bgm_other_cozy",
            _ => "bgm_real_world"
        };
    }

    public static float ResolveTrackVolume(RenderSnapshot snapshot, bool isTitleScreen)
    {
        if (isTitleScreen) return 0.30f;
        if (snapshot.ActiveDialogue is { IsActive: true }) return 0.18f;
        return 0.34f;
    }

    public void PlayUiClick() => _sfx.Play("ui_click");

    public void ResetTracking()
    {
        _hasPlayerPos = false;
        _walkStepCooldown = 0f;
        _wasGameOver = false;
        _wasGameWon = false;
        _wasDoorLocked = false;
    }

    public void Update(RenderSnapshot snapshot, bool isTitleScreen, bool isStoryMode, float deltaTime)
    {
        if (_walkStepCooldown > 0f) _walkStepCooldown -= deltaTime;

        _music.SetTrack(ResolveMusicTrack(snapshot, isTitleScreen, isStoryMode), ResolveTrackVolume(snapshot, isTitleScreen));

        if (isTitleScreen)
        {
            _wasTitleScreen = true;
            ResetTracking();
            return;
        }

        if (_wasTitleScreen)
        {
            _wasTitleScreen = false;
            ResetTracking();
        }

        if (!_wasGameOver && snapshot.IsGameOver) _sfx.Play("game_over");
        if (!_wasGameWon && snapshot.IsGameWon) _sfx.Play("victory_fanfare");
        if (_wasDoorLocked && !snapshot.IsSmallDoorLocked && snapshot.CurrentPhase == StoryPhase.NightmareHunt)
            _sfx.Play("door_unlock");

        _wasGameOver = snapshot.IsGameOver;
        _wasGameWon = snapshot.IsGameWon;
        _wasDoorLocked = snapshot.IsSmallDoorLocked;

        UpdateWalkStepSfx(snapshot);
    }

    private void UpdateWalkStepSfx(RenderSnapshot snapshot)
    {
        if (snapshot.IsGameOver || snapshot.IsGameWon || snapshot.ActiveDialogue is { IsActive: true }) return;

        var player = snapshot.Entities.FirstOrDefault(e => e.Type == EntityType.Player && e.VisibleIn == snapshot.ActiveWorld);
        if (player.Type != EntityType.Player) return;

        if (_hasPlayerPos)
        {
            var movedDist = (player.Position - _lastPlayerPos).Length;
            var isSprint = player.StateTag == "Sprint";
            var sprintHandledByNoiseBus = snapshot.CurrentPhase == StoryPhase.NightmareHunt || snapshot.Entities.Any(e => e.Type == EntityType.Guard);
            if (movedDist > 0.0005f && movedDist < 1.5f && _walkStepCooldown <= 0f && (!isSprint || !sprintHandledByNoiseBus))
            {
                var isWebbed = player.StateTag == "WebSlowed";
                var clip = isWebbed ? "web_slow" : isSprint ? "footsteps" : "footstep_soft";
                _sfx.Play(clip);
                _walkStepCooldown = isWebbed ? 0.48f : isSprint ? 0.26f : 0.38f;
            }
        }

        _lastPlayerPos = player.Position;
        _hasPlayerPos = true;
    }
}
