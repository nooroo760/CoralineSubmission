using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public static class ExteriorSurroundingsLayout
{
    public static Vector4 GetTerrainGroundColor(WorldMood mood) => mood switch
    {
        WorldMood.OtherCozy => new(0.08f, 0.30f, 0.22f, 1.0f),
        WorldMood.OtherNightmare => new(0.06f, 0.06f, 0.13f, 1.0f),
        WorldMood.SpiderWebWorld => new(0.05f, 0.02f, 0.08f, 1.0f),
        _ => new(0.16f, 0.17f, 0.15f, 1.0f)
    };

    public static IReadOnlyList<PropPart> BuildSurroundings(WorldMood mood, bool hasGarden, bool isSpiderArena)
    {
        var list = new List<PropPart>(120);
        if (isSpiderArena)
        {
            BuildSpiderChasmSurroundings(list);
            return list;
        }

        var maxZ = hasGarden ? 22f : 16f;
        AddFrontPorchAndDriveway(list, mood);
        AddOldWellLandmark(list, new(-5.4f, 12.8f), mood);
        AddPerimeterYardFence(list, mood, maxZ);
        AddSurroundingTreesAndRocks(list, mood, maxZ);
        return list;
    }

    private static void AddFrontPorchAndDriveway(List<PropPart> list, WorldMood mood)
    {
        var stone = MoodPalette.Select(mood, new(0.28f, 0.28f, 0.29f, 1f), new(0.48f, 0.42f, 0.34f, 1f), new(0.16f, 0.15f, 0.26f, 1f));
        var wood = MoodPalette.Select(mood, new(0.27f, 0.22f, 0.20f, 1f), new(0.52f, 0.32f, 0.22f, 1f), new(0.15f, 0.11f, 0.22f, 1f));
        var lampGlow = MoodPalette.Select(mood, new(0.62f, 0.58f, 0.44f, 1f), new(1.00f, 0.86f, 0.36f, 1f), new(0.32f, 0.90f, 0.86f, 1f));

        // West veranda porch deck + stairs + overhanging eaves outside Drawing Room (X < 0)
        list.Add(new(new(-1.15f, 0.10f, 7.5f), new(2.2f, 0.20f, 6.2f), 0f, PropShape.Cube, wood, false));
        list.Add(new(new(-2.45f, 0.05f, 7.5f), new(0.65f, 0.10f, 2.4f), 0f, PropShape.Cube, stone, false));
        for (var i = 0; i < 6; i++)
            list.Add(new(new(-3.2f - i * 1.45f, 0.02f, 7.5f + MathF.Sin(i * 0.45f) * 0.55f), new(1.25f, 0.04f, 1.55f), 0.08f * i, PropShape.Cube, stone, false));

        // Porch pillars & glowing streetlamp posts flanking the west entry path
        foreach (var pz in new[] { 5.2f, 9.8f })
        {
            list.Add(new(new(-1.95f, 0.85f, pz), new(0.16f, 1.40f, 0.16f), 0f, PropShape.Cube, wood, false));
            list.Add(new(new(-1.95f, 1.58f, pz), new(0.24f, 0.22f, 0.24f), 0f, PropShape.Cube, lampGlow, false));
        }

        // Curved front-yard footpath lanterns leading toward the Old Well
        foreach (var lp in new Vector2[] { new(-5.2f, 5.8f), new(-8.4f, 7.9f), new(-4.0f, 11.4f) })
        {
            list.Add(new(new(lp.X, 0.55f, lp.Y), new(0.14f, 1.10f, 0.14f), 0f, PropShape.Cylinder, stone, false));
            list.Add(new(new(lp.X, 1.16f, lp.Y), new(0.28f, 0.26f, 0.28f), 0f, PropShape.Cylinder, lampGlow, false));
        }
    }

    private static void AddOldWellLandmark(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var stone = MoodPalette.Select(mood, new(0.32f, 0.32f, 0.31f, 1f), new(0.46f, 0.43f, 0.38f, 1f), new(0.18f, 0.17f, 0.28f, 1f));
        var roof = MoodPalette.Select(mood, new(0.24f, 0.20f, 0.19f, 1f), new(0.46f, 0.22f, 0.18f, 1f), new(0.14f, 0.10f, 0.22f, 1f));
        list.Add(new(new(pos.X, 0.28f, pos.Y), new(1.45f, 0.56f, 1.45f), 0f, PropShape.Cylinder, stone));
        list.Add(new(new(pos.X, 0.58f, pos.Y), new(1.05f, 0.06f, 1.05f), 0f, PropShape.Cylinder, new(0.04f, 0.05f, 0.08f, 1f), false));
        list.Add(new(new(pos.X - 0.55f, 0.92f, pos.Y), new(0.12f, 1.10f, 0.12f), 0f, PropShape.Cube, roof, false));
        list.Add(new(new(pos.X + 0.55f, 0.92f, pos.Y), new(0.12f, 1.10f, 0.12f), 0f, PropShape.Cube, roof, false));
        list.Add(new(new(pos.X, 1.52f, pos.Y), new(1.55f, 0.28f, 1.35f), 0f, PropShape.Cube, roof, false));
    }

    private static void AddPerimeterYardFence(List<PropPart> list, WorldMood mood, float maxZ)
    {
        var rail = MoodPalette.Select(mood, new(0.25f, 0.23f, 0.22f, 1f), new(0.56f, 0.44f, 0.32f, 1f), new(0.15f, 0.12f, 0.23f, 1f));
        for (var z = -4.5f; z <= maxZ + 2.5f; z += 3.5f)
        {
            if (MathF.Abs(z - 7.5f) < 1.8f) continue; // Front gate opening
            list.Add(new(new(-10.2f, 0.42f, z), new(0.16f, 0.84f, 0.16f), 0f, PropShape.Cube, rail, false));
            list.Add(new(new(-10.2f, 0.54f, z + 1.5f), new(0.08f, 0.08f, 3.3f), 0f, PropShape.Cube, rail, false));
        }
        for (var x = -9.0f; x <= 26.0f; x += 4.0f)
        {
            list.Add(new(new(x, 0.42f, -5.2f), new(0.16f, 0.84f, 0.16f), 0f, PropShape.Cube, rail, false));
            list.Add(new(new(x + 1.8f, 0.54f, -5.2f), new(3.8f, 0.08f, 0.08f), 0f, PropShape.Cube, rail, false));
        }
    }

    private static void AddSurroundingTreesAndRocks(List<PropPart> list, WorldMood mood, float maxZ)
    {
        var trunk = MoodPalette.Select(mood, new(0.23f, 0.20f, 0.18f, 1f), new(0.38f, 0.24f, 0.15f, 1f), new(0.13f, 0.09f, 0.18f, 1f));
        var canopy = MoodPalette.Select(mood, new(0.21f, 0.25f, 0.21f, 1f), new(0.12f, 0.56f, 0.38f, 1f), new(0.14f, 0.11f, 0.26f, 1f));
        var accent = MoodPalette.Select(mood, new(0.27f, 0.28f, 0.26f, 1f), new(0.94f, 0.44f, 0.70f, 1f), new(0.56f, 0.16f, 0.36f, 1f));
        var rock = MoodPalette.Select(mood, new(0.28f, 0.28f, 0.29f, 1f), new(0.42f, 0.44f, 0.46f, 1f), new(0.16f, 0.15f, 0.24f, 1f));

        Vector2[] trees =
        [
            new(-4.5f, 2.2f), new(-8.2f, 3.6f), new(-8.8f, 11.2f), new(-7.6f, 16.2f), new(-4.2f, 18.6f),
            new(-3.2f, -3.4f), new(3.5f, -3.8f), new(10.5f, -4.0f), new(17.5f, -3.6f), new(23.2f, -3.2f),
            new(26.8f, 2.5f), new(27.2f, 9.5f), new(26.5f, maxZ - 2.0f), new(6.0f, maxZ + 3.2f), new(19.0f, maxZ + 3.0f)
        ];

        for (var i = 0; i < trees.Length; i++)
        {
            var p = trees[i];
            var h = 1.65f + (i % 3) * 0.45f;
            list.Add(new(new(p.X, h * 0.5f, p.Y), new(0.36f, h, 0.36f), 0f, PropShape.Cylinder, trunk, false));
            list.Add(new(new(p.X, h + 0.38f, p.Y), new(1.85f, 1.05f, 1.85f), 0f, PropShape.Cylinder, canopy, false));
            list.Add(new(new(p.X, h + 1.05f, p.Y), new(1.18f, 0.78f, 1.18f), 0f, PropShape.Cylinder, i % 2 == 0 ? canopy : accent, false));
        }

        Vector2[] rocks = [new(-3.2f, 15.0f), new(-6.8f, 14.5f), new(1.2f, -2.2f), new(14.0f, -2.5f), new(25.8f, 5.8f)];
        foreach (var r in rocks)
            list.Add(new(new(r.X, 0.24f, r.Y), new(0.95f, 0.48f, 0.78f), r.X * 0.4f, PropShape.Cylinder, rock, false));
    }

    private static void BuildSpiderChasmSurroundings(List<PropPart> list)
    {
        var crag = new Vector4(0.11f, 0.06f, 0.16f, 1f);
        var silk = new Vector4(0.76f, 0.78f, 0.92f, 0.65f);
        Vector2[] spires = [new(-3.2f, 2.0f), new(-3.5f, 9.5f), new(8.0f, -3.0f), new(16.5f, -3.0f), new(27.0f, 3.0f), new(27.0f, 9.5f), new(10.0f, 15.0f)];
        foreach (var s in spires)
        {
            list.Add(new(new(s.X, 1.1f, s.Y), new(1.2f, 2.2f, 1.2f), 0.3f, PropShape.Cube, crag, false));
            list.Add(new(new(s.X, 1.6f, s.Y), new(0.06f, 0.05f, 4.2f), 0.65f, PropShape.Cube, silk, false));
        }
    }
}
