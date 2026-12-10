using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.GameLogic;

public sealed class StoryDirector
{
    public const float TunnelDurationSeconds = 2.0f;
    public const float SleepFadeDurationSeconds = 1.5f;
    private const float InteractRange = 1.65f;

    private readonly LevelMap _map;
    private readonly LevelMap? _customBossMap;
    private readonly GameEventBus _eventBus;
    private readonly DialogueSystem _dialogue;
    private readonly StoryNpcWalker _npcs;
    private NightmareHuntController _hunt;
    private readonly SneakStance _sneak = new();
    private readonly SprintStance _sprint = new();
    private SpiderEscapeController? _bossEscape;
    private bool _wasInteractHeld;
    private int _visitCount;

    public Vector2 PlayerPosition { get; private set; }
    public float PlayerRotationRad { get; private set; }
    public IPlayerStance CurrentStance { get; private set; }
    public StoryPhase CurrentPhase { get; private set; } = StoryPhase.RealWorldIntro;
    public WorldDimension ActiveWorld { get; private set; } = WorldDimension.RealWorld;
    public WorldMood ActiveMood { get; private set; } = WorldMood.RealBoring;
    public float TunnelTransitionProgress { get; private set; }
    public float SleepFadeProgress { get; private set; }
    public bool IsSmallDoorLocked { get; private set; }
    public bool IsGameOver => _hunt.IsGameOver || (_bossEscape?.IsGameOver ?? false);
    public bool IsGameWon => CurrentPhase == StoryPhase.Victory;
    public bool HasTalkedToRealParent { get; private set; }
    public bool HasTalkedToOtherParent { get; private set; }
    public DialogueSystem Dialogue => _dialogue;
    public StoryNpcWalker Npcs => _npcs;
    public NightmareHuntController Hunt => _hunt;
    public SpiderEscapeController? BossEscape => _bossEscape;

    public StoryDirector(LevelMap map, GameEventBus eventBus, LevelMap? bossMap = null)
    {
        _map = map; _customBossMap = bossMap; _eventBus = eventBus;
        _dialogue = new DialogueSystem(eventBus); _npcs = new StoryNpcWalker(map); _hunt = new NightmareHuntController(map, eventBus);
        CurrentStance = _sneak;
        PlayerPosition = ToCenter(map.PlayerSpawn.X, map.PlayerSpawn.Y);
    }

    public void TeleportPlayer(Vector2 position) => PlayerPosition = position;

    public void RetryCurrentAct()
    {
        if (CurrentPhase == StoryPhase.SpiderBossEscape) { EnterSpiderBossEscape(); return; }
        if (CurrentPhase != StoryPhase.NightmareHunt) return;
        _hunt = new NightmareHuntController(_map, _eventBus); IsSmallDoorLocked = true;
        ActiveWorld = WorldDimension.OtherWorld; ActiveMood = WorldMood.OtherNightmare;
        PlayerPosition = ToCenter(_map.SmallDoor.X + 1, _map.SmallDoor.Y);
        TransitionPhase(StoryPhase.NightmareHunt, ActiveMood);
    }

    public void Step(float deltaTime, IInputProvider input)
    {
        if (IsGameOver || IsGameWon) return;

        var interactHeld = input.IsInteractHeld(); var interactPressed = interactHeld && !_wasInteractHeld; _wasInteractHeld = interactHeld;

        if (CurrentPhase == StoryPhase.TunnelToOther) { StepTunnelTransition(deltaTime); return; }
        if (CurrentPhase == StoryPhase.SleepToReal) { StepSleepTransition(deltaTime); return; }
        if (CurrentPhase is StoryPhase.RealWorldIntro or StoryPhase.RealWorldReturn or StoryPhase.OtherWorldCozy or StoryPhase.ButtonOffer)
            _npcs.Step(deltaTime, ActiveWorld, PlayerPosition, _dialogue.IsActive, InteractRange);
        if (_dialogue.IsActive)
        {
            if (interactPressed && !_dialogue.Advance(CurrentPhase == StoryPhase.ButtonOffer ? 0 : null) && CurrentPhase == StoryPhase.ButtonOffer) TriggerButtonRefusalTrap();
            return;
        }

        CurrentStance = input.IsSprintHeld() ? _sprint : _sneak;
        if (CurrentPhase == StoryPhase.SpiderBossEscape && _bossEscape is not null) { StepSpiderBossEscape(deltaTime, input, interactHeld); return; }

        var prevPos = PlayerPosition;
        MovePlayer(deltaTime, input.GetMovementAxes());
        if (CurrentPhase == StoryPhase.NightmareHunt)
        {
            if (PlayerPosition != prevPos) _hunt.EmitMovementNoise(PlayerPosition, CurrentStance);
            _hunt.Step(deltaTime, input, PlayerPosition, PlayerRotationRad);
            if (_hunt.IsDoorReadyToUnlock) IsSmallDoorLocked = false;
            if (_hunt.IsExtractionComplete) EnterSpiderBossEscape();
            return;
        }
        if (interactPressed) TryHandleInteraction();
    }

