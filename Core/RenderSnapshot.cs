using OpenTK.Mathematics;

namespace Coraline.Core;

public enum WorldDimension
{
    RealWorld,
    OtherWorld
}

public enum EntityType
{
    Player,
    Guard,
    GhostEye,
    SmallDoor,
    Distraction,
    WebTrap,
    RealMom,
    RealDad,
    OtherMom,
    OtherDad,
    SpiderBeldam,
    Bed,
    FeastTable,
    WebProjectile,
    WebZone,
    ButtonProp
}

public readonly record struct TileRenderState(
    int X,
    int Y,
    bool IsWalkable,
    bool DiffersBetweenWorlds
);

public readonly record struct EntityRenderState(
    int EntityId,
    EntityType Type,
    Vector2 Position,
    float RotationRad,
    string StateTag,
    WorldDimension VisibleIn
);

public sealed class RenderSnapshot
{
    public WorldDimension ActiveWorld { get; init; } = WorldDimension.RealWorld;
    public float DetectionPercent { get; init; }
    public float SeeingStoneChargePercent { get; init; }
    public int CollectedEyes { get; init; }
    public bool IsGameWon { get; init; }
    public bool IsGameOver { get; init; }
    public StoryPhase CurrentPhase { get; init; } = StoryPhase.RealWorldIntro;
    public WorldMood ActiveMood { get; init; } = WorldMood.RealBoring;
    public float TunnelTransitionProgress { get; init; }
    public float SleepFadeProgress { get; init; }
    public bool IsSmallDoorLocked { get; init; }
    public DialogueSnapshot? ActiveDialogue { get; init; }
    public BossSnapshot? BossState { get; init; }
    public string ObjectiveHint { get; init; } = string.Empty;
    public IReadOnlyList<TileRenderState> Tiles { get; init; } = [];
    public IReadOnlyList<EntityRenderState> Entities { get; init; } = [];
    public IReadOnlyList<(Vector2 Start, Vector2 End)> DebugLines { get; init; } = [];
}
