using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.AI;

public enum SpiderBossState { Stalk, WebShot, LungeTelegraph, SpiderLunge, Recover }

public sealed class WebProjectileState { public int Id { get; init; } public Vector2 Position { get; set; } public Vector2 Target { get; init; } }

public sealed class StickyWebZone { public int Id { get; init; } public Vector2 Center { get; init; } public float Radius { get; init; } = 1.15f; public float RemainingSeconds { get; set; } = 6.0f; }

public sealed class SpiderBeldamBoss
{
    public const float CatchRadius = 0.72f;
    public const float StalkSpeed = 2.35f;
    public const float LungeSpeed = 6.50f;
    public const float TelegraphDuration = 0.65f;
    public const float MaxLungeDuration = 1.20f;
    public const float RecoverDuration = 0.75f;
    private const float AttackInterval = 1.80f;
    private const float ProjectileSpeed = 9.0f;
    private const int MaxActiveWebs = 5;

    private readonly GameEventBus _eventBus;
    private readonly List<WebProjectileState> _projectiles = [];
    private readonly List<StickyWebZone> _webs = [];
    private float _stateTimer;
    private float _attackCooldown = AttackInterval;
    private Vector2 _lungeTarget;
    private bool _nextAttackIsLunge;
    private int _nextHazardId = 500;

    public int EntityId { get; }
    public Vector2 Position { get; private set; }
    public float RotationRad { get; private set; }
    public SpiderBossState State { get; private set; } = SpiderBossState.Stalk;
    public Vector2 TelegraphStart { get; private set; }
    public Vector2 TelegraphEnd { get; private set; }
    public IReadOnlyList<WebProjectileState> Projectiles => _projectiles;
    public IReadOnlyList<StickyWebZone> WebZones => _webs;

    public SpiderBeldamBoss(int entityId, Vector2 spawnPosition, GameEventBus eventBus) { EntityId = entityId; Position = spawnPosition; _eventBus = eventBus; }

    public void Teleport(Vector2 position) => Position = position;

    public bool IsPointInStickyWeb(Vector2 point) =>
        _webs.Any(w => (w.Center - point).Length <= w.Radius);

    public bool HasCaughtPlayer(Vector2 playerPos) =>
        (Position - playerPos).Length < CatchRadius;

    public BossSnapshot CreateBossSnapshot() => new(
        IsActive: true,
        StateTag: State.ToString(),
        ActiveAttack: State switch
        {
            SpiderBossState.WebShot => BossAttackKind.WebShot,
            SpiderBossState.LungeTelegraph or SpiderBossState.SpiderLunge => BossAttackKind.SpiderLunge,
            _ => BossAttackKind.None
        },
        TelegraphStart: TelegraphStart,
        TelegraphEnd: TelegraphEnd);

    public void AppendEntities(List<EntityRenderState> entities)
    {
        entities.Add(new EntityRenderState(EntityId, EntityType.SpiderBeldam, Position, RotationRad, State.ToString(), WorldDimension.OtherWorld));
        foreach (var web in _webs)
            entities.Add(new EntityRenderState(web.Id, EntityType.WebZone, web.Center, 0f, "Sticky", WorldDimension.OtherWorld));
        foreach (var proj in _projectiles)
        {
            entities.Add(new EntityRenderState(proj.Id, EntityType.WebProjectile, proj.Position, 0f, "Flying", WorldDimension.OtherWorld));
            entities.Add(new EntityRenderState(proj.Id + 1000, EntityType.WebTrap, proj.Target, 0f, "WebTarget", WorldDimension.OtherWorld));
        }
    }

