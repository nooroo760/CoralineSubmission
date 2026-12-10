using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public enum DialoguePortraitKind { Coraline, RealMom, RealDad, OtherMom, OtherDad, Beldam, Parent, Mysterious }

public sealed record DialogueLayoutState(
    bool IsVisible,
    string Speaker,
    string Line,
    IReadOnlyList<string> Choices,
    DialoguePortraitKind PortraitKind,
    string ContinueHint,
    Vector4 AccentColor
);

public sealed class DialogueOverlayRenderer : IDisposable
{
    private const float AssetAspect = 1.0f;
    private ShaderProgram? _shader;
    private readonly Dictionary<DialoguePortraitKind, Texture2D> _portraits = new();
    private Texture2D? _textTexture;
    private string _cachedTextKey = string.Empty;
    private int _vao;
    private int _vbo;
    private bool _disposed;

    public static DialogueLayoutState ComputeLayout(RenderSnapshot snapshot)
    {
        if (snapshot.ActiveDialogue is not { IsActive: true } dialogue)
            return new DialogueLayoutState(false, string.Empty, string.Empty, Array.Empty<string>(), DialoguePortraitKind.Mysterious, string.Empty, Vector4.One);

        var speaker = string.IsNullOrWhiteSpace(dialogue.Speaker) ? "Voice" : dialogue.Speaker.Trim();
        var line = dialogue.Line?.Trim() ?? string.Empty;
        var choices = dialogue.Choices ?? Array.Empty<string>();
        var isMonsterMood = snapshot.ActiveMood is WorldMood.OtherNightmare or WorldMood.SpiderWebWorld;
        var (portrait, accent) = ResolveSpeakerStyle(speaker, isMonsterMood);
        var hint = choices.Count > 0 ? "[1] / [2] Choose" : "[E] Continue";
        return new DialogueLayoutState(true, speaker, line, choices, portrait, hint, accent);
    }

