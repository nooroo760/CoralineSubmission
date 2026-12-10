using Coraline.Core;
using Coraline.GameLogic;

namespace Coraline.Rendering;

public enum GamePlayMode
{
    TitleScreen,
    StoryMode,
    ClassicStealth
}

public sealed class GameSessionController
{
    private readonly GameEventBus _eventBus;
    private readonly LevelMap _classicMap;
    private readonly LevelMap _storyMap;
    private readonly LevelMap? _customBossMap;
    private GameWorldState? _classicState;
    private StoryDirector? _storyDirector;

    public GamePlayMode ActiveMode { get; private set; } = GamePlayMode.TitleScreen;
    public StoryDirector? Story => _storyDirector;
    public GameWorldState? Classic => _classicState;

    public GameSessionController(
        GameEventBus eventBus,
        LevelMap? classicMap = null,
        LevelMap? storyMap = null,
        LevelMap? customBossMap = null)
    {
        _eventBus = eventBus;
        var mapDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps");
        _classicMap = classicMap ?? MapLoader.LoadFromFile(Path.Combine(mapDir, "level1_other_house.json"));
        _storyMap = storyMap ?? MapLoader.LoadFromFile(Path.Combine(mapDir, "story_house_garden.json"));
        _customBossMap = customBossMap;
        _storyDirector = new StoryDirector(_storyMap, _eventBus, _customBossMap);
    }

    public RenderSnapshot StartStoryMode()
    {
        ActiveMode = GamePlayMode.StoryMode;
        _classicState = null;
        _storyDirector = new StoryDirector(_storyMap, _eventBus, _customBossMap);
        return CreateSnapshot();
    }

    public RenderSnapshot StartClassicMode()
    {
        ActiveMode = GamePlayMode.ClassicStealth;
        _storyDirector = null;
        _classicState = new GameWorldState(_classicMap, _eventBus);
        return CreateSnapshot();
    }

    public void ReturnToTitle()
    {
        ActiveMode = GamePlayMode.TitleScreen;
    }

    public RenderSnapshot RetryOrRestart()
    {
        if (ActiveMode == GamePlayMode.StoryMode && _storyDirector is not null)
        {
            if (_storyDirector.IsGameOver &&
                _storyDirector.CurrentPhase is StoryPhase.NightmareHunt or StoryPhase.SpiderBossEscape)
            {
                _storyDirector.RetryCurrentAct();
                return CreateSnapshot();
            }

            return StartStoryMode();
        }

        return ActiveMode == GamePlayMode.ClassicStealth ? StartClassicMode() : CreateSnapshot();
    }

    public RenderSnapshot Step(float deltaTime, IInputProvider input)
    {
        if (ActiveMode == GamePlayMode.StoryMode && _storyDirector is not null)
            _storyDirector.Step(deltaTime, input);
        else if (ActiveMode == GamePlayMode.ClassicStealth && _classicState is not null)
            _classicState.Step(deltaTime, input);

        return CreateSnapshot();
    }

    public RenderSnapshot CreateSnapshot()
    {
        if (ActiveMode == GamePlayMode.ClassicStealth && _classicState is not null)
            return _classicState.CreateSnapshot();

        return (_storyDirector ??= new StoryDirector(_storyMap, _eventBus, _customBossMap)).CreateSnapshot();
    }
}
