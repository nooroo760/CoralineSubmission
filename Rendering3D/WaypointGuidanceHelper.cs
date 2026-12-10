using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct WaypointBeacon(Vector2 Position, Vector4 Color, float BaseRadius);

public static class WaypointGuidanceHelper
{
    private const float InteractRange = 1.65f;
    private const float BossDoorRange = 1.25f;

    public static IReadOnlyList<WaypointBeacon> ResolveBeacons(RenderSnapshot snapshot)
    {
        if (snapshot.IsGameOver || snapshot.IsGameWon || snapshot.ActiveDialogue is { IsActive: true })
            return [];
        if (snapshot.CurrentPhase is StoryPhase.TunnelToOther or StoryPhase.SleepToReal or StoryPhase.ButtonOffer or StoryPhase.Victory)
            return [];

        var list = new List<WaypointBeacon>(2);
        var player = TryFindEntity(snapshot, EntityType.Player);
        var door = TryFindEntity(snapshot, EntityType.SmallDoor);

        switch (snapshot.CurrentPhase)
        {
            case StoryPhase.RealWorldIntro:
                if (!snapshot.ObjectiveHint.StartsWith("Inspect", StringComparison.OrdinalIgnoreCase))
                {
                    var parent = FindClosestNpc(snapshot, player?.Position ?? Vector2.Zero, EntityType.RealMom, EntityType.RealDad);
                    if (parent is { } p) list.Add(new(p.Position, new Vector4(0.95f, 0.80f, 0.42f, 0.55f), 0.68f));
                }
                if (door is { } d1) list.Add(new(d1.Position, new Vector4(0.98f, 0.84f, 0.32f, 0.75f), 0.80f));
                break;

            case StoryPhase.RealWorldReturn:
                if (door is { } d2) list.Add(new(d2.Position, new Vector4(0.38f, 0.96f, 0.84f, 0.78f), 0.84f));
                break;

            case StoryPhase.OtherWorldCozy:
                var bedCenter = snapshot.Tiles.Count >= 300
                    ? StoryNpcWalker.CanopyBedCenter
                    : TryFindEntity(snapshot, EntityType.Bed)?.Position;
                if (bedCenter is { } bedPos) list.Add(new(bedPos, new Vector4(0.52f, 0.88f, 1.00f, 0.72f), 1.15f));
                break;

            case StoryPhase.NightmareHunt:
                if ((!snapshot.IsSmallDoorLocked || snapshot.CollectedEyes >= 3) && door is { } d3)
                    list.Add(new(d3.Position, new Vector4(0.36f, 0.98f, 0.68f, 0.82f), 0.86f));
                break;

            case StoryPhase.SpiderBossEscape:
                if (door is { } d4) list.Add(new(d4.Position, new Vector4(1.00f, 0.88f, 0.32f, 0.84f), 0.92f));
                break;
        }

        return list;
    }

    public static string ResolveInteractionPrompt(RenderSnapshot snapshot, GamePlayMode mode)
    {
        if (mode == GamePlayMode.TitleScreen || snapshot.IsGameOver || snapshot.IsGameWon) return string.Empty;
        if (snapshot.ActiveDialogue is { IsActive: true }) return string.Empty;
        if (snapshot.CurrentPhase is StoryPhase.TunnelToOther or StoryPhase.SleepToReal) return string.Empty;

        if (TryFindEntity(snapshot, EntityType.Player) is not { } player) return string.Empty;
        var pos = player.Position;

        if (mode == GamePlayMode.ClassicStealth)
        {
            if (TryFindEntity(snapshot, EntityType.SmallDoor) is { } cDoor && (cDoor.Position - pos).Length <= InteractRange)
                return snapshot.CollectedEyes >= 3 ? "[HOLD E] ESCAPE OTHER WORLD!" : $"SMALL DOOR LOCKED ({snapshot.CollectedEyes}/3 EYES)";
            return string.Empty;
        }

        if (snapshot.CurrentPhase == StoryPhase.SpiderBossEscape)
        {
            if (TryFindEntity(snapshot, EntityType.SmallDoor) is { } bDoor && (bDoor.Position - pos).Length <= BossDoorRange)
                return "[HOLD E] SLAM SMALL DOOR SHUT!";
            return player.StateTag == "WebSlowed" ? "WEBBED! DODGE OUT OF STICKY SILK" : string.Empty;
        }

        var npc = FindClosestNpc(snapshot, pos, EntityType.RealMom, EntityType.RealDad, EntityType.OtherMom, EntityType.OtherDad);
        if (npc is { } n && (n.Position - pos).Length <= InteractRange)
        {
            return n.Type switch
            {
                EntityType.RealMom => "[E] TALK TO MOM",
                EntityType.RealDad => "[E] TALK TO DAD",
                EntityType.OtherMom => "[E] TALK TO OTHER MOTHER",
                EntityType.OtherDad => "[E] TALK TO OTHER FATHER",
                _ => "[E] TALK"
            };
        }

        if (TryFindEntity(snapshot, EntityType.SmallDoor) is { } door && (door.Position - pos).Length <= InteractRange)
        {
            if (snapshot.CurrentPhase is StoryPhase.RealWorldIntro or StoryPhase.RealWorldReturn)
                return "[E] OPEN SMALL DOOR";
            if (snapshot.CurrentPhase == StoryPhase.NightmareHunt)
                return snapshot.IsSmallDoorLocked ? $"SMALL DOOR LOCKED ({snapshot.CollectedEyes}/3 EYES)" : "[HOLD E] ESCAPE TO TUNNEL!";
        }

        if (snapshot.CurrentPhase == StoryPhase.OtherWorldCozy && IsNearBedInSnapshot(snapshot, pos))
            return "[E] GO TO SLEEP";

        return string.Empty;
    }

    private static bool IsNearBedInSnapshot(RenderSnapshot snapshot, Vector2 playerPos)
    {
        if (TryFindEntity(snapshot, EntityType.Bed) is { } bed && (bed.Position - playerPos).Length <= StoryNpcWalker.BedInteractRadius)
            return true;
        return snapshot.Tiles.Count >= 300 && (StoryNpcWalker.CanopyBedCenter - playerPos).Length <= StoryNpcWalker.BedInteractRadius;
    }

    private static EntityRenderState? TryFindEntity(RenderSnapshot snapshot, EntityType type)
    {
        foreach (var e in snapshot.Entities)
            if (e.Type == type && e.VisibleIn == snapshot.ActiveWorld) return e;
        return null;
    }

    private static EntityRenderState? FindClosestNpc(RenderSnapshot snapshot, Vector2 from, params EntityType[] types)
    {
        EntityRenderState? best = null;
        var bestDist = float.MaxValue;
        foreach (var e in snapshot.Entities)
        {
            if (e.VisibleIn != snapshot.ActiveWorld || !types.Contains(e.Type)) continue;
            var d = (e.Position - from).LengthSquared;
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }
}
