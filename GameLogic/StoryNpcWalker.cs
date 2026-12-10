using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public sealed class WalkingNpcState
{
    public int Id { get; init; }
    public EntityType Type { get; init; }
    public WorldDimension Dimension { get; init; }
    public Vector2 Position { get; set; }
    public float RotationRad { get; set; }
    public IReadOnlyList<Vector2> Waypoints { get; init; } = [];
    public int WaypointIndex { get; set; }
    public float PauseTimer { get; set; }
}

public sealed class StoryNpcWalker
{
    public const float WalkSpeed = 1.18f;
    public const float BedInteractRadius = 2.45f;
    public static readonly Vector2 CanopyBedCenter = new(19.64f, 13.15f);

    private readonly LevelMap _map;
    private readonly List<WalkingNpcState> _npcs = [];

    public IReadOnlyList<WalkingNpcState> Npcs => _npcs;

    public StoryNpcWalker(LevelMap map)
    {
        _map = map;
        foreach (var spawn in map.NpcSpawns)
        {
            var start = new Vector2(spawn.X + 0.5f, spawn.Y + 0.5f);
            var route = BuildRouteFor(map, spawn, start);
            _npcs.Add(new WalkingNpcState
            {
                Id = spawn.Id,
                Type = spawn.Type,
                Dimension = spawn.Dimension,
                Position = start,
                Waypoints = route,
                WaypointIndex = route.Count > 1 ? 1 : 0
            });
        }
    }

    public static bool IsNearBed(LevelMap map, Vector2 playerPos)
    {
        var bedPoint = map.GetStoryPoint("Bed");
        if (bedPoint is not null && (new Vector2(bedPoint.X + 0.5f, bedPoint.Y + 0.5f) - playerPos).Length <= BedInteractRadius)
            return true;

        return map.Width >= 22 && map.Height >= 15 && (CanopyBedCenter - playerPos).Length <= BedInteractRadius;
    }

    public WalkingNpcState? TryFindInteractableNpc(WorldDimension activeWorld, Vector2 playerPos, float range) =>
        _npcs.FirstOrDefault(n => n.Dimension == activeWorld && (n.Position - playerPos).Length <= range);

    public void Step(float deltaTime, WorldDimension activeWorld, Vector2 playerPos, bool isTalking, float talkRange)
    {
        foreach (var npc in _npcs.Where(n => n.Dimension == activeWorld))
        {
            if (isTalking && (npc.Position - playerPos).Length <= talkRange + 0.35f)
            {
                var toPlayer = playerPos - npc.Position;
                if (toPlayer.LengthSquared > 0.0001f) npc.RotationRad = MathF.Atan2(toPlayer.Y, toPlayer.X);
                continue;
            }

            if (npc.Waypoints.Count < 2) continue;
            if (npc.PauseTimer > 0f) { npc.PauseTimer -= deltaTime; continue; }

            var target = npc.Waypoints[npc.WaypointIndex];
            var delta = target - npc.Position;
            var dist = delta.Length;
            if (dist < 0.22f)
            {
                npc.WaypointIndex = (npc.WaypointIndex + 1) % npc.Waypoints.Count;
                npc.PauseTimer = 0.75f;
                continue;
            }

            var dir = delta / dist;
            npc.RotationRad = MathF.Atan2(dir.Y, dir.X);
            var step = dir * MathF.Min(dist, WalkSpeed * deltaTime);
            if (step.LengthSquared <= 0.00000001f) continue;
            var moved = CollisionResolver.ResolvePlayerMove(_map, activeWorld, npc.Position, step);
            if ((moved - npc.Position).LengthSquared < step.LengthSquared * 0.01f)
            {
                npc.WaypointIndex = (npc.WaypointIndex + 1) % npc.Waypoints.Count;
                npc.PauseTimer = 0.45f;
            }
            else
            {
                npc.Position = moved;
            }
        }
    }

    public void AppendEntities(List<EntityRenderState> entities, WorldDimension activeWorld)
    {
        var tag = activeWorld == WorldDimension.RealWorld ? "Busy" : "Cozy";
        foreach (var npc in _npcs.Where(n => n.Dimension == activeWorld))
            entities.Add(new EntityRenderState(npc.Id, npc.Type, npc.Position, npc.RotationRad, tag, activeWorld));
    }

    private static List<Vector2> BuildRouteFor(LevelMap map, NpcSpawnPlacement spawn, Vector2 start)
    {
        Vector2[] candidates = spawn.Type switch
        {
            EntityType.RealDad => [start, new(6.4f, 6.5f), new(6.4f, 8.1f), new(3.5f, 8.1f), new(3.5f, 6.5f)],
            EntityType.RealMom => [start, new(13.8f, 4.2f), new(14.3f, 6.4f), new(14.3f, 10.6f), new(10.2f, 10.6f), new(9.9f, 6.4f)],
            EntityType.OtherMom => [start, new(13.9f, 5.4f), new(14.3f, 10.5f), new(10.2f, 10.5f), new(9.9f, 6.8f)],
            EntityType.OtherDad => [start, new(17.5f, 17.5f), new(17.5f, 19.5f), new(7.5f, 19.5f), new(7.5f, 17.5f)],
            _ => [start]
        };

        var valid = candidates.Where(p => map.IsWalkable((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), spawn.Dimension)).ToList();
        return valid.Count >= 2 ? valid : [start, start + new Vector2(1f, 0f)];
    }
}
