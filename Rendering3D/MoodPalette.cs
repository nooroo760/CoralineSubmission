using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct MoodLightSettings(
    Vector3 LightDirection,
    Vector4 ClearColor,
    Vector4 OutlineColor,
    float OtherWorldPostBlend
);

public static class MoodPalette
{
    public static WorldMood ResolveEffectiveMood(RenderSnapshot snapshot) =>
        snapshot.ActiveWorld == WorldDimension.OtherWorld && snapshot.ActiveMood == WorldMood.RealBoring
            ? WorldMood.OtherNightmare
            : snapshot.ActiveMood;

    public static Vector4 Select(WorldMood mood, Vector4 boring, Vector4 cozy, Vector4 nightmare) => mood switch
    {
        WorldMood.OtherCozy => cozy,
        WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => nightmare,
        _ => boring
    };

    public static MoodLightSettings GetLightSettings(WorldMood mood) => mood switch
    {
        WorldMood.OtherCozy => new(
            new Vector3(-0.46f, 0.84f, 0.42f),
            new Vector4(0.09f, 0.06f, 0.16f, 1.0f),
            new Vector4(0.08f, 0.05f, 0.10f, 1.0f),
            0.22f),
        WorldMood.OtherNightmare => new(
            new Vector3(-0.56f, 0.72f, 0.24f),
            new Vector4(0.04f, 0.04f, 0.09f, 1.0f),
            new Vector4(0.04f, 0.02f, 0.10f, 1.0f),
            1.0f),
        WorldMood.SpiderWebWorld => new(
            new Vector3(-0.62f, 0.66f, 0.20f),
            new Vector4(0.05f, 0.02f, 0.06f, 1.0f),
            new Vector4(0.06f, 0.02f, 0.07f, 1.0f),
            1.0f),
        _ => new(
            new Vector3(-0.34f, 0.90f, 0.30f),
            new Vector4(0.11f, 0.12f, 0.14f, 1.0f),
            new Vector4(0.10f, 0.10f, 0.11f, 1.0f),
            0.0f)
    };

    public static Vector4 GetFloorColor(TileRenderState tile, WorldMood mood)
    {
        if (tile.DiffersBetweenWorlds)
            return mood == WorldMood.OtherCozy ? new(0.28f, 0.84f, 0.74f, 1f) : new(0.24f, 0.78f, 0.82f, 1f);

        if (tile.Y >= 15) return GetGardenFloorColor(tile, mood);

        var checker = (tile.X + tile.Y) % 2 == 0;
        var plank = tile.Y % 2 == 0;
        if (tile.X < 8)
        {
            return mood switch
            {
                WorldMood.OtherCozy => plank ? new(0.42f, 0.26f, 0.18f, 1f) : new(0.36f, 0.22f, 0.15f, 1f),
                WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => plank ? new(0.14f, 0.12f, 0.26f, 1f) : new(0.10f, 0.09f, 0.20f, 1f),
                _ => plank ? new(0.26f, 0.25f, 0.24f, 1f) : new(0.22f, 0.21f, 0.21f, 1f)
            };
        }

        if (tile.X < 16)
        {
            return mood switch
            {
                WorldMood.OtherCozy => checker ? new(0.48f, 0.44f, 0.36f, 1f) : new(0.22f, 0.19f, 0.24f, 1f),
                WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => checker ? new(0.18f, 0.20f, 0.34f, 1f) : new(0.09f, 0.10f, 0.20f, 1f),
                _ => checker ? new(0.32f, 0.32f, 0.31f, 1f) : new(0.20f, 0.20f, 0.21f, 1f)
            };
        }

        if (tile.X is >= 18 and <= 21 && tile.Y is >= 4 and <= 11)
        {
            return mood switch
            {
                WorldMood.OtherCozy => new(0.56f, 0.18f, 0.26f, 1f),
                WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => new(0.26f, 0.14f, 0.34f, 1f),
                _ => new(0.31f, 0.26f, 0.27f, 1f)
            };
        }

        return mood switch
        {
            WorldMood.OtherCozy => checker ? new(0.30f, 0.22f, 0.20f, 1f) : new(0.25f, 0.18f, 0.18f, 1f),
            WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => checker ? new(0.13f, 0.14f, 0.25f, 1f) : new(0.10f, 0.12f, 0.21f, 1f),
            _ => checker ? new(0.23f, 0.22f, 0.22f, 1f) : new(0.20f, 0.19f, 0.20f, 1f)
        };
    }

