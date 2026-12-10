using Coraline.Core;
using Coraline.GameLogic;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public sealed class LevelEffectsRenderer : IDisposable
{
    private const int ConeRayCount = 24;
    private const int RingSegments = 24;
    private const int MaxBufferFloats = 256 * 3;

    private sealed class NoiseRipple { public Vector2 Origin { get; init; } public float MaxRadius { get; init; } public string SourceTag { get; init; } = string.Empty; public float Elapsed { get; set; } public float Duration { get; init; } }

    private readonly GameEventBus _eventBus;
    private readonly List<NoiseRipple> _ripples = [];
    private ShaderProgram? _shader;
    private int _vao, _vbo;
    private float _elapsedTime, _sprintRippleCooldown;
    private bool _disposed;

    public int ActiveRippleCount => _ripples.Count;

    public LevelEffectsRenderer(GameEventBus eventBus) { _eventBus = eventBus; _eventBus.Subscribe<NoiseEmittedEvent>(OnNoiseEmitted); }

    public void Initialize()
    {
        _shader = ShaderLoader.Load("debug_vertex.glsl", "debug_fragment.glsl");
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, MaxBufferFloats * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), 0);
        GL.BindVertexArray(0);
    }

    public void Update(float deltaTime)
    {
        _elapsedTime += deltaTime;
        if (_sprintRippleCooldown > 0f) _sprintRippleCooldown -= deltaTime;

        for (var i = _ripples.Count - 1; i >= 0; i--)
        {
            _ripples[i].Elapsed += deltaTime;
            if (_ripples[i].Elapsed >= _ripples[i].Duration) _ripples.RemoveAt(i);
        }
    }

    public void Render(RenderSnapshot snapshot, Matrix4 viewMatrix, Matrix4 projectionMatrix)
    {
        if (_shader is null) return;

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.DepthMask(false);

        _shader.Use();
        _shader.SetMatrix4("uView", viewMatrix);
        _shader.SetMatrix4("uProjection", projectionMatrix);

        DrawWaypointAndWebRings(snapshot);
        DrawGuardVisionCones(snapshot);
        DrawBossTelegraph(snapshot);
        DrawVictoryShimmer(snapshot);
        DrawNoiseRipples();

        GL.BindVertexArray(0);
        GL.DepthMask(true);
        GL.Disable(EnableCap.Blend);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true; _ripples.Clear();
        if (_vbo != 0) GL.DeleteBuffer(_vbo); if (_vao != 0) GL.DeleteVertexArray(_vao);
        _shader?.Dispose(); _vbo = 0; _vao = 0;
    }

    private void DrawWaypointAndWebRings(RenderSnapshot snapshot)
    {
        var breathe = 0.08f * MathF.Sin(_elapsedTime * 4.5f);
        foreach (var beacon in WaypointGuidanceHelper.ResolveBeacons(snapshot))
        {
            var outer = beacon.BaseRadius + breathe;
            var alpha = Math.Clamp(beacon.Color.W + 0.14f * MathF.Sin(_elapsedTime * 5.0f), 0.25f, 0.95f);
            DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(beacon.Position, MathF.Max(0.18f, outer - 0.14f), outer, RingSegments), beacon.Color with { W = alpha });
            DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(beacon.Position, 0.12f, 0.24f, RingSegments), beacon.Color with { W = alpha * 0.72f });
        }

        foreach (var entity in snapshot.Entities)
        {
            if (entity.VisibleIn != snapshot.ActiveWorld) continue;
            if (entity.Type == EntityType.WebTrap)
            {
                var pulse = 0.55f + 0.30f * MathF.Sin(_elapsedTime * 16.0f);
                var shrink = 1.05f - ((_elapsedTime * 1.9f) % 0.85f);
                DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(entity.Position, 1.01f, 1.16f, RingSegments), new Vector4(1.00f, 0.22f, 0.58f, pulse));
                DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(entity.Position, MathF.Max(0.08f, shrink - 0.12f), MathF.Max(0.20f, shrink), RingSegments), new Vector4(1.00f, 0.90f, 0.98f, 0.78f));
            }
            else if (entity.Type == EntityType.WebZone)
            {
                DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(entity.Position, 1.03f, 1.16f, RingSegments), new Vector4(0.86f, 0.84f, 0.98f, 0.44f));
            }
        }
    }

    private void OnNoiseEmitted(NoiseEmittedEvent e)
    {
        if (_disposed) return;
        if (e.Radius <= 0.1f && e.SourceTag != "Alert") return;
        if (e.SourceTag == "Sprint") { if (_sprintRippleCooldown > 0f) return; _sprintRippleCooldown = 0.25f; }
        var duration = e.SourceTag == "Distraction" ? 1.0f : 0.55f;
        var radius = MathF.Max(1.6f, MathF.Min(e.Radius * 0.55f, 4.5f));
        _ripples.Add(new NoiseRipple { Origin = e.Origin, MaxRadius = radius, SourceTag = e.SourceTag, Duration = duration });
    }

    private void DrawGuardVisionCones(RenderSnapshot snapshot)
    {
        if (snapshot.ActiveWorld != WorldDimension.OtherWorld) return;

        foreach (var entity in snapshot.Entities)
        {
            if (entity.Type != EntityType.Guard) continue;
            var verts = VisionConeMeshBuilder.BuildConeFanVertices(entity.Position, entity.RotationRad, GameWorldState.GuardFovRad, GameWorldState.GuardVisionRange, ConeRayCount, snapshot.Tiles);
            DrawTriangles(verts, GetConeColor(entity.StateTag, snapshot.DetectionPercent));
        }
    }

    private void DrawBossTelegraph(RenderSnapshot snapshot)
    {
        if (snapshot.BossState is not { IsActive: true } boss) return;
        var verts = SpiderBossVisualLayout.BuildTelegraphStripVertices(boss, _elapsedTime);
        if (verts.Length == 0) return;

        var pulse = 0.52f + 0.18f * MathF.Sin(_elapsedTime * 18.0f);
        DrawTriangles(verts, new Vector4(0.98f, 0.16f, 0.36f, pulse));
    }

    private void DrawVictoryShimmer(RenderSnapshot snapshot)
    {
        if (!snapshot.IsGameWon && snapshot.CurrentPhase != StoryPhase.Victory) return;
        var door = snapshot.Entities.FirstOrDefault(e => e.Type == EntityType.SmallDoor);
        if (door.Type != EntityType.SmallDoor) return;

        var verts = SpiderBossVisualLayout.BuildVictoryRingVertices(door.Position, _elapsedTime, RingSegments);
        DrawTriangles(verts, new Vector4(0.98f, 0.86f, 0.34f, 0.64f));
    }

    private void DrawNoiseRipples()
    {
        foreach (var ripple in _ripples)
        {
            var progress = Math.Clamp(ripple.Elapsed / ripple.Duration, 0.0f, 1.0f);
            var outer = 0.25f + progress * ripple.MaxRadius;
            var inner = MathF.Max(0.10f, outer - 0.16f);
            var alpha = (1.0f - progress) * 0.65f;
            var color = ripple.SourceTag switch
            {
                "Distraction" => new Vector4(0.30f, 0.92f, 0.95f, alpha),
                "Alert" => new Vector4(1.00f, 0.20f, 0.25f, alpha),
                _ => new Vector4(0.95f, 0.85f, 0.45f, alpha)
            };
            DrawTriangles(VisionConeMeshBuilder.BuildRingVertices(ripple.Origin, inner, outer, RingSegments), color);
        }
    }

    private void DrawTriangles(float[] verts, Vector4 color)
    {
        if (verts.Length == 0 || verts.Length > MaxBufferFloats) return;
        _shader!.SetVector4("uColor", color);
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);
        GL.DrawArrays(PrimitiveType.Triangles, 0, verts.Length / 3);
    }

    private Vector4 GetConeColor(string stateTag, float detectionPercent)
    {
        if (stateTag == "AlertChase") return new Vector4(0.98f, 0.14f, 0.20f, 0.36f + 0.14f * MathF.Sin(_elapsedTime * 10.0f));
        if (stateTag == "Investigating" || detectionPercent > 5.0f) return new Vector4(1.00f, 0.58f, 0.15f, 0.36f);
        return new Vector4(0.95f, 0.76f, 0.24f, 0.26f);
    }
}
