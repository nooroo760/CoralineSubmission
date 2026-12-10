using Coraline.AI;
using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public sealed class SpiderEscapeController
{
    public const float WebSlowMultiplier = 0.45f;
    public const float EscapeHoldSeconds = 1.0f;
    private const float DoorInteractRange = 1.25f;

    private readonly LevelMap _bossMap;
    private readonly SpiderBeldamBoss _boss;
    private float _escapeHoldTimer;

    public LevelMap BossMap => _bossMap;
    public SpiderBeldamBoss Boss => _boss;
    public bool IsSlowedByWeb { get; private set; }
    public float EscapeHoldProgress => Math.Clamp(_escapeHoldTimer / EscapeHoldSeconds, 0f, 1f);
    public bool IsGameOver { get; private set; }
    public bool IsEscaped { get; private set; }

    public SpiderEscapeController(LevelMap bossMap, GameEventBus eventBus)
    {
        _bossMap = bossMap;
        var bossSpawn = bossMap.GetStoryPoint("BossSpawn");
        var spawnPos = bossSpawn is not null
            ? new Vector2(bossSpawn.X + 0.5f, bossSpawn.Y + 0.5f)
            : new Vector2(16.5f, 6.5f);
        _boss = new SpiderBeldamBoss(400, spawnPos, eventBus);
    }

    public static LevelMap LoadDefaultBossMap()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "level2_spider_lair.json");
        return MapLoader.LoadFromFile(path);
    }

    public Vector2 ResolveArenaMove(
        Vector2 startPos,
        Vector2 moveAxes,
        IPlayerStance stance,
        float deltaTime,
        ref float rotationRad)
    {
        IsSlowedByWeb = _boss.IsPointInStickyWeb(startPos);
        if (moveAxes.LengthSquared <= 0.0001f) return startPos;

        var dir = moveAxes.Normalized();
        rotationRad = MathF.Atan2(dir.Y, dir.X);
        var speed = stance.MoveSpeed * (IsSlowedByWeb ? WebSlowMultiplier : 1.0f);
        return CollisionResolver.ResolvePlayerMove(_bossMap, WorldDimension.OtherWorld, startPos, dir * speed * deltaTime);
    }

    public void Step(float deltaTime, bool interactHeld, Vector2 playerPos)
    {
        if (IsGameOver || IsEscaped) return;

        IsSlowedByWeb = _boss.IsPointInStickyWeb(playerPos);
        _boss.Update(deltaTime, _bossMap, playerPos);

        if (_boss.HasCaughtPlayer(playerPos))
        {
            IsGameOver = true;
            _escapeHoldTimer = 0f;
            return;
        }

        var doorPos = new Vector2(_bossMap.SmallDoor.X + 0.5f, _bossMap.SmallDoor.Y + 0.5f);
        var canEscape = interactHeld && (doorPos - playerPos).Length <= DoorInteractRange;
        _escapeHoldTimer = canEscape ? _escapeHoldTimer + deltaTime : 0f;
        if (_escapeHoldTimer >= EscapeHoldSeconds)
        {
            IsEscaped = true;
        }
    }

    public RenderSnapshot CreateSnapshot(
        Vector2 playerPos,
        float playerRotRad,
        string stanceName,
        int collectedEyes,
        string objectiveHint)
    {
        var tiles = _bossMap.Tiles.Select(t => new TileRenderState(
            t.X, t.Y, t.OtherWorldWalkable, t.RealWorldWalkable != t.OtherWorldWalkable)).ToList();

        var entities = new List<EntityRenderState>
        {
            new(1, EntityType.Player, playerPos, playerRotRad, IsSlowedByWeb ? "WebSlowed" : stanceName, WorldDimension.OtherWorld),
            new(2, EntityType.SmallDoor, new Vector2(_bossMap.SmallDoor.X + 0.5f, _bossMap.SmallDoor.Y + 0.5f), 0f, "EscapeDoor", WorldDimension.OtherWorld)
        };
        _boss.AppendEntities(entities);

        return new RenderSnapshot
        {
            ActiveWorld = WorldDimension.OtherWorld,
            CurrentPhase = StoryPhase.SpiderBossEscape,
            ActiveMood = WorldMood.SpiderWebWorld,
            DetectionPercent = 100f,
            SeeingStoneChargePercent = 100f,
            CollectedEyes = collectedEyes,
            IsGameOver = IsGameOver,
            IsGameWon = IsEscaped,
            IsSmallDoorLocked = false,
            BossState = _boss.CreateBossSnapshot(),
            ObjectiveHint = objectiveHint,
            Tiles = tiles,
            Entities = entities
        };
    }
}
