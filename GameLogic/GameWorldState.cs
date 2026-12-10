using Coraline.AI;
using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public sealed class GameWorldState
{
    public const float GuardVisionRange = 5.0f;
    public const float GuardProximityRange = 2.5f;
    private const float ExtractionHoldSeconds = 1.0f;
    public static readonly float GuardFovRad = MathHelper.DegreesToRadians(60f);

    private readonly LevelMap _map;
    private readonly GameEventBus _eventBus;
    private readonly List<GuardAgent> _guards = [];
    private readonly HashSet<int> _collectedEyeIds = [];
    private readonly SneakStance _sneakStance = new();
    private readonly SprintStance _sprintStance = new();
    private float _distractionCooldown;
    private float _extractionProgress;
    private float _seeingStoneCharge = 100f;
    private float _toggleBufferTimer;
    private bool _wasToggleInputPressed;
    private const float SeeingStoneMaxCharge = 100f;
    private const float SeeingStoneRechargeRate = 110f; // recharges in ~0.91 s

    public Vector2 PlayerPosition { get; private set; }
    public float PlayerRotationRad { get; private set; }
    public IPlayerStance CurrentStance { get; private set; }
    public WorldDimension ActiveWorld { get; private set; } = WorldDimension.RealWorld;
    public float DetectionPercent { get; private set; }
    public float SeeingStoneChargePercent => _seeingStoneCharge;
    public bool IsGameWon { get; private set; }
    public bool IsGameOver { get; private set; }
    public IReadOnlyList<GuardAgent> Guards => _guards;

    public void SetDetectionPercent(float percent) => DetectionPercent = Math.Clamp(percent, 0f, 100f);

    public GameWorldState(LevelMap map, GameEventBus eventBus)
    {
        _map = map;
        _eventBus = eventBus;
        CurrentStance = _sneakStance;
        PlayerPosition = new Vector2(map.PlayerSpawn.X + 0.5f, map.PlayerSpawn.Y + 0.5f);
        foreach (var g in map.Guards) _guards.Add(new GuardAgent(g.Id, g.Waypoints.Select(w => new Vector2(w.X + 0.5f, w.Y + 0.5f))));
    }

    public void ToggleWorld()
    {
        ActiveWorld = ActiveWorld == WorldDimension.RealWorld ? WorldDimension.OtherWorld : WorldDimension.RealWorld;
        _eventBus.Publish(new WorldShiftedEvent(ActiveWorld));
    }

    public void Step(float deltaTime, IInputProvider input)
    {
        if (IsGameWon || IsGameOver) return;
        if (_seeingStoneCharge < SeeingStoneMaxCharge)
        {
            _seeingStoneCharge = Math.Min(SeeingStoneMaxCharge, _seeingStoneCharge + SeeingStoneRechargeRate * deltaTime);
        }

        var togglePressed = input.IsToggleWorldPressed();
        var freshToggleTap = togglePressed && !_wasToggleInputPressed;
        _wasToggleInputPressed = togglePressed;
        if (_toggleBufferTimer > 0f) _toggleBufferTimer = Math.Max(0f, _toggleBufferTimer - deltaTime);
        if (freshToggleTap && _seeingStoneCharge < SeeingStoneMaxCharge) _toggleBufferTimer = 0.25f;

        if ((togglePressed || _toggleBufferTimer > 0f) && _seeingStoneCharge >= SeeingStoneMaxCharge)
        {
            ToggleWorld();
            _seeingStoneCharge = 0f;
            _toggleBufferTimer = 0f;
        }

        if (_distractionCooldown > 0f) _distractionCooldown -= deltaTime;
        if (input.IsDistractionPressed() && _distractionCooldown <= 0f) ThrowDistraction();

        CurrentStance = input.IsSprintHeld() ? _sprintStance : _sneakStance;
        MovePlayer(deltaTime, input.GetMovementAxes());
        UpdateDetectionAndGuards(deltaTime);
        if (!IsGameOver) CheckCollectiblesAndExtraction(deltaTime, input.IsInteractHeld());
    }

    public RenderSnapshot CreateSnapshot()
    {
        var isReal = ActiveWorld == WorldDimension.RealWorld;
        var tiles = _map.Tiles.Select(t => new TileRenderState(t.X, t.Y, isReal ? t.RealWorldWalkable : t.OtherWorldWalkable, t.RealWorldWalkable != t.OtherWorldWalkable)).ToList();

        var entities = new List<EntityRenderState>
        {
            new(1, EntityType.Player, PlayerPosition, PlayerRotationRad, CurrentStance.Name, ActiveWorld),
            new(2, EntityType.SmallDoor, new Vector2(_map.SmallDoor.X + 0.5f, _map.SmallDoor.Y + 0.5f), 0f, "Door", ActiveWorld)
        };
        entities.AddRange(_map.GhostEyes.Where(e => !_collectedEyeIds.Contains(e.Id)).Select(eye => new EntityRenderState(10 + eye.Id, EntityType.GhostEye, new Vector2(eye.X + 0.5f, eye.Y + 0.5f), 0f, "Idle", WorldDimension.OtherWorld)));
        entities.AddRange(_guards.Select(guard => new EntityRenderState(guard.EntityId, EntityType.Guard, guard.Position, guard.RotationRad, guard.State.ToString(), WorldDimension.OtherWorld)));

        return new RenderSnapshot
        {
            ActiveWorld = ActiveWorld, DetectionPercent = DetectionPercent, SeeingStoneChargePercent = _seeingStoneCharge,
            CollectedEyes = _collectedEyeIds.Count, IsGameWon = IsGameWon, IsGameOver = IsGameOver,
            Tiles = tiles, Entities = entities, DebugLines = BuildGuardDebugLines()
        };
    }

    private List<(Vector2 Start, Vector2 End)> BuildGuardDebugLines()
    {
        var lines = new List<(Vector2 Start, Vector2 End)>();
        if (ActiveWorld != WorldDimension.OtherWorld) return lines;

        var halfFov = GuardFovRad * 0.5f;
        foreach (var guard in _guards)
        {
            var (left, center, right) = (
                LineOfSight.CastVisionRay(_map, guard.Position, guard.RotationRad - halfFov, GuardVisionRange, ActiveWorld),
                LineOfSight.CastVisionRay(_map, guard.Position, guard.RotationRad, GuardVisionRange, ActiveWorld),
                LineOfSight.CastVisionRay(_map, guard.Position, guard.RotationRad + halfFov, GuardVisionRange, ActiveWorld));
            lines.AddRange([(guard.Position, left), (guard.Position, center), (guard.Position, right), (left, center), (center, right)]);

            var path = AStarPathfinder.FindPath(_map, guard.Position, PlayerPosition, WorldDimension.OtherWorld);
            for (var i = 0; i < path.Count - 1; i++) lines.Add((path[i], path[i + 1]));
        }

        return lines;
    }

    public void TeleportPlayer(Vector2 position) => PlayerPosition = position;

    private void MovePlayer(float deltaTime, Vector2 moveAxes)
    {
        if (moveAxes.LengthSquared <= 0.0001f) return;

        var dir = moveAxes.Normalized();
        PlayerRotationRad = MathF.Atan2(dir.Y, dir.X);
        var step = dir * CurrentStance.MoveSpeed * deltaTime;
        var startPos = PlayerPosition;
        PlayerPosition = CollisionResolver.ResolvePlayerMove(_map, ActiveWorld, startPos, step);

        if (PlayerPosition != startPos && CurrentStance.NoiseRadius > 0.0f)
        {
            var noise = new NoiseEmittedEvent(PlayerPosition, CurrentStance.NoiseRadius, CurrentStance.Name);
            _eventBus.Publish(noise);
            NotifyGuardsOfNoise(noise);
        }
    }

    private void ThrowDistraction()
    {
        _distractionCooldown = 1.0f;
        var landing = LineOfSight.CastVisionRay(_map, PlayerPosition, PlayerRotationRad, 3.5f, ActiveWorld);
        var noise = new NoiseEmittedEvent(landing, 8.0f, "Distraction");
        _eventBus.Publish(noise);
        NotifyGuardsOfNoise(noise);
    }

    private void NotifyGuardsOfNoise(NoiseEmittedEvent noise)
    {
        foreach (var guard in _guards)
            if ((guard.Position - noise.Origin).Length <= noise.Radius) guard.OnNoiseHeard(noise.Origin);
    }

    private void UpdateDetectionAndGuards(float deltaTime)
    {
        var spotted = false;
        foreach (var guard in _guards)
        {
            var inProximity = (guard.Position - PlayerPosition).Length <= GuardProximityRange;
            var inLos = ActiveWorld == WorldDimension.OtherWorld &&
                        LineOfSight.HasLineOfSight(_map, guard.Position, guard.RotationRad, PlayerPosition, GuardVisionRange, GuardFovRad, WorldDimension.OtherWorld);

            if (inProximity || inLos) spotted = true;

            guard.Update(deltaTime, _map, PlayerPosition, DetectionPercent);
            if (guard.State == GuardBehaviorState.AlertChase && (guard.Position - PlayerPosition).Length < 0.65f) IsGameOver = true;
        }

        var prev = DetectionPercent;
        var rate = spotted ? 90.0f : -20.0f;
        DetectionPercent = Math.Clamp(DetectionPercent + rate * deltaTime, 0.0f, 100.0f);
        if (prev < 100.0f && DetectionPercent >= 100.0f) _eventBus.Publish(new NoiseEmittedEvent(PlayerPosition, 0f, "Alert"));
    }

    private void CheckCollectiblesAndExtraction(float deltaTime, bool interactHeld)
    {
        if (ActiveWorld == WorldDimension.OtherWorld)
        {
            foreach (var eye in _map.GhostEyes.Where(e => !_collectedEyeIds.Contains(e.Id) && (new Vector2(e.X + 0.5f, e.Y + 0.5f) - PlayerPosition).Length < 0.85f))
            {
                _collectedEyeIds.Add(eye.Id);
                _eventBus.Publish(new GhostEyeCollectedEvent(eye.Id, _collectedEyeIds.Count));
            }
        }

        var doorPos = new Vector2(_map.SmallDoor.X + 0.5f, _map.SmallDoor.Y + 0.5f);
        var canExtract = interactHeld && _collectedEyeIds.Count >= 3 && (doorPos - PlayerPosition).Length < 1.25f;
        _extractionProgress = canExtract ? _extractionProgress + deltaTime : 0f;
        IsGameWon = _extractionProgress >= ExtractionHoldSeconds;
    }
}
