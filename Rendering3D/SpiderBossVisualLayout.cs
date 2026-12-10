using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct SpiderBossPose(
    Vector3 Offset,
    float ScaleMultiplier,
    float LegSwingPhase,
    Vector4 Tint
);

public static class SpiderBossVisualLayout
{
    public static SpiderBossPose ComputeBossPose(EntityRenderState entity, BossSnapshot? bossState, float elapsedTime)
    {
        var tag = bossState is { IsActive: true } b ? b.StateTag : entity.StateTag;
        return tag switch
        {
            "SpiderLunge" => new SpiderBossPose(
                new Vector3(0f, 0.10f, 0f),
                1.14f,
                elapsedTime * 22.0f,
                new Vector4(1.00f, 0.34f, 0.56f, 1.0f)),
            "LungeTelegraph" => new SpiderBossPose(
                new Vector3(MathF.Sin(elapsedTime * 48f) * 0.05f, -0.04f, MathF.Cos(elapsedTime * 42f) * 0.05f),
                0.96f,
                elapsedTime * 8.0f,
                new Vector4(1.00f, 0.52f, 0.68f, 1.0f)),
            "WebShot" => new SpiderBossPose(
                new Vector3(0f, 0.07f, 0f),
                1.05f,
                elapsedTime * 16.0f,
                new Vector4(0.88f, 0.84f, 1.00f, 1.0f)),
            "Recover" => new SpiderBossPose(
                new Vector3(0f, 0.01f, 0f),
                0.95f,
                elapsedTime * 4.0f,
                new Vector4(0.68f, 0.60f, 0.82f, 1.0f)),
            _ => new SpiderBossPose(
                new Vector3(0f, MathF.Abs(MathF.Sin(elapsedTime * 11f)) * 0.06f, 0f),
                1.04f,
                elapsedTime * 14.0f,
                new Vector4(0.96f, 0.78f, 0.90f, 1.0f))
        };
    }

    public static IReadOnlyList<PropPart> BuildArachnidLegs(Vector3 center, float yawRad, float legSwingPhase)
    {
        var parts = new List<PropPart>(8);
        var needleColor = new Vector4(0.11f, 0.08f, 0.16f, 1.0f);
        var cos = MathF.Cos(yawRad);
        var sin = MathF.Sin(yawRad);

        for (var side = -1; side <= 1; side += 2)
        {
            for (var i = 0; i < 4; i++)
            {
                var localZ = (i - 1.5f) * 0.24f;
                var gait = MathF.Sin(legSwingPhase + side * MathF.PI + i * 1.15f) * 0.14f;
                var localX = side * 0.62f;
                var worldX = center.X + localX * cos - (localZ + gait) * sin;
                var worldZ = center.Z + localX * sin + (localZ + gait) * cos;
                var legYaw = yawRad + side * (0.35f + i * 0.18f) + gait;
                parts.Add(new PropPart(
                    new Vector3(worldX, center.Y + 0.36f + (i % 2) * 0.08f, worldZ),
                    new Vector3(0.82f, 0.06f, 0.06f),
                    legYaw,
                    PropShape.Cube,
                    needleColor,
                    CastOutline: false));
            }
        }

        return parts;
    }

    public static IReadOnlyList<PropPart> BuildArenaCobwebStrands(WorldMood mood)
    {
        var silk = mood == WorldMood.SpiderWebWorld
            ? new Vector4(0.86f, 0.88f, 0.98f, 0.85f)
            : new Vector4(0.75f, 0.78f, 0.90f, 0.70f);
        var pillarSilk = new Vector4(0.24f, 0.14f, 0.32f, 0.95f);

        var parts = new List<PropPart>();
        Vector2[] anchors = [new(1.5f, 1.5f), new(1.5f, 10.5f), new(11.5f, 3.5f), new(11.5f, 9.5f), new(22.5f, 1.5f), new(22.5f, 10.5f)];
        foreach (var a in anchors)
        {
            parts.Add(new(new(a.X, 0.82f, a.Y), new(0.18f, 1.64f, 0.18f), 0f, PropShape.Cylinder, pillarSilk));
            parts.Add(new(new(a.X, 1.45f, a.Y), new(1.55f, 0.03f, 0.04f), 0.78f, PropShape.Cube, silk, false));
            parts.Add(new(new(a.X, 1.45f, a.Y), new(1.55f, 0.03f, 0.04f), -0.78f, PropShape.Cube, silk, false));
        }

        for (var x = 4.5f; x <= 20.5f; x += 4.0f)
        {
            parts.Add(new(new(x, 1.52f, 6.0f), new(0.05f, 0.03f, 9.5f), 0.18f, PropShape.Cube, silk, false));
            parts.Add(new(new(x, 1.46f, 6.0f), new(0.04f, 0.03f, 9.5f), -0.18f, PropShape.Cube, silk, false));
        }

        return parts;
    }

    public static float[] BuildTelegraphStripVertices(BossSnapshot bossState, float elapsedTime)
    {
        if (!bossState.IsActive || bossState.ActiveAttack != BossAttackKind.SpiderLunge) return [];

        var delta = bossState.TelegraphEnd - bossState.TelegraphStart;
        var length = delta.Length;
        if (length <= 0.05f) return [];

        var dir = delta / length;
        var perp = new Vector2(-dir.Y, dir.X);
        var pulseHalfWidth = 0.22f + 0.06f * MathF.Sin(elapsedTime * 18.0f);
        var a = bossState.TelegraphStart - perp * pulseHalfWidth;
        var b = bossState.TelegraphStart + perp * pulseHalfWidth;
        var c = bossState.TelegraphEnd + perp * pulseHalfWidth;
        var d = bossState.TelegraphEnd - perp * pulseHalfWidth;

        const float y = 0.045f;
        return
        [
            a.X, y, a.Y, b.X, y, b.Y, c.X, y, c.Y,
            a.X, y, a.Y, c.X, y, c.Y, d.X, y, d.Y
        ];
    }

    public static float[] BuildVictoryRingVertices(Vector2 center, float elapsedTime, int segments = 24)
    {
        var phase = (elapsedTime * 1.4f) % 1.0f;
        var outer = 0.55f + phase * 1.65f;
        var inner = MathF.Max(0.25f, outer - 0.18f);
        return VisionConeMeshBuilder.BuildRingVertices(center, inner, outer, segments);
    }
}
