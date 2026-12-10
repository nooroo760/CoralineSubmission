using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public static class CollisionResolver
{
    public const float PlayerCollisionRadius = 0.24f;

    public static Vector2 ResolvePlayerMove(LevelMap map, WorldDimension world, Vector2 startPos, Vector2 step)
    {
        var startPen = ComputeMaxPenetration(map, world, startPos, PlayerCollisionRadius);
        var candidate = startPos + step;
        if (CanOccupy(map, world, candidate, startPen))
        {
            return candidate;
        }

        // Slide smoothly along the free axis (or clamp flush if touching straight-on)
        var preferX = MathF.Abs(step.X) >= MathF.Abs(step.Y);
        var tryX = new Vector2(startPos.X + step.X, startPos.Y);
        var tryY = new Vector2(startPos.X, startPos.Y + step.Y);
        var canX = step.X != 0f && CanOccupy(map, world, tryX, startPen);
        var canY = step.Y != 0f && CanOccupy(map, world, tryY, startPen);

        if (preferX)
        {
            if (canX) return tryX;
            if (canY) return tryY;
        }
        else
        {
            if (canY) return tryY;
            if (canX) return tryX;
        }

        return ClampFlushMove(map, world, startPos, step, startPen);
    }

    public static float ComputeMaxPenetration(LevelMap map, WorldDimension world, Vector2 pos, float radius)
    {
        var maxPen = ComputeWallTilePenetration(map, world, pos, radius);

        foreach (var obstacle in RoomObstacleLayout.Furniture)
        {
            var pen = obstacle.ComputeCirclePenetration(pos, radius);
            if (pen > maxPen) maxPen = pen;
        }

        return maxPen;
    }

    private static bool CanOccupy(LevelMap map, WorldDimension world, Vector2 candidate, float startPen)
    {
        if (!map.IsWalkable((int)MathF.Floor(candidate.X), (int)MathF.Floor(candidate.Y), world))
        {
            return false;
        }

        var pen = ComputeMaxPenetration(map, world, candidate, PlayerCollisionRadius);
        return pen <= 0.0001f || pen <= startPen + 0.0001f;
    }

    private static Vector2 ClampFlushMove(LevelMap map, WorldDimension world, Vector2 startPos, Vector2 step, float startPen)
    {
        var lo = 0f;
        var hi = 1f;
        for (var i = 0; i < 5; i++)
        {
            var mid = (lo + hi) * 0.5f;
            if (CanOccupy(map, world, startPos + step * mid, startPen)) lo = mid;
            else hi = mid;
        }

        return lo > 0.01f ? startPos + step * lo : startPos;
    }

    private static float ComputeWallTilePenetration(LevelMap map, WorldDimension world, Vector2 pos, float radius)
    {
        var minTx = (int)MathF.Floor(pos.X - radius);
        var maxTx = (int)MathF.Floor(pos.X + radius);
        var minTy = (int)MathF.Floor(pos.Y - radius);
        var maxTy = (int)MathF.Floor(pos.Y + radius);
        var maxPen = 0f;

        for (var ty = minTy; ty <= maxTy; ty++)
        {
            for (var tx = minTx; tx <= maxTx; tx++)
            {
                if (map.IsWalkable(tx, ty, world)) continue;

                var cx = Math.Clamp(pos.X, tx, tx + 1f);
                var cy = Math.Clamp(pos.Y, ty, ty + 1f);
                var dx = pos.X - cx;
                var dy = pos.Y - cy;
                var pen = dx == 0f && dy == 0f
                    ? radius + 0.5f
                    : (dx * dx + dy * dy < radius * radius ? radius - MathF.Sqrt(dx * dx + dy * dy) : 0f);
                if (pen > maxPen) maxPen = pen;
            }
        }

        return maxPen;
    }
}
