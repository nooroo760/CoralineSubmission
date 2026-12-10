using Coraline.Core;

namespace Coraline.Audio;

public sealed class AudioTriggerSystem : IDisposable
{
    private readonly IAudioService _audioService;
    private float _footstepCooldown;
    private bool _disposed;

    public AudioTriggerSystem(GameEventBus eventBus, IAudioService audioService)
    {
        _audioService = audioService;
        eventBus.Subscribe<NoiseEmittedEvent>(OnNoiseEmitted);
        eventBus.Subscribe<WorldShiftedEvent>(OnWorldShifted);
        eventBus.Subscribe<GhostEyeCollectedEvent>(OnGhostEyeCollected);
        eventBus.Subscribe<StoryPhaseChangedEvent>(OnStoryPhaseChanged);
        eventBus.Subscribe<DialogueAdvancedEvent>(OnDialogueAdvanced);
        eventBus.Subscribe<ButtonOfferRefusedEvent>(OnButtonOfferRefused);
        eventBus.Subscribe<BossAttackEvent>(OnBossAttack);
    }

    private void OnDialogueAdvanced(DialogueAdvancedEvent e)
    {
        if (_disposed) return;
        var isBeldam = e.Speaker.Contains("Other Mother", StringComparison.OrdinalIgnoreCase)
            || e.Speaker.Contains("Beldam", StringComparison.OrdinalIgnoreCase);
        _audioService.Play(isBeldam ? "dialogue_beldam" : "dialogue_advance");
    }

    public void Update(float deltaTime)
    {
        if (_footstepCooldown > 0f)
        {
            _footstepCooldown -= deltaTime;
        }
    }

    private void OnWorldShifted(WorldShiftedEvent e)
    {
        if (_disposed) return;
        _audioService.Play("world_shift");
    }

    private void OnGhostEyeCollected(GhostEyeCollectedEvent e)
    {
        if (_disposed) return;
        _audioService.Play("ghost_eye");
    }

    private void OnStoryPhaseChanged(StoryPhaseChangedEvent e)
    {
        if (_disposed) return;
        var clip = e.NewPhase switch
        {
            StoryPhase.TunnelToOther => "tunnel_chime",
            StoryPhase.OtherWorldCozy or StoryPhase.SleepToReal or StoryPhase.Victory => "cozy_bell",
            StoryPhase.NightmareHunt or StoryPhase.SpiderBossEscape => "monster_sting",
            _ => null
        };
        if (clip is not null) _audioService.Play(clip);
    }

    private void OnButtonOfferRefused(ButtonOfferRefusedEvent e)
    {
        if (_disposed) return;
        if (e.DoorLocked) _audioService.Play("door_lock");
        _audioService.Play("monster_sting");
    }

    private void OnBossAttack(BossAttackEvent e)
    {
        if (_disposed) return;
        if (e.Attack == BossAttackKind.WebShot) _audioService.Play("web_shot");
        else if (e.Attack == BossAttackKind.SpiderLunge) _audioService.Play("spider_lunge");
    }

    private void OnNoiseEmitted(NoiseEmittedEvent e)
    {
        if (_disposed) return;
        if (e.SourceTag == "Distraction")
        {
            _audioService.Play("distraction");
        }
        else if (e.SourceTag == "Sprint")
        {
            if (_footstepCooldown <= 0f)
            {
                _audioService.Play("footsteps");
                _footstepCooldown = 0.28f;
            }
        }
        else if (e.SourceTag == "Alert")
        {
            _audioService.Play("alert");
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }
}
