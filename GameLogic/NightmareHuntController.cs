using Coraline.AI;
using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public sealed class NightmareHuntController
{
    private const float ExtractionHoldSeconds = 1.0f;
    private const float SeeingStoneRechargeRate = 110f;

    private readonly LevelMap _map;
    private readonly GameEventBus _eventBus;
    private readonly List<GuardAgent> _guards = [];
    private readonly HashSet<int> _collectedEyeIds = [];
    private float _distractionCooldown;
    private float _extractionProgress;

    public float DetectionPercent { get; private set; }
    public float SeeingStoneChargePercent { get; private set; } = 100f;
    public bool IsSeeingStoneXRayActive { get; private set; }
    public bool IsGameOver { get; private set; }
    public bool IsDoorReadyToUnlock => _collectedEyeIds.Count >= 3;
    public bool IsExtractionComplete { get; private set; }
    public int CollectedEyes => _collectedEyeIds.Count;
    public IReadOnlyList<GuardAgent> Guards => _guards;

    public NightmareHuntController(LevelMap map, GameEventBus eventBus)
    {
        _map = map;
        _eventBus = eventBus;
        foreach (var g in map.Guards)
            _guards.Add(new GuardAgent(g.Id, g.Waypoints.Select(w => new Vector2(w.X + 0.5f, w.Y + 0.5f))));
    }

    public void SetDetectionPercent(float percent) => DetectionPercent = Math.Clamp(percent, 0f, 100f);

    public void EmitMovementNoise(Vector2 pos, IPlayerStance stance)
    {
        if (stance.NoiseRadius <= 0f) return;
        var noise = new NoiseEmittedEvent(pos, stance.NoiseRadius, stance.Name);
        _eventBus.Publish(noise);
        NotifyGuardsOfNoise(noise);
    }

    public void Step(float deltaTime, IInputProvider input, Vector2 playerPos, float playerRotRad)
    {
        if (IsGameOver || IsExtractionComplete) return;

        if (SeeingStoneChargePercent < 100f)
            SeeingStoneChargePercent = Math.Min(100f, SeeingStoneChargePercent + SeeingStoneRechargeRate * deltaTime);

        if (input.IsToggleWorldPressed() && SeeingStoneChargePercent >= 100f)
        {
            IsSeeingStoneXRayActive = !IsSeeingStoneXRayActive;
            SeeingStoneChargePercent = 0f;
        }

        if (_distractionCooldown > 0f) _distractionCooldown -= deltaTime;
        if (input.IsDistractionPressed() && _distractionCooldown <= 0f)
        {
            _distractionCooldown = 1.0f;
            var landing = LineOfSight.CastVisionRay(_map, playerPos, playerRotRad, 3.5f, WorldDimension.OtherWorld);
            var noise = new NoiseEmittedEvent(landing, 8.0f, "Distraction");
            _eventBus.Publish(noise);
            NotifyGuardsOfNoise(noise);
        }

        UpdateGuardsAndDetection(deltaTime, playerPos);
        if (!IsGameOver) UpdateEyesAndDoor(deltaTime, input.IsInteractHeld(), playerPos);
    }

    public void AppendEntities(List<EntityRenderState> entities)
    {
        foreach (var eye in _map.GhostEyes.Where(e => !_collectedEyeIds.Contains(e.Id)))
            entities.Add(new EntityRenderState(10 + eye.Id, EntityType.GhostEye, new(eye.X + 0.5f, eye.Y + 0.5f), 0f, "Idle", WorldDimension.OtherWorld));

        foreach (var guard in _guards)
            entities.Add(new EntityRenderState(guard.EntityId, EntityType.Guard, guard.Position, guard.RotationRad, guard.State.ToString(), WorldDimension.OtherWorld));
    }

    private void NotifyGuardsOfNoise(NoiseEmittedEvent noise)
    {
        foreach (var guard in _guards)
            if ((guard.Position - noise.Origin).Length <= noise.Radius) guard.OnNoiseHeard(noise.Origin);
    }

    private void UpdateGuardsAndDetection(float deltaTime, Vector2 playerPos)
    {
        var spotted = false;
        foreach (var guard in _guards)
        {
            var inProx = (guard.Position - playerPos).Length <= GameWorldState.GuardProximityRange;
            var inLos = LineOfSight.HasLineOfSight(
                _map, guard.Position, guard.RotationRad, playerPos,
                GameWorldState.GuardVisionRange, GameWorldState.GuardFovRad, WorldDimension.OtherWorld);

            if (inProx || inLos) spotted = true;
            guard.Update(deltaTime, _map, playerPos, DetectionPercent);
            if (guard.State == GuardBehaviorState.AlertChase && (guard.Position - playerPos).Length < 0.65f)
                IsGameOver = true;
        }

        var prev = DetectionPercent;
        var rate = spotted ? 90.0f : -20.0f;
        DetectionPercent = Math.Clamp(DetectionPercent + rate * deltaTime, 0f, 100f);
        if (prev < 100f && DetectionPercent >= 100f)
            _eventBus.Publish(new NoiseEmittedEvent(playerPos, 0f, "Alert"));
    }

    private void UpdateEyesAndDoor(float deltaTime, bool interactHeld, Vector2 playerPos)
    {
        foreach (var eye in _map.GhostEyes.Where(e => !_collectedEyeIds.Contains(e.Id) && (new Vector2(e.X + 0.5f, e.Y + 0.5f) - playerPos).Length < 0.85f))
        {
            _collectedEyeIds.Add(eye.Id);
            _eventBus.Publish(new GhostEyeCollectedEvent(eye.Id, _collectedEyeIds.Count));
        }

        var doorPos = new Vector2(_map.SmallDoor.X + 0.5f, _map.SmallDoor.Y + 0.5f);
        var canExtract = interactHeld && IsDoorReadyToUnlock && (doorPos - playerPos).Length < 1.25f;
        _extractionProgress = canExtract ? _extractionProgress + deltaTime : 0f;
        IsExtractionComplete = _extractionProgress >= ExtractionHoldSeconds;
    }
}
