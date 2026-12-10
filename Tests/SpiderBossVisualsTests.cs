using Coraline.Core;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;

namespace Coraline.Tests;

public sealed class SpiderBossVisualsTests
{
    [Fact]
    public void ComputeBossPose_ReflectsLungeTelegraphAndStalkStates()
    {
        var boss = new EntityRenderState(400, EntityType.SpiderBeldam, new(12.5f, 6.5f), 0f, "Stalk", WorldDimension.OtherWorld);
        var lunge = SpiderBossVisualLayout.ComputeBossPose(
            boss, new BossSnapshot(true, "SpiderLunge", BossAttackKind.SpiderLunge, new(12.5f, 6.5f), new(6.5f, 6.5f)), 1.0f);
        var telegraph = SpiderBossVisualLayout.ComputeBossPose(
            boss, new BossSnapshot(true, "LungeTelegraph", BossAttackKind.SpiderLunge, new(12.5f, 6.5f), new(6.5f, 6.5f)), 0.5f);
        var stalk = SpiderBossVisualLayout.ComputeBossPose(
            boss, new BossSnapshot(true, "Stalk", BossAttackKind.None, Vector2.Zero, Vector2.Zero), 0.7f);

        Assert.True(lunge.ScaleMultiplier > 1.05f);
        Assert.True(lunge.Tint.X > lunge.Tint.Y);
        Assert.True(telegraph.ScaleMultiplier < 1.0f);
        Assert.NotEqual(0f, stalk.LegSwingPhase);
    }

    [Fact]
    public void BuildArachnidLegs_GeneratesEightAnimatedSpiderLegs()
    {
        var legsA = SpiderBossVisualLayout.BuildArachnidLegs(new(12.5f, 0.02f, 6.5f), 0.2f, 0.0f);
        var legsB = SpiderBossVisualLayout.BuildArachnidLegs(new(12.5f, 0.02f, 6.5f), 0.2f, 1.5f);

        Assert.Equal(8, legsA.Count);
        Assert.All(legsA, leg => Assert.False(leg.CastOutline));
        Assert.NotEqual(legsA[0].Position, legsB[0].Position);
    }

    [Fact]
    public void BuildTelegraphStripVertices_DrawsOnlyWhenSpiderLungeIsActive()
    {
        var inactive = new BossSnapshot(false, "Stalk", BossAttackKind.None, new(1f, 1f), new(5f, 1f));
        var webShot = new BossSnapshot(true, "WebShot", BossAttackKind.WebShot, new(1f, 1f), new(5f, 1f));
        var lunge = new BossSnapshot(true, "LungeTelegraph", BossAttackKind.SpiderLunge, new(12.5f, 6.5f), new(6.5f, 6.5f));

        Assert.Empty(SpiderBossVisualLayout.BuildTelegraphStripVertices(inactive, 0.4f));
        Assert.Empty(SpiderBossVisualLayout.BuildTelegraphStripVertices(webShot, 0.4f));

        var verts = SpiderBossVisualLayout.BuildTelegraphStripVertices(lunge, 0.4f);
        Assert.Equal(18, verts.Length);
        Assert.Equal(0, verts.Length % 3);
    }

    [Fact]
    public void GatherAllProps_InSpiderWebWorld_RendersCobwebArenaAndDynamicWebZones()
    {
        var snapshot = new RenderSnapshot
        {
            ActiveWorld = WorldDimension.OtherWorld,
            CurrentPhase = StoryPhase.SpiderBossEscape,
            ActiveMood = WorldMood.SpiderWebWorld,
            CollectedEyes = 3,
            Entities =
            [
                new(2, EntityType.SmallDoor, new(21.5f, 6.5f), 0f, "EscapeDoor", WorldDimension.OtherWorld),
                new(501, EntityType.WebZone, new(9.5f, 6.5f), 0f, "Sticky", WorldDimension.OtherWorld)
            ]
        };

        var parts = PrimitivePropsRenderer.GatherAllProps(snapshot, WorldMood.SpiderWebWorld);
        var cobwebCount = SpiderBossVisualLayout.BuildArenaCobwebStrands(WorldMood.SpiderWebWorld).Count;
        var expectedTotal = cobwebCount + 5 + 6; // Arena cobwebs + SmallDoor arch + 1 dynamic WebZone trap

        Assert.Equal(expectedTotal, parts.Count);
        Assert.Contains(parts, p => MathF.Abs(p.Position.X - 9.5f) < 0.1f && MathF.Abs(p.Position.Z - 6.5f) < 0.1f);
    }

    [Fact]
    public void BuildVictoryRingVertices_AndModelFallback_AreValid()
    {
        var ring = SpiderBossVisualLayout.BuildVictoryRingVertices(new(21.5f, 6.5f), 0.35f);
        Assert.NotEmpty(ring);
        Assert.Equal(0, ring.Length % 9);

        var spiderEntity = new EntityRenderState(400, EntityType.SpiderBeldam, Vector2.Zero, 0f, "Stalk", WorldDimension.OtherWorld);
        var resolved = ModelLibrary.ResolveModelFile(spiderEntity, WorldMood.SpiderWebWorld);
        Assert.True(resolved is "spider_beldam.glb" or StoryModelManifest.OtherMomMonster);
    }
}