    public static Vector4 GetWallColor(TileRenderState tile, WorldMood mood)
    {
        if (tile.DiffersBetweenWorlds) return new(0.62f, 0.24f, 0.38f, 1.0f);
        var isGardenWall = tile.Y >= 16;

        return mood switch
        {
            WorldMood.OtherCozy => isGardenWall ? new(0.10f, 0.56f, 0.30f, 1f) : new(0.52f, 0.38f, 0.32f, 1f),
            WorldMood.OtherNightmare => isGardenWall ? new(0.12f, 0.16f, 0.24f, 1f) : new(0.27f, 0.19f, 0.42f, 1f),
            WorldMood.SpiderWebWorld => isGardenWall ? new(0.14f, 0.08f, 0.20f, 1f) : new(0.22f, 0.14f, 0.28f, 1f),
            _ => isGardenWall ? new(0.28f, 0.24f, 0.19f, 1f) : new(0.37f, 0.36f, 0.35f, 1f)
        };
    }

    private static Vector4 GetGardenFloorColor(TileRenderState tile, WorldMood mood)
    {
        if (tile.Y == 15)
        {
            return mood switch
            {
                WorldMood.OtherCozy => new(0.72f, 0.60f, 0.42f, 1f),
                WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => new(0.19f, 0.17f, 0.28f, 1f),
                _ => new(0.33f, 0.31f, 0.29f, 1f)
            };
        }

        var isPath = (tile.X is 11 or 12 or 13 && tile.Y <= 19)
            || (tile.Y == 18 && tile.X is >= 7 and <= 17);
        var swirl = (tile.X + tile.Y) % 2 == 0;

        if (isPath)
        {
            return mood switch
            {
                WorldMood.OtherCozy => swirl ? new(0.78f, 0.66f, 0.44f, 1f) : new(0.68f, 0.56f, 0.38f, 1f),
                WorldMood.OtherNightmare or WorldMood.SpiderWebWorld => swirl ? new(0.22f, 0.20f, 0.30f, 1f) : new(0.17f, 0.15f, 0.24f, 1f),
                _ => swirl ? new(0.35f, 0.34f, 0.32f, 1f) : new(0.30f, 0.29f, 0.28f, 1f)
            };
        }

        var dx = tile.X - 12;
        var dy = tile.Y - 18;
        var isFloralRing = mood == WorldMood.OtherCozy && (dx * dx + dy * dy) is >= 3 and <= 8;
        if (isFloralRing)
            return swirl ? new(0.92f, 0.72f, 0.22f, 1f) : new(0.82f, 0.28f, 0.56f, 1f);

        return mood switch
        {
            WorldMood.OtherCozy => swirl ? new(0.10f, 0.62f, 0.38f, 1f) : new(0.08f, 0.52f, 0.34f, 1f),
            WorldMood.OtherNightmare => swirl ? new(0.08f, 0.19f, 0.22f, 1f) : new(0.06f, 0.15f, 0.18f, 1f),
            WorldMood.SpiderWebWorld => swirl ? new(0.12f, 0.07f, 0.16f, 1f) : new(0.08f, 0.05f, 0.12f, 1f),
            _ => swirl ? new(0.29f, 0.25f, 0.20f, 1f) : new(0.24f, 0.21f, 0.17f, 1f)
        };
    }
}
