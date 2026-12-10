using System.Runtime.InteropServices;
using Coraline.Audio;
using Coraline.Core;
using Coraline.GameLogic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Coraline.Rendering;

public sealed class CoralineGame : GameWindow
{
    private static readonly DebugProc GlDebugDelegate = OnGlDebugMessage;

    private readonly OpenTkInputProvider _inputProvider = new();
    private readonly DebugRenderer _debugRenderer = new();
    private readonly PrimitiveSceneRenderer _primitiveRenderer = new();
    private readonly PrimitivePropsRenderer _propsRenderer = new();
    private readonly ComicOutlineRenderer _outlineRenderer = new();
    private readonly SeeingStoneXRayRenderer _xrayRenderer = new();
    private readonly ColorDrainPostProcessor _postProcessor = new();
    private readonly TunnelTransitionRenderer _tunnelRenderer = new();
    private readonly QuadHudRenderer _quadHud = new();
    private readonly DialogueOverlayRenderer _dialogueOverlay = new();
    private readonly StoryHudOverlayRenderer _storyHud = new();
    private readonly TacticalCamera3D _camera = new();
    private readonly MonsterSwapVfxController _swapVfx = new();
    private LevelEffectsRenderer _effectsRenderer = null!;
    private GameEventBus _eventBus = null!;
    private GameSessionController _session = null!;
    private RenderSnapshot _currentSnapshot = new();
    private NAudioPlayer _audioPlayer = null!;
    private IMusicPlayer _musicPlayer = null!;
    private AudioTriggerSystem _audioTriggerSystem = null!;
    private SituationalAudioDirector _situationalAudio = null!;
    private float _elapsedTime;
    private bool _useDebugRenderer;

    public CoralineGame(GameWindowSettings gws, NativeWindowSettings nws)
        : base(gws, nws)
    {
    }