    public void Update(float deltaTime, GameLogic.LevelMap map, Vector2 playerPos)
    {
        UpdateHazards(deltaTime);

        switch (State)
        {
            case SpiderBossState.Stalk:
                StepStalk(deltaTime, map, playerPos);
                break;
            case SpiderBossState.WebShot:
                _stateTimer -= deltaTime;
                if (_stateTimer <= 0f) State = SpiderBossState.Stalk;
                break;
            case SpiderBossState.LungeTelegraph:
                _stateTimer -= deltaTime;
                if (_stateTimer <= 0f)
                {
                    State = SpiderBossState.SpiderLunge;
                    _stateTimer = MaxLungeDuration;
                    _eventBus.Publish(new BossAttackEvent(BossAttackKind.SpiderLunge, Position, _lungeTarget));
                }
                break;
            case SpiderBossState.SpiderLunge:
                _stateTimer -= deltaTime;
                var moved = MoveTowards(_lungeTarget, LungeSpeed, deltaTime, map);
                if (!moved || _stateTimer <= 0f || (_lungeTarget - Position).LengthSquared < 0.09f)
                {
                    State = SpiderBossState.Recover;
                    _stateTimer = RecoverDuration;
                    TelegraphStart = Vector2.Zero;
                    TelegraphEnd = Vector2.Zero;
                }
                break;
            case SpiderBossState.Recover:
                _stateTimer -= deltaTime;
                if (_stateTimer <= 0f)
                {
                    State = SpiderBossState.Stalk;
                    _attackCooldown = AttackInterval;
                }
                break;
        }
    }

    private void StepStalk(float deltaTime, GameLogic.LevelMap map, Vector2 playerPos)
    {
        var doorPos = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        var speed = (doorPos - playerPos).Length < 5.5f ? StalkSpeed * 1.25f : StalkSpeed;
        var path = AStarPathfinder.FindPath(map, Position, playerPos, WorldDimension.OtherWorld);
        var next = path.Count > 1 ? path[1] : playerPos;
        MoveTowards(next, speed, deltaTime, map);

        _attackCooldown -= deltaTime;
        if (_attackCooldown > 0f) return;

        if (_nextAttackIsLunge)
        {
            _nextAttackIsLunge = false;
            TelegraphStart = Position;
            var dir = (playerPos - Position).LengthSquared > 0.001f ? (playerPos - Position).Normalized() : Vector2.UnitX;
            _lungeTarget = GameLogic.LineOfSight.CastVisionRay(map, Position, MathF.Atan2(dir.Y, dir.X), 6.5f, WorldDimension.OtherWorld);
            TelegraphEnd = _lungeTarget;
            RotationRad = MathF.Atan2(dir.Y, dir.X);
            State = SpiderBossState.LungeTelegraph;
            _stateTimer = TelegraphDuration;
        }
        else
        {
            _nextAttackIsLunge = true;
            _projectiles.Add(new WebProjectileState { Id = _nextHazardId++, Position = Position, Target = playerPos });
            _eventBus.Publish(new BossAttackEvent(BossAttackKind.WebShot, Position, playerPos));
            State = SpiderBossState.WebShot;
            _stateTimer = 0.25f;
            _attackCooldown = AttackInterval;
        }
    }

    private void UpdateHazards(float deltaTime)
    {
        for (var i = _webs.Count - 1; i >= 0; i--)
        {
            _webs[i].RemainingSeconds -= deltaTime;
            if (_webs[i].RemainingSeconds <= 0f) _webs.RemoveAt(i);
        }

        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            var proj = _projectiles[i];
            var delta = proj.Target - proj.Position;
            var dist = delta.Length;
            if (dist <= ProjectileSpeed * deltaTime || dist < 0.15f)
            {
                _projectiles.RemoveAt(i);
                if (_webs.Count >= MaxActiveWebs) _webs.RemoveAt(0);
                _webs.Add(new StickyWebZone { Id = _nextHazardId++, Center = proj.Target });
            }
            else
            {
                proj.Position += (delta / dist) * ProjectileSpeed * deltaTime;
            }
        }
    }

    private bool MoveTowards(Vector2 target, float speed, float deltaTime, GameLogic.LevelMap map)
    {
        var delta = target - Position;
        var dist = delta.Length;
        if (dist <= 0.001f) return true;

        var dir = delta / dist;
        RotationRad = MathF.Atan2(dir.Y, dir.X);
        var next = Position + dir * MathF.Min(dist, speed * deltaTime);
        if (!map.IsWalkable((int)MathF.Floor(next.X), (int)MathF.Floor(next.Y), WorldDimension.OtherWorld))
            return false;

        Position = next;
        return true;
    }
}
