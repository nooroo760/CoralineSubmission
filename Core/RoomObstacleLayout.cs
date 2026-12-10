using OpenTK.Mathematics;

namespace Coraline.Core;

public readonly record struct ObstacleBox2D(
    string Name,
    float CenterX,
    float CenterZ,
    float HalfW,
    float HalfD,
    float RotationYRad = 0f)
{
    public float ComputeCirclePenetration(Vector2 pos, float radius)
    {
        var dx = pos.X - CenterX;
        var dz = pos.Y - CenterZ;

        if (MathF.Abs(RotationYRad) > 0.0001f)
        {
            var cos = MathF.Cos(RotationYRad);
            var sin = MathF.Sin(RotationYRad);
            var lx = dx * cos - dz * sin;
            var lz = dx * sin + dz * cos;
            dx = lx;
            dz = lz;
        }

        var absX = MathF.Abs(dx);
        var absZ = MathF.Abs(dz);
        if (absX <= HalfW && absZ <= HalfD)
        {
            return radius + MathF.Min(HalfW - absX, HalfD - absZ);
        }

        var clampedX = Math.Clamp(dx, -HalfW, HalfW);
        var clampedZ = Math.Clamp(dz, -HalfD, HalfD);
        var ox = dx - clampedX;
        var oz = dz - clampedZ;
        var distSq = ox * ox + oz * oz;
        return distSq < radius * radius ? radius - MathF.Sqrt(distSq) : 0f;
    }
}

public static class RoomObstacleLayout
{
    public static IReadOnlyList<ObstacleBox2D> Furniture { get; } = BuildFurnitureColliders();

    private static ObstacleBox2D[] BuildFurnitureColliders() =>
    [
        // Drawing Room (x < 8)
        new("Fireplace", 4.40f, 1.54f, 1.12f, 0.48f),
        new("Bookcase", 6.85f, 1.54f, 0.625f, 0.28f),
        new("CoffeeTable", 4.40f, 3.25f, 0.625f, 0.40f),
        new("Sofa", 4.40f, 4.76f, 1.14f, 0.45f),
        new("Armchair", 2.18f, 3.35f, 0.48f, 0.43f, 0.35f),
        new("FloorLamp", 1.55f, 9.30f, 0.21f, 0.21f),
        new("Piano", 5.72f, 9.80f, 0.82f, 0.86f),
        new("PianoBench", 4.35f, 9.80f, 0.275f, 0.55f),
        new("WritingDesk", 2.35f, 11.40f, 0.675f, 0.39f),
        new("DeskChair", 2.35f, 10.55f, 0.275f, 0.275f),
        new("GrandfatherClock", 1.85f, 13.45f, 0.42f, 0.40f),
        new("DrawingRoomPlant", 7.15f, 13.45f, 0.26f, 0.26f),

        // Kitchen (8 <= x < 16)
        new("KitchenCounter", 11.40f, 1.52f, 1.64f, 0.44f),
        new("KitchenStove", 13.80f, 1.52f, 0.625f, 0.44f),
        new("Icebox", 15.15f, 2.75f, 0.46f, 0.52f),
        new("DiningTable", 12.20f, 8.00f, 1.05f, 0.675f),
        new("DiningChairWest", 10.80f, 8.00f, 0.29f, 0.24f),
        new("DiningChairEast", 13.60f, 8.00f, 0.29f, 0.24f),
        new("DiningChairNorth", 12.20f, 7.00f, 0.24f, 0.29f),
        new("DiningChairSouth", 12.20f, 9.00f, 0.24f, 0.29f),
        new("PantryCupboard", 9.80f, 13.40f, 0.62f, 0.375f),
        new("BakersRack", 12.30f, 13.40f, 0.85f, 0.36f),
        new("WineBarrelLarge", 14.70f, 13.30f, 0.34f, 0.34f),
        new("WineBarrelSmall", 15.45f, 13.55f, 0.27f, 0.27f),

        // Bedroom (x >= 16)
        new("VanityDresser", 18.20f, 1.55f, 0.675f, 0.325f),
        new("VanityStool", 18.20f, 2.25f, 0.225f, 0.225f),
        new("Wardrobe", 21.10f, 1.55f, 0.67f, 0.40f),
        new("TeaTable", 19.30f, 6.20f, 0.475f, 0.475f),
        new("ReadingChair", 17.92f, 7.52f, 0.30f, 0.30f, 0.75f),
        new("Dollhouse", 21.90f, 7.40f, 0.45f, 0.575f),
        new("BedroomPlant", 22.15f, 10.40f, 0.26f, 0.26f),
        new("ToyChest", 17.65f, 10.95f, 0.36f, 0.52f),
        new("CanopyBed", 19.64f, 13.15f, 1.13f, 0.77f),
        new("Nightstand", 17.95f, 13.45f, 0.31f, 0.31f)
    ];
}