    public void Initialize()
    {
        var shaderDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders");
        _shader = new ShaderProgram(Path.Combine(shaderDir, "hud_vertex.glsl"), Path.Combine(shaderDir, "hud_fragment.glsl"));

        DialoguePortraitKind[] kinds =
            [DialoguePortraitKind.Coraline, DialoguePortraitKind.RealMom, DialoguePortraitKind.RealDad, DialoguePortraitKind.OtherMom, DialoguePortraitKind.OtherDad, DialoguePortraitKind.Beldam, DialoguePortraitKind.Mysterious];
        foreach (var kind in kinds) _portraits[kind] = new Texture2D(CharacterPortraitGenerator.GenerateFor(kind));

        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, 6 * 4 * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        const int stride = 4 * sizeof(float);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 2 * sizeof(float));
        GL.BindVertexArray(0);
    }

    public void Render(RenderSnapshot snapshot, float aspectRatio)
    {
        if (_shader is null || _disposed) return;

        var layout = ComputeLayout(snapshot);
        if (!layout.IsVisible) return;

        EnsureTextTexture(layout);
        var safeAspect = aspectRatio > 0.001f ? aspectRatio : 16f / 9f;

        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        _shader.Use();
        var texLoc = GL.GetUniformLocation(_shader.Handle, "uHudTexture");
        if (texLoc != -1) GL.Uniform1(texLoc, 0);

        DrawDialoguePanel(layout, safeAspect);

        GL.BindVertexArray(0);
        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_vbo != 0) GL.DeleteBuffer(_vbo);
        if (_vao != 0) GL.DeleteVertexArray(_vao);
        _textTexture?.Dispose();
        foreach (var tex in _portraits.Values) tex.Dispose();
        _portraits.Clear();
        _shader?.Dispose();
        _vbo = 0; _vao = 0; _disposed = true;
    }

    private static (DialoguePortraitKind Portrait, Vector4 Accent) ResolveSpeakerStyle(string speaker, bool isMonsterMood)
    {
        var lower = speaker.ToLowerInvariant();
        if (lower.Contains("beldam"))
            return (DialoguePortraitKind.Beldam, new Vector4(0.95f, 0.36f, 0.42f, 1.0f));
        if (lower.Contains("other mother") || lower.Contains("other mom"))
            return isMonsterMood
                ? (DialoguePortraitKind.Beldam, new Vector4(0.95f, 0.36f, 0.42f, 1.0f))
                : (DialoguePortraitKind.OtherMom, new Vector4(0.98f, 0.76f, 0.36f, 1.0f));
        if (lower.Contains("other father") || lower.Contains("other dad"))
            return (DialoguePortraitKind.OtherDad, new Vector4(0.38f, 0.94f, 0.74f, 1.0f));
        if (lower.Contains("coraline"))
            return (DialoguePortraitKind.Coraline, new Vector4(0.36f, 0.78f, 0.98f, 1.0f));
        if (lower.Contains("mom") || lower.Contains("mother"))
            return (DialoguePortraitKind.RealMom, new Vector4(0.86f, 0.78f, 0.70f, 1.0f));
        if (lower.Contains("dad") || lower.Contains("father"))
            return (DialoguePortraitKind.RealDad, new Vector4(0.72f, 0.80f, 0.92f, 1.0f));
        return (DialoguePortraitKind.Mysterious, new Vector4(0.45f, 0.94f, 0.78f, 1.0f));
    }

    private void EnsureTextTexture(DialogueLayoutState layout)
    {
        var key = $"{layout.Speaker}\n{layout.Line}\n{string.Join('|', layout.Choices)}";
        if (_textTexture is not null && string.Equals(key, _cachedTextKey, StringComparison.Ordinal)) return;

        _textTexture?.Dispose();
        _textTexture = new Texture2D(BitmapTextRasterizer.RenderDialoguePanelTexture(layout));
        _cachedTextKey = key;
    }

    private void DrawDialoguePanel(DialogueLayoutState layout, float aspect)
    {
        const float boxX = -0.86f, boxY = -0.92f, boxW = 1.72f, boxH = 0.48f;
        DrawSolidQuad(boxX - 0.008f, boxY - 0.010f, boxW + 0.016f, boxH + 0.020f, layout.AccentColor with { W = 0.92f });
        DrawSolidQuad(boxX, boxY, boxW, boxH, new Vector4(0.05f, 0.06f, 0.11f, 0.92f));

        var portraitH = 0.38f;
        var portraitW = portraitH * AssetAspect / aspect;
        var portraitX = boxX + 0.03f;
        var portraitY = boxY + (boxH - portraitH) * 0.5f;
        DrawSolidQuad(portraitX - 0.006f, portraitY - 0.008f, portraitW + 0.012f, portraitH + 0.016f, layout.AccentColor with { W = 0.75f });

        var lookup = layout.PortraitKind == DialoguePortraitKind.Parent ? DialoguePortraitKind.RealMom : layout.PortraitKind;
        if (_portraits.TryGetValue(lookup, out var portraitTex))
            DrawTexturedQuad(portraitX, portraitY, portraitW, portraitH, portraitTex, Vector4.One);

        var textX = portraitX + portraitW + 0.03f;
        var textW = boxX + boxW - 0.03f - textX;
        if (layout.Choices.Count > 0)
        {
            var btnW = MathF.Min(textW * 0.46f, 0.62f);
            DrawSolidQuad(textX + 0.02f, boxY + 0.03f, btnW, 0.105f, new Vector4(0.11f, 0.25f, 0.24f, 0.85f));
            if (layout.Choices.Count > 1)
                DrawSolidQuad(textX + btnW + 0.05f, boxY + 0.03f, btnW, 0.105f, new Vector4(0.18f, 0.17f, 0.28f, 0.85f));
        }

        if (_textTexture is not null)
            DrawTexturedQuad(textX, boxY + 0.02f, textW, boxH - 0.04f, _textTexture, Vector4.One);
    }

    private void DrawSolidQuad(float x, float y, float w, float h, Vector4 color)
    {
        _shader!.SetFloat("uUseTexture", 0.0f); _shader.SetFloat("uChromaTolerance", 0.0f); _shader.SetFloat("uDesaturate", 0.0f);
        _shader.SetVector4("uColor", color); DrawQuadVertices(x, y, w, h);
    }

    private void DrawTexturedQuad(float x, float y, float w, float h, Texture2D tex, Vector4 tint)
    {
        tex.Bind(TextureUnit.Texture0);
        _shader!.SetFloat("uUseTexture", 1.0f); _shader.SetFloat("uChromaTolerance", 0.0f); _shader.SetFloat("uDesaturate", 0.0f);
        _shader.SetVector4("uColor", tint); DrawQuadVertices(x, y, w, h);
    }

    private void DrawQuadVertices(float x, float y, float w, float h)
    {
        float[] verts = [x, y, 0f, 0f, x + w, y, 1f, 0f, x + w, y + h, 1f, 1f, x, y, 0f, 0f, x + w, y + h, 1f, 1f, x, y + h, 0f, 1f];
        GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
    }
}
