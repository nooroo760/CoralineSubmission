using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public static class GardenPropsLayout
{
    public static IReadOnlyList<PropPart> BuildGardenProps(WorldMood mood)
    {
        var list = new List<PropPart>(180);

        AddGateTrellisPillar(list, new(10.7f, 15.65f), mood, 1f);
        AddGateTrellisPillar(list, new(14.3f, 15.65f), mood, -1f);
        AddGardenLantern(list, new(10.2f, 17.0f), mood);
        AddGardenLantern(list, new(14.8f, 17.0f), mood);
        AddGardenLantern(list, new(10.4f, 19.8f), mood);
        AddGardenLantern(list, new(14.6f, 19.8f), mood);
        AddFountainFeature(list, new(12.5f, 20.15f), mood);

        AddGardenBench(list, new(9.6f, 16.25f), mood);
        AddGardenBench(list, new(15.4f, 16.25f), mood);

        foreach (var fx in new[] { 2.5f, 4.5f, 6.5f, 8.5f, 16.5f, 18.5f, 20.5f, 22.2f })
            AddFenceSection(list, new(fx, 15.62f), mood);

        if (mood == WorldMood.RealBoring)
        {
            // Dead stump & grey rocks where the magical .glb garden blooms in the Other World
            list.Add(new(new(4.6f, 0.22f, 18.4f), new(0.86f, 0.44f, 0.86f), 0f, PropShape.Cylinder, new(0.28f, 0.22f, 0.17f, 1f)));
            list.Add(new(new(5.35f, 0.16f, 18.75f), new(0.62f, 0.32f, 0.54f), 0.4f, PropShape.Cylinder, new(0.32f, 0.31f, 0.30f, 1f)));
            list.Add(new(new(3.85f, 0.14f, 18.10f), new(0.50f, 0.28f, 0.48f), -0.3f, PropShape.Cylinder, new(0.30f, 0.29f, 0.28f, 1f)));
        }
        else if (mood == WorldMood.OtherCozy)
        {
            // Glowing fairy orbs lining the central garden walkway
            foreach (var orb in new Vector2[] { new(10.8f, 17.4f), new(14.2f, 17.4f), new(8.6f, 17.8f), new(16.4f, 17.8f), new(8.6f, 19.2f), new(16.4f, 19.2f) })
                list.Add(new(new(orb.X, 0.20f, orb.Y), new(0.28f, 0.28f, 0.28f), 0f, PropShape.Cylinder, new(1.00f, 0.88f, 0.32f, 1f)));
        }

        Vector2[] treeSpots = [new(2.2f, 16.5f), new(21.8f, 16.5f), new(2.3f, 20.0f), new(21.7f, 20.0f), new(18.8f, 18.4f)];
        foreach (var spot in treeSpots)
            AddGardenTree(list, spot, mood);

        Vector2[] beds = [new(5.2f, 16.45f), new(7.8f, 16.45f), new(17.2f, 16.45f), new(19.8f, 16.45f), new(7.6f, 20.1f), new(17.4f, 20.1f), new(19.9f, 20.0f)];
        foreach (var bed in beds)
            AddRaisedFlowerBed(list, bed, mood);

        return list;
    }

    public static IReadOnlyList<PropPart> BuildMoodFeastProps(WorldMood mood)
    {
        if (mood != WorldMood.OtherCozy) return [];
        var gold = new Vector4(0.98f, 0.80f, 0.24f, 1f);
        var flame = new Vector4(1.00f, 0.62f, 0.18f, 1f);
        var cakeFrost = new Vector4(0.96f, 0.72f, 0.84f, 1f);
        var roast = new Vector4(0.68f, 0.30f, 0.14f, 1f);
        return
        [
            new(new(12.2f, 0.82f, 8.0f), new(0.68f, 0.06f, 0.44f), 0f, PropShape.Cylinder, gold),
            new(new(12.2f, 0.94f, 8.0f), new(0.46f, 0.18f, 0.46f), 0f, PropShape.Cylinder, cakeFrost),
            new(new(12.2f, 1.10f, 8.0f), new(0.28f, 0.14f, 0.28f), 0f, PropShape.Cylinder, gold),
            new(new(12.2f, 1.24f, 8.0f), new(0.08f, 0.14f, 0.08f), 0f, PropShape.Cylinder, flame),
            new(new(11.55f, 0.82f, 7.65f), new(0.38f, 0.16f, 0.28f), 0f, PropShape.Cube, roast),
            new(new(12.85f, 0.82f, 8.35f), new(0.38f, 0.16f, 0.28f), 0f, PropShape.Cube, roast),
            new(new(11.55f, 0.96f, 8.35f), new(0.10f, 0.34f, 0.10f), 0f, PropShape.Cylinder, flame),
            new(new(12.85f, 0.96f, 7.65f), new(0.10f, 0.34f, 0.10f), 0f, PropShape.Cylinder, flame)
        ];
    }

    private static void AddGardenTree(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var bark = mood == WorldMood.RealBoring ? new Vector4(0.26f, 0.22f, 0.19f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.42f, 0.26f, 0.15f, 1f) : new Vector4(0.14f, 0.09f, 0.18f, 1f);
        list.Add(new(new(pos.X, 0.64f, pos.Y), new(0.34f, 1.28f, 0.34f), 0f, PropShape.Cylinder, bark));
        list.Add(new(new(pos.X - 0.30f, 1.22f, pos.Y), new(0.12f, 0.78f, 0.12f), 0.62f, PropShape.Cube, bark, false));
        list.Add(new(new(pos.X + 0.30f, 1.26f, pos.Y + 0.08f), new(0.12f, 0.78f, 0.12f), -0.58f, PropShape.Cube, bark, false));

        if (mood == WorldMood.OtherCozy)
        {
            list.Add(new(new(pos.X, 1.48f, pos.Y), new(1.72f, 0.68f, 1.72f), 0f, PropShape.Cylinder, new(0.14f, 0.72f, 0.38f, 1f)));
            list.Add(new(new(pos.X - 0.38f, 1.74f, pos.Y + 0.18f), new(1.24f, 0.56f, 1.24f), 0f, PropShape.Cylinder, new(0.98f, 0.42f, 0.74f, 1f)));
            list.Add(new(new(pos.X + 0.36f, 1.78f, pos.Y - 0.16f), new(1.16f, 0.54f, 1.16f), 0f, PropShape.Cylinder, new(0.24f, 0.96f, 0.88f, 1f)));
            list.Add(new(new(pos.X, 2.08f, pos.Y), new(0.88f, 0.44f, 0.88f), 0f, PropShape.Cylinder, new(1.00f, 0.84f, 0.24f, 1f)));
        }
        else if (mood == WorldMood.RealBoring)
        {
            // Completely bare dead winter twigs — zero green foliage!
            list.Add(new(new(pos.X - 0.52f, 1.54f, pos.Y + 0.12f), new(0.08f, 0.56f, 0.08f), 0.92f, PropShape.Cube, bark, false));
            list.Add(new(new(pos.X + 0.50f, 1.58f, pos.Y - 0.10f), new(0.08f, 0.54f, 0.08f), -0.88f, PropShape.Cube, bark, false));
        }
        else
        {
            list.Add(new(new(pos.X - 0.34f, 1.48f, pos.Y + 0.14f), new(0.12f, 0.86f, 0.12f), 0.75f, PropShape.Cube, new(0.74f, 0.16f, 0.38f, 1f), false));
            list.Add(new(new(pos.X + 0.34f, 1.52f, pos.Y - 0.14f), new(0.12f, 0.86f, 0.12f), -0.75f, PropShape.Cube, new(0.18f, 0.11f, 0.28f, 1f), false));
        }
    }

    private static void AddRaisedFlowerBed(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var border = mood == WorldMood.RealBoring ? new Vector4(0.28f, 0.24f, 0.20f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.58f, 0.38f, 0.22f, 1f) : new Vector4(0.18f, 0.14f, 0.24f, 1f);
        var soil = mood == WorldMood.RealBoring ? new Vector4(0.20f, 0.16f, 0.13f, 1f) : new Vector4(0.24f, 0.16f, 0.13f, 1f);
        list.Add(new(new(pos.X, 0.11f, pos.Y), new(1.72f, 0.22f, 0.94f), 0f, PropShape.Cube, border, false));
        list.Add(new(new(pos.X, 0.23f, pos.Y), new(1.54f, 0.06f, 0.78f), 0f, PropShape.Cube, soil, false));

        if (mood == WorldMood.OtherCozy)
        {
            Vector4[] blooms = [new(0.22f, 0.96f, 0.88f, 1f), new(0.98f, 0.34f, 0.68f, 1f), new(1.00f, 0.84f, 0.22f, 1f), new(0.68f, 0.44f, 1.00f, 1f), new(1.00f, 0.52f, 0.24f, 1f)];
            for (var i = 0; i < 5; i++)
            {
                var fx = pos.X - 0.56f + i * 0.28f;
                var fz = pos.Y + (i % 2 == 0 ? -0.16f : 0.16f);
                list.Add(new(new(fx, 0.36f, fz), new(0.38f, 0.26f, 0.38f), 0f, PropShape.Cylinder, new(0.14f, 0.74f, 0.40f, 1f)));
                list.Add(new(new(fx, 0.64f + (i % 2) * 0.10f, fz), new(0.28f, 0.42f, 0.28f), 0f, PropShape.Cylinder, blooms[i]));
            }
        }
        else if (mood == WorldMood.RealBoring)
        {
            list.Add(new(new(pos.X - 0.38f, 0.30f, pos.Y), new(0.42f, 0.14f, 0.38f), 0f, PropShape.Cylinder, new(0.30f, 0.26f, 0.20f, 1f)));
            list.Add(new(new(pos.X + 0.34f, 0.42f, pos.Y + 0.06f), new(0.07f, 0.44f, 0.07f), 0.32f, PropShape.Cube, new(0.29f, 0.23f, 0.18f, 1f), false));
            list.Add(new(new(pos.X - 0.04f, 0.38f, pos.Y - 0.08f), new(0.07f, 0.36f, 0.07f), -0.28f, PropShape.Cube, new(0.27f, 0.22f, 0.17f, 1f), false));
        }
        else
        {
            for (var i = -1; i <= 1; i++)
                list.Add(new(new(pos.X + i * 0.42f, 0.54f, pos.Y), new(0.12f, 0.84f, 0.12f), i * 0.38f, PropShape.Cube, i == 0 ? new(0.74f, 0.16f, 0.38f, 1f) : new(0.14f, 0.09f, 0.22f, 1f), false));
        }
    }

    private static void AddGateTrellisPillar(List<PropPart> list, Vector2 pos, WorldMood mood, float dir)
    {
        var wood = mood == WorldMood.RealBoring ? new Vector4(0.30f, 0.26f, 0.23f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.62f, 0.42f, 0.24f, 1f) : new Vector4(0.18f, 0.12f, 0.24f, 1f);
        var vine = mood == WorldMood.RealBoring ? new Vector4(0.28f, 0.24f, 0.19f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.98f, 0.44f, 0.74f, 1f) : new Vector4(0.68f, 0.16f, 0.36f, 1f);
        list.Add(new(new(pos.X, 0.78f, pos.Y), new(0.20f, 1.56f, 0.20f), 0f, PropShape.Cube, wood, false));
        list.Add(new(new(pos.X + dir * 0.26f, 1.52f, pos.Y), new(0.72f, 0.14f, 0.22f), dir * -0.18f, PropShape.Cube, wood, false));
        list.Add(new(new(pos.X, 1.18f, pos.Y + 0.04f), new(0.46f, 0.58f, 0.40f), 0f, PropShape.Cylinder, vine));
    }

    private static void AddGardenBench(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var wood = mood == WorldMood.RealBoring ? new Vector4(0.29f, 0.25f, 0.22f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.64f, 0.42f, 0.22f, 1f) : new Vector4(0.18f, 0.14f, 0.24f, 1f);
        list.Add(new(new(pos.X, 0.34f, pos.Y), new(1.18f, 0.10f, 0.42f), 0f, PropShape.Cube, wood, false));
        list.Add(new(new(pos.X, 0.60f, pos.Y - 0.16f), new(1.18f, 0.42f, 0.08f), 0f, PropShape.Cube, wood, false));
        list.Add(new(new(pos.X - 0.46f, 0.18f, pos.Y), new(0.12f, 0.34f, 0.38f), 0f, PropShape.Cube, wood, false));
        list.Add(new(new(pos.X + 0.46f, 0.18f, pos.Y), new(0.12f, 0.34f, 0.38f), 0f, PropShape.Cube, wood, false));
    }

    private static void AddFenceSection(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var post = mood == WorldMood.RealBoring ? new Vector4(0.28f, 0.24f, 0.21f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.62f, 0.46f, 0.28f, 1f) : new Vector4(0.17f, 0.13f, 0.23f, 1f);
        list.Add(new(new(pos.X, 0.38f, pos.Y), new(0.15f, 0.76f, 0.15f), 0f, PropShape.Cube, post, false));
        list.Add(new(new(pos.X + 0.85f, 0.48f, pos.Y), new(1.75f, 0.08f, 0.07f), 0f, PropShape.Cube, post, false));
    }

    private static void AddGardenLantern(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var post = mood == WorldMood.RealBoring ? new Vector4(0.22f, 0.21f, 0.20f, 1f) : new Vector4(0.20f, 0.16f, 0.26f, 1f);
        var bulb = mood switch
        {
            WorldMood.OtherCozy => new Vector4(1.00f, 0.88f, 0.30f, 1f),
            WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => new Vector4(0.28f, 0.92f, 0.88f, 1f),
            _ => new Vector4(0.28f, 0.28f, 0.29f, 1f)
        };
        list.Add(new(new(pos.X, 0.50f, pos.Y), new(0.14f, 1.00f, 0.14f), 0f, PropShape.Cylinder, post));
        list.Add(new(new(pos.X, 1.08f, pos.Y), new(0.30f, 0.28f, 0.30f), 0f, PropShape.Cylinder, bulb));
    }

    private static void AddFountainFeature(List<PropPart> list, Vector2 pos, WorldMood mood)
    {
        var stone = mood == WorldMood.RealBoring ? new Vector4(0.33f, 0.32f, 0.31f, 1f)
            : mood == WorldMood.OtherCozy ? new Vector4(0.76f, 0.70f, 0.62f, 1f) : new Vector4(0.28f, 0.24f, 0.38f, 1f);
        list.Add(new(new(pos.X, 0.18f, pos.Y), new(1.95f, 0.36f, 1.65f), 0f, PropShape.Cylinder, stone));
        list.Add(new(new(pos.X, 0.52f, pos.Y), new(0.42f, 0.54f, 0.42f), 0f, PropShape.Cylinder, stone));
        list.Add(new(new(pos.X, 0.82f, pos.Y), new(1.06f, 0.16f, 0.94f), 0f, PropShape.Cylinder, stone));
        if (mood == WorldMood.OtherCozy)
        {
            list.Add(new(new(pos.X, 0.38f, pos.Y), new(1.62f, 0.10f, 1.34f), 0f, PropShape.Cylinder, new(0.18f, 0.96f, 0.90f, 1f)));
            list.Add(new(new(pos.X, 0.92f, pos.Y), new(0.82f, 0.08f, 0.72f), 0f, PropShape.Cylinder, new(0.28f, 0.98f, 0.92f, 1f)));
            list.Add(new(new(pos.X, 1.24f, pos.Y), new(0.24f, 0.72f, 0.24f), 0f, PropShape.Cylinder, new(0.55f, 1.00f, 0.96f, 1f)));
        }
    }
}
