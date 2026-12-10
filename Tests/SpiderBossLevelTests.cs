using Coraline.AI;
using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class SpiderBossLevelTests
{
    private static LevelMap LoadSpiderLair()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", "level2_spider_lair.json");
        return MapLoader.LoadFromFile(path);
    }

    [Fact]
    public void SpiderLairMap_Loads24x12ArenaWithWalkableRouteToEscapeDoor()
    {
        var map = LoadSpiderLair();

        Assert.Equal("level2_spider_lair", map.LevelId);
        Assert.Equal(24, map.Width);
        Assert.Equal(12, map.Height);
        Assert.Equal(24 * 12, map.Tiles.Count);
        Assert.NotNull(map.GetStoryPoint("BossSpawn"));

        var start = new Vector2(map.PlayerSpawn.X + 0.5f, map.PlayerSpawn.Y + 0.5f);
        var door = new Vector2(map.SmallDoor.X + 0.5f, map.SmallDoor.Y + 0.5f);
        var path = AStarPathfinder.FindPath(map, start, door, WorldDimension.OtherWorld);

        Assert.NotEmpty(path);
    }

    [Fact]
    public void SpiderBeldam_StartsInStalk_AndMovesTowardCoraline()
    {
        var map = LoadSpiderLair();
        var bossSpawn = map.GetStoryPoint("BossSpawn")!;
        var boss = new SpiderBeldamBoss(400, new Vector2(bossSpawn.X + 0.5f, bossSpawn.Y + 0.5f), new GameEventBus());
        var playerPos = new Vector2(4.5f, 6.5f);
        var initialDist = (boss.Position - playerPos).Length;

        boss.Update(0.5f, map, playerPos);

        Assert.Equal(SpiderBossState.Stalk, boss.State);
        Assert.True((boss.Position - playerPos).Length < initialDist);
    }

    [Fact]
    public void SpiderBeldam_WebShot_PublishesEventAndSpawnsStickyWebZone()
    {
        var map = LoadSpiderLair();
        var bus = new GameEventBus();
        BossAttackEvent? shotEvt = null;
        bus.Subscribe<BossAttackEvent>(e => { if (e.Attack == BossAttackKind.WebShot) shotEvt = e; });

        var boss = new SpiderBeldamBoss(400, new Vector2(12.5f, 6.5f), bus);
        var playerPos = new Vector2(9.5f, 6.5f);

        // Advance until WebShot fires (~1.8s)
        for (var i = 0; i < 20; i++) boss.Update(0.1f, map, playerPos);

        Assert.NotNull(shotEvt);
        Assert.True(boss.Projectiles.Count > 0 || boss.WebZones.Count > 0);

        // Advance until projectile lands and creates sticky web zone
        for (var i = 0; i < 10; i++) boss.Update(0.1f, map, playerPos);

        Assert.NotEmpty(boss.WebZones);
        Assert.True(boss.IsPointInStickyWeb(playerPos));
    }

    [Fact]
    public void SpiderBeldam_SecondAttack_TelegraphsAndExecutesSpiderLungeThenRecovers()
    {
        var map = LoadSpiderLair();
        var bus = new GameEventBus();
        BossAttackEvent? lungeEvt = null;
        bus.Subscribe<BossAttackEvent>(e => { if (e.Attack == BossAttackKind.SpiderLunge) lungeEvt = e; });

        var boss = new SpiderBeldamBoss(400, new Vector2(12.5f, 6.5f), bus);
        var playerPos = new Vector2(6.5f, 6.5f);

        var sawTelegraph = false;
        var sawRecover = false;
        for (var i = 0; i < 80; i++)
        {
            boss.Update(0.1f, map, playerPos);
            if (boss.State == SpiderBossState.LungeTelegraph)
            {
                sawTelegraph = true;
                var snap = boss.CreateBossSnapshot();
                Assert.Equal(BossAttackKind.SpiderLunge, snap.ActiveAttack);
                Assert.True((snap.TelegraphEnd - snap.TelegraphStart).Length > 0.5f);
            }
            if (boss.State == SpiderBossState.Recover) sawRecover = true;
        }

        Assert.True(sawTelegraph, "Boss should enter LungeTelegraph before lunging.");
        Assert.NotNull(lungeEvt);
        Assert.True(sawRecover, "Boss should enter Recover after completing a lunge.");
    }

    [Fact]
    public void SpiderBeldam_StickyWebExpiresAfterDuration()
    {
        var map = LoadSpiderLair();
        var boss = new SpiderBeldamBoss(400, new Vector2(12.5f, 6.5f), new GameEventBus());
        var targetPos = new Vector2(10.5f, 6.5f);

        // Trigger web shot and let it land
        for (var i = 0; i < 25; i++) boss.Update(0.1f, map, targetPos);
        Assert.True(boss.IsPointInStickyWeb(targetPos));

        // Move player away and advance > 6s so original web expires
        var farPos = new Vector2(2.5f, 2.5f);
        for (var i = 0; i < 65; i++) boss.Update(0.1f, map, farPos);
        Assert.False(boss.IsPointInStickyWeb(targetPos));
    }

    [Fact]
    public void SpiderBeldam_HasCaughtPlayer_DetectsContactAndAllowsDodging()
    {
        var boss = new SpiderBeldamBoss(400, new Vector2(10.5f, 6.5f), new GameEventBus());

        Assert.True(boss.HasCaughtPlayer(new Vector2(10.8f, 6.5f)));
        Assert.False(boss.HasCaughtPlayer(new Vector2(12.0f, 6.5f)));

        var entities = new List<EntityRenderState>();
        boss.AppendEntities(entities);
        Assert.Contains(entities, e => e.Type == EntityType.SpiderBeldam);
    }

    [Fact]
    public void SpiderBeldam_LungeBlockedByObstacleOrTimeout_TransitionsCleanlyToRecover()
    {
        // Construct a tiny corridor where a pillar sits directly along a fast lunge path
        var map = LoadSpiderLair();
        var boss = new SpiderBeldamBoss(400, new Vector2(6.5f, 4.5f), new GameEventBus());
        var playerPos = new Vector2(10.5f, 4.5f); // Pillar is at (7, 4)

        var enteredLunge = false;
        var exitedToRecover = false;
        for (var i = 0; i < 60; i++)
        {
            boss.Update(0.15f, map, playerPos);
            if (boss.State == SpiderBossState.SpiderLunge) enteredLunge = true;
            if (enteredLunge && boss.State == SpiderBossState.Recover)
            {
                exitedToRecover = true;
                break;
            }
        }

        Assert.True(enteredLunge, "Boss should enter SpiderLunge.");
        Assert.True(exitedToRecover, "Blocked or timed-out SpiderLunge must exit to Recover without soft-locking.");
    }
}