    public RenderSnapshot CreateSnapshot()
    {
        var hint = DialogueSystem.GetObjectiveHint(CurrentPhase, HasTalkedToRealParent, IsSmallDoorLocked, _hunt.CollectedEyes);
        if (CurrentPhase == StoryPhase.SpiderBossEscape && _bossEscape is not null)
            return _bossEscape.CreateSnapshot(PlayerPosition, PlayerRotationRad, CurrentStance.Name, _hunt.CollectedEyes, hint);

        var isReal = ActiveWorld == WorldDimension.RealWorld;
        var tiles = _map.Tiles.Select(t => new TileRenderState(
            t.X, t.Y, isReal ? t.RealWorldWalkable : t.OtherWorldWalkable, t.RealWorldWalkable != t.OtherWorldWalkable)).ToList();

        var entities = new List<EntityRenderState>
        {
            new(1, EntityType.Player, PlayerPosition, PlayerRotationRad, CurrentStance.Name, ActiveWorld),
            new(2, EntityType.SmallDoor, ToCenter(_map.SmallDoor.X, _map.SmallDoor.Y), 0f, IsSmallDoorLocked ? "Locked" : "Door", ActiveWorld)
        };

        if (CurrentPhase == StoryPhase.NightmareHunt) _hunt.AppendEntities(entities);
        else _npcs.AppendEntities(entities, ActiveWorld);

        AddStoryPointEntity(entities, "Bed", 301, EntityType.Bed, "Sleep", ActiveWorld);
        if (ActiveMood == WorldMood.OtherCozy) AddStoryPointEntity(entities, "FeastTable", 302, EntityType.FeastTable, "Glowing", WorldDimension.OtherWorld);
        if (CurrentPhase == StoryPhase.ButtonOffer) AddStoryPointEntity(entities, "ButtonTable", 303, EntityType.ButtonProp, "Offer", WorldDimension.OtherWorld);

        return new RenderSnapshot
        {
            ActiveWorld = ActiveWorld, CurrentPhase = CurrentPhase, ActiveMood = ActiveMood,
            DetectionPercent = _hunt.DetectionPercent, SeeingStoneChargePercent = _hunt.SeeingStoneChargePercent,
            CollectedEyes = _hunt.CollectedEyes, IsGameOver = IsGameOver, IsGameWon = IsGameWon,
            TunnelTransitionProgress = TunnelTransitionProgress, SleepFadeProgress = SleepFadeProgress,
            IsSmallDoorLocked = IsSmallDoorLocked, ActiveDialogue = _dialogue.CurrentSnapshot,
            ObjectiveHint = hint, Tiles = tiles, Entities = entities
        };
    }

    private void EnterSpiderBossEscape()
    {
        var bossMap = _customBossMap ?? SpiderEscapeController.LoadDefaultBossMap();
        _bossEscape = new SpiderEscapeController(bossMap, _eventBus);
        ActiveWorld = WorldDimension.OtherWorld; ActiveMood = WorldMood.SpiderWebWorld; IsSmallDoorLocked = false;
        PlayerPosition = ToCenter(bossMap.PlayerSpawn.X, bossMap.PlayerSpawn.Y); TransitionPhase(StoryPhase.SpiderBossEscape, ActiveMood);
    }

    private void StepSpiderBossEscape(float deltaTime, IInputProvider input, bool interactHeld)
    {
        var rot = PlayerRotationRad;
        PlayerPosition = _bossEscape!.ResolveArenaMove(PlayerPosition, input.GetMovementAxes(), CurrentStance, deltaTime, ref rot);
        PlayerRotationRad = rot; _bossEscape.Step(deltaTime, interactHeld, PlayerPosition);
        if (!_bossEscape.IsEscaped) return;
        ActiveWorld = WorldDimension.RealWorld; ActiveMood = WorldMood.RealBoring;
        TransitionPhase(StoryPhase.Victory, ActiveMood); _eventBus.Publish(new WorldShiftedEvent(ActiveWorld));
    }

