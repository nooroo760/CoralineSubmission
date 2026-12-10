using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct TransitionOverlayState(
    bool IsTunnelActive,
    float TunnelProgress,
    float TunnelAlpha,
    float CoralineScale,
    int CoralineWalkFrame,
    Vector2 CoralineOffset,
    bool IsSleepActive,
    float SleepAlpha
);

public sealed class TunnelTransitionRenderer : IDisposable
{
    private const float WalkSpriteAspect = 512f / 384f;
    private ShaderProgram? _shader;
    private Texture2D? _coralineWalkTex;
    private int _vao;
    private int _vbo;
    private bool _disposed;

    public static TransitionOverlayState ComputeState(RenderSnapshot snapshot)
    {
        var tunnelP = Math.Clamp(snapshot.TunnelTransitionProgress, 0f, 1f);
        var sleepP = Math.Clamp(snapshot.SleepFadeProgress, 0f, 1f);

        var isTunnel = snapshot.CurrentPhase == StoryPhase.TunnelToOther || tunnelP > 0.001f;
        var tunnelAlpha = isTunnel
            ? Math.Clamp(MathF.Sin(Math.Clamp(tunnelP, 0.04f, 0.96f) * MathF.PI) * 1.65f, 0.15f, 0.96f)
            : 0f;
        var coralineScale = MathHelper.Lerp(0.50f, 0.22f, tunnelP);
        var walkFrame = ((int)(tunnelP * 10f)) & 3;
        var bobX = MathF.Sin(tunnelP * MathF.PI * 5f) * 0.025f;
        var bobY = MathF.Abs(MathF.Cos(tunnelP * MathF.PI * 5f)) * 0.022f - 0.14f * (1f - tunnelP * 0.5f);

        var isSleep = snapshot.CurrentPhase == StoryPhase.SleepToReal || sleepP > 0.001f;
        var sleepAlpha = isSleep ? Math.Clamp(MathF.Sin(sleepP * MathF.PI * 0.65f) * 1.1f, 0.05f, 0.98f) : 0f;

        return new TransitionOverlayState(
            isTunnel, tunnelP, tunnelAlpha, coralineScale, walkFrame, new Vector2(bobX, bobY), isSleep, sleepAlpha);
    }

    public void Initialize()
    {
        _shader = ShaderLoader.Load("tunnel_vertex.glsl", "tunnel_fragment.glsl");
        var walkPath = TextureLoader.ResolveAssetPath("coraline_walk_sheet.png");
        if (File.Exists(walkPath)) _coralineWalkTex = new Texture2D(walkPath);

        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, 6 * 4 * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);

        const int stride = 4 * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 2 * sizeof(float));
        GL.BindVertexArray(0);
    }

    public void Render(RenderSnapshot snapshot, float aspectRatio, float elapsedTime)
    {
        if (_shader is null) return;

        var state = ComputeState(snapshot);
        if (!state.IsTunnelActive && !state.IsSleepActive) return;

        var safeAspect = aspectRatio > 0.001f ? aspectRatio : 16f / 9f;
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _shader.Use();
        _shader.SetFloat("uTime", elapsedTime);
        _shader.SetFloat("uAspectRatio", safeAspect);
        _shader.SetInt("uSpriteTex", 0);

        if (state.IsTunnelActive)
        {
            DrawQuad(mode: 0, state.TunnelProgress, state.TunnelAlpha, -1f, -1f, 2f, 2f, Vector4.Zero);
            if (_coralineWalkTex is not null)
            {
                _coralineWalkTex.Bind(TextureUnit.Texture0);
                var h = state.CoralineScale;
                var w = h * WalkSpriteAspect / safeAspect;
                var x = state.CoralineOffset.X - w * 0.5f;
                var y = state.CoralineOffset.Y - h * 0.5f;
                var uvRect = new Vector4(state.CoralineWalkFrame * 0.25f, 0f, 0.25f, 1f);
                DrawQuad(mode: 2, state.TunnelProgress, Math.Min(1f, state.TunnelAlpha * 1.25f), x, y, w, h, uvRect);
            }
        }

        if (state.IsSleepActive)
        {
            DrawQuad(mode: 1, snapshot.SleepFadeProgress, state.SleepAlpha, -1f, -1f, 2f, 2f, Vector4.Zero);
        }

        GL.BindVertexArray(0);
        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_vbo != 0) GL.DeleteBuffer(_vbo);
        if (_vao != 0) GL.DeleteVertexArray(_vao);
        _coralineWalkTex?.Dispose();
        _shader?.Dispose();
        _vbo = 0; _vao = 0; _disposed = true;
    }

    private void DrawQuad(int mode, float progress, float alpha, float x, float y, float w, float h, Vector4 uvRect)
    {
        _shader!.SetInt("uMode", mode);
        _shader.SetFloat("uProgress", progress);
        _shader.SetFloat("uAlpha", alpha);
        _shader.SetVector4("uUvRect", uvRect);

        float[] verts = [x, y, 0f, 0f, x + w, y, 1f, 0f, x + w, y + h, 1f, 1f, x, y, 0f, 0f, x + w, y + h, 1f, 1f, x, y + h, 0f, 1f];
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
    }
}