    protected override void OnLoad()
    {
        base.OnLoad();
        VSync = VSyncMode.On;

        // 1. Register GL.DebugMessageCallback immediately (Ticket #1 requirement)
        GL.Enable(EnableCap.DebugOutput);
        GL.Enable(EnableCap.DebugOutputSynchronous);
        GL.DebugMessageCallback(GlDebugDelegate, IntPtr.Zero);

        GL.Enable(EnableCap.DepthTest);
        GL.ClearColor(0.06f, 0.07f, 0.10f, 1.0f);

        // 2. Initialize DebugRenderer (#3), PrimitiveSceneRenderer (#5), Outlines (#13), X-Ray (#15), Props (#17), ColorDrain (#11), & HUD (#19)
        _debugRenderer.Initialize();
        _primitiveRenderer.Initialize();
        _propsRenderer.Initialize();
        _outlineRenderer.Initialize();
        _xrayRenderer.Initialize();
        _postProcessor.Initialize(ClientSize.X, ClientSize.Y);
        _tunnelRenderer.Initialize();
        _quadHud.Initialize();
        _dialogueOverlay.Initialize();
        _storyHud.Initialize();

        _eventBus = new GameEventBus();
        _effectsRenderer = new LevelEffectsRenderer(_eventBus); _effectsRenderer.Initialize();
        _audioPlayer = new NAudioPlayer(); _audioTriggerSystem = new AudioTriggerSystem(_eventBus, _audioPlayer);
        _musicPlayer = new LoopingMusicPlayer(); _situationalAudio = new SituationalAudioDirector(_audioPlayer, _musicPlayer);
        _session = new GameSessionController(_eventBus);
        _currentSnapshot = _session.CreateSnapshot();
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);
        GL.Viewport(0, 0, e.Width, e.Height);
        _postProcessor.Resize(e.Width, e.Height);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        _camera.Zoom(-e.OffsetY * 0.8f);
    }

    protected override void OnKeyDown(KeyboardKeyEventArgs e)
    {
        base.OnKeyDown(e);
        _inputProvider.NotifyKeyDown(e.Key, e.IsRepeat);
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);

        if (KeyboardState.IsKeyDown(Keys.Escape)) { Close(); return; }
        if (KeyboardState.IsKeyPressed(Keys.F1)) { _useDebugRenderer = !_useDebugRenderer; _situationalAudio.PlayUiClick(); }

        var dt = (float)args.Time; _elapsedTime += dt;
        _inputProvider.UpdateState(KeyboardState);
        _effectsRenderer.Update(dt); _audioTriggerSystem.Update(dt);

        if (_session.ActiveMode == GamePlayMode.TitleScreen)
        {
            if (KeyboardState.IsKeyPressed(Keys.D1) || KeyboardState.IsKeyPressed(Keys.Enter)) { _situationalAudio.PlayUiClick(); _currentSnapshot = _session.StartStoryMode(); }
            else if (KeyboardState.IsKeyPressed(Keys.D2)) { _situationalAudio.PlayUiClick(); _currentSnapshot = _session.StartClassicMode(); }
        }
        else if ((_currentSnapshot.IsGameOver || _currentSnapshot.IsGameWon) && KeyboardState.IsKeyPressed(Keys.R)) { _situationalAudio.PlayUiClick(); _situationalAudio.ResetTracking(); _currentSnapshot = _session.RetryOrRestart(); }
        else if ((_currentSnapshot.IsGameOver || _currentSnapshot.IsGameWon) && KeyboardState.IsKeyPressed(Keys.M)) { _situationalAudio.PlayUiClick(); _session.ReturnToTitle(); _currentSnapshot = _session.CreateSnapshot(); }
        else _currentSnapshot = _session.Step(dt, _inputProvider);

        _inputProvider.ConsumeQueuedActions();
        _situationalAudio.Update(_currentSnapshot, _session.ActiveMode == GamePlayMode.TitleScreen, _session.ActiveMode == GamePlayMode.StoryMode, dt);
        var playerEntity = _currentSnapshot.Entities.FirstOrDefault(e => e.Type == EntityType.Player);
        _camera.FollowTarget(playerEntity.Position, dt);
        _camera.ShakeOffset = _swapVfx.Update(_currentSnapshot, dt).ShakeOffset;
        Title = $"Coraline | {(_useDebugRenderer ? "Debug" : "3D")} (F1) | {_session.ActiveMode} | Eyes: {_currentSnapshot.CollectedEyes}/3";
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);

        var aspectRatio = ClientSize.Y > 0 ? ClientSize.X / (float)ClientSize.Y : 16f / 9f;
        var view = _camera.GetViewMatrix();
        var projection = _camera.GetProjectionMatrix(aspectRatio);
        var clear = MoodPalette.GetLightSettings(MoodPalette.ResolveEffectiveMood(_currentSnapshot)).ClearColor;
        GL.ClearColor(clear.X, clear.Y, clear.Z, clear.W);

        // Render scene into offscreen FBO, apply Color-Drain Tension post-process, then draw crisp Quad HUD
        _postProcessor.BeginScene();
        if (_useDebugRenderer)
        {
            _debugRenderer.Render(_currentSnapshot, view, projection, include2DOverlay: false);
        }
        else
        {
            _primitiveRenderer.Render(_currentSnapshot, _camera, aspectRatio, _elapsedTime);
            _propsRenderer.Render(_currentSnapshot, _camera, aspectRatio);
            _outlineRenderer.Render(_currentSnapshot, _camera, aspectRatio);
            _effectsRenderer.Render(_currentSnapshot, view, projection);
            _xrayRenderer.Render(_currentSnapshot, _camera, aspectRatio, _elapsedTime);
        }
        _postProcessor.EndSceneAndDraw(_currentSnapshot, _swapVfx.CurrentSample.FractureIntensity);
        _tunnelRenderer.Render(_currentSnapshot, aspectRatio, _elapsedTime);
        if (_session.ActiveMode != GamePlayMode.TitleScreen)
        {
            _quadHud.Render(_currentSnapshot, aspectRatio);
            _dialogueOverlay.Render(_currentSnapshot, aspectRatio);
        }
        _storyHud.Render(_currentSnapshot, _session.ActiveMode);

        Context.SwapBuffers();
    }

    protected override void OnUnload()
    {
        _effectsRenderer.Dispose();
        _audioTriggerSystem.Dispose();
        _musicPlayer.Dispose();
        _audioPlayer.Dispose();
        _storyHud.Dispose();
        _dialogueOverlay.Dispose();
        _quadHud.Dispose();
        _tunnelRenderer.Dispose();
        _postProcessor.Dispose();
        _outlineRenderer.Dispose();
        _propsRenderer.Dispose();
        _xrayRenderer.Dispose();
        _primitiveRenderer.Dispose();
        _debugRenderer.Dispose();
        base.OnUnload();
    }

    private static void OnGlDebugMessage(
        DebugSource source,
        DebugType type,
        int id,
        DebugSeverity severity,
        int length,
        IntPtr messagePtr,
        IntPtr userParam)
    {
        if (severity == DebugSeverity.DebugSeverityNotification) return;

        var message = Marshal.PtrToStringAnsi(messagePtr, length);
        Console.Error.WriteLine($"[OpenGL {severity}] ({source}/{type} #{id}): {message}");
    }
}