    private void StepTunnelTransition(float deltaTime)
    {
        TunnelTransitionProgress = Math.Clamp(TunnelTransitionProgress + deltaTime / TunnelDurationSeconds, 0f, 1f);
        if (TunnelTransitionProgress < 1f) return;
        ActiveWorld = WorldDimension.OtherWorld; ActiveMood = WorldMood.OtherCozy; TunnelTransitionProgress = 0f;
        PlayerPosition = ToCenter(_map.SmallDoor.X + 1, _map.SmallDoor.Y);
        var nextPhase = _visitCount >= 2 ? StoryPhase.ButtonOffer : StoryPhase.OtherWorldCozy;
        TransitionPhase(nextPhase, ActiveMood); _eventBus.Publish(new WorldShiftedEvent(ActiveWorld));
        if (nextPhase == StoryPhase.ButtonOffer) _dialogue.Start(DialogueSystem.GetButtonOfferScript());
    }

    private void StepSleepTransition(float deltaTime)
    {
        SleepFadeProgress = Math.Clamp(SleepFadeProgress + deltaTime / SleepFadeDurationSeconds, 0f, 1f);
        if (SleepFadeProgress < 1f) return;
        ActiveWorld = WorldDimension.RealWorld; ActiveMood = WorldMood.RealBoring; SleepFadeProgress = 0f;
        var bed = _map.GetStoryPoint("Bed"); if (bed is not null) PlayerPosition = ToCenter(bed.X, bed.Y);
        TransitionPhase(StoryPhase.RealWorldReturn, ActiveMood); _eventBus.Publish(new WorldShiftedEvent(ActiveWorld));
    }

    private void TriggerButtonRefusalTrap() { IsSmallDoorLocked = true; ActiveMood = WorldMood.OtherNightmare; _eventBus.Publish(new ButtonOfferRefusedEvent(true)); TransitionPhase(StoryPhase.NightmareHunt, ActiveMood); }

    private void TryHandleInteraction()
    {
        var npc = _npcs.TryFindInteractableNpc(ActiveWorld, PlayerPosition, InteractRange);
        if (npc is not null)
        {
            if (ActiveWorld == WorldDimension.RealWorld) HasTalkedToRealParent = true; else HasTalkedToOtherParent = true;
            _dialogue.Start(DialogueSystem.GetNpcScript(npc.Type)); return;
        }
        if ((CurrentPhase is StoryPhase.RealWorldIntro or StoryPhase.RealWorldReturn) && !IsSmallDoorLocked && (ToCenter(_map.SmallDoor.X, _map.SmallDoor.Y) - PlayerPosition).Length <= InteractRange)
        {
            _visitCount++; TunnelTransitionProgress = 0f; TransitionPhase(StoryPhase.TunnelToOther, WorldMood.OtherCozy); return;
        }
        if (CurrentPhase == StoryPhase.OtherWorldCozy && StoryNpcWalker.IsNearBed(_map, PlayerPosition))
        {
            SleepFadeProgress = 0f; TransitionPhase(StoryPhase.SleepToReal, WorldMood.RealBoring);
        }
    }

    private void MovePlayer(float deltaTime, Vector2 moveAxes)
    {
        if (moveAxes.LengthSquared <= 0.0001f) return;
        var dir = moveAxes.Normalized(); PlayerRotationRad = MathF.Atan2(dir.Y, dir.X);
        PlayerPosition = CollisionResolver.ResolvePlayerMove(_map, ActiveWorld, PlayerPosition, dir * CurrentStance.MoveSpeed * deltaTime);
    }

    private void TransitionPhase(StoryPhase nextPhase, WorldMood nextMood) { var prev = CurrentPhase; CurrentPhase = nextPhase; _eventBus.Publish(new StoryPhaseChangedEvent(prev, nextPhase, nextMood)); }
    private void AddStoryPointEntity(List<EntityRenderState> entities, string tag, int id, EntityType type, string state, WorldDimension dim) { var p = _map.GetStoryPoint(tag); if (p is not null) entities.Add(new(id, type, ToCenter(p.X, p.Y), 0f, state, dim)); }
    private static Vector2 ToCenter(int x, int y) => new(x + 0.5f, y + 0.5f);
}
