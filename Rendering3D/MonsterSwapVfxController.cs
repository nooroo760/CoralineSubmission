using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct MonsterSwapVfxSample(
    bool IsActive,
    float FractureIntensity,
    Vector3 ShakeOffset
);

public sealed class MonsterSwapVfxController
{
    public const float BurstDurationSeconds = 1.25f;

    private bool _hasPreviousFrame;
    private WorldMood _prevMood;
    private StoryPhase _prevPhase;
    private bool _prevDoorLocked;
    private float _burstRemaining;
    private float _elapsed;

    public MonsterSwapVfxSample CurrentSample { get; private set; }

    public void TriggerBurst()
    {
        _burstRemaining = BurstDurationSeconds;
        _elapsed = 0.0f;
    }

    public MonsterSwapVfxSample Update(RenderSnapshot snapshot, float deltaTime)
    {
        var safeDt = Math.Max(0.0f, deltaTime);

        if (_hasPreviousFrame && ShouldTriggerBurst(snapshot))
        {
            TriggerBurst();
        }

        _hasPreviousFrame = true;
        _prevMood = snapshot.ActiveMood;
        _prevPhase = snapshot.CurrentPhase;
        _prevDoorLocked = snapshot.IsSmallDoorLocked;

        if (_burstRemaining <= 0.0f)
        {
            CurrentSample = new MonsterSwapVfxSample(false, 0.0f, Vector3.Zero);
            return CurrentSample;
        }

        _burstRemaining = Math.Max(0.0f, _burstRemaining - safeDt);
        _elapsed += safeDt;

        var normalized = _burstRemaining / BurstDurationSeconds;
        var strength = normalized * normalized;
        var shake = new Vector3(
            MathF.Sin(_elapsed * 52.0f) * 0.28f * strength,
            MathF.Cos(_elapsed * 41.0f) * 0.12f * strength,
            MathF.Cos(_elapsed * 47.0f) * 0.28f * strength);

        CurrentSample = new MonsterSwapVfxSample(_burstRemaining > 0.0f, strength, shake);
        return CurrentSample;
    }

    private bool ShouldTriggerBurst(RenderSnapshot snapshot)
    {
        var enteredNightmareMood = !IsNightmareMood(_prevMood) && IsNightmareMood(snapshot.ActiveMood);
        var doorSlammedLocked = !_prevDoorLocked && snapshot.IsSmallDoorLocked;
        var refusedToHunt = _prevPhase == StoryPhase.ButtonOffer && snapshot.CurrentPhase == StoryPhase.NightmareHunt;
        return enteredNightmareMood || doorSlammedLocked || refusedToHunt;
    }

    private static bool IsNightmareMood(WorldMood mood) =>
        mood is WorldMood.OtherNightmare or WorldMood.SpiderWebWorld;
}
