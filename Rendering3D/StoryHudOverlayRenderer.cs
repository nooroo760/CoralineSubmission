using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct StoryHudBannerLayout(
    bool ShowTitleMenu,
    string ChapterLabel,
    string ObjectiveText,
    string ActionPrompt,
    Vector4 AccentColor
);

public sealed class StoryHudOverlayRenderer : IDisposable
{
    private ShaderProgram? _shader;
    private Texture2D? _titleTex, _bannerTex, _promptTex;
    private string _bannerKey = string.Empty, _promptKey = string.Empty;
    private int _vao, _vbo;
    private bool _disposed;

    public static StoryHudBannerLayout ComputeBannerLayout(RenderSnapshot snapshot, GamePlayMode mode)
    {
        if (mode == GamePlayMode.TitleScreen)
        {
            return new StoryHudBannerLayout(
                true, "CORALINE", "SELECT MODE TO BEGIN",
                "[1] STORY MODE   |   [2] CLASSIC STEALTH", new Vector4(0.95f, 0.78f, 0.34f, 1f));
        }

        var chapter = mode == GamePlayMode.ClassicStealth
            ? "CLASSIC STEALTH"
            : FormatStoryChapter(snapshot.CurrentPhase);

        var objective = mode == GamePlayMode.ClassicStealth
            ? (snapshot.CollectedEyes >= 3 ? "DOOR UNLOCKED! HOLD E TO ESCAPE" : $"FIND 3 GHOST EYES ({snapshot.CollectedEyes}/3)")
            : (string.IsNullOrWhiteSpace(snapshot.ObjectiveHint) ? "EXPLORE THE HOUSE (E)" : snapshot.ObjectiveHint);

        var prompt = snapshot.IsGameOver
            ? (mode == GamePlayMode.StoryMode && snapshot.CurrentPhase is StoryPhase.NightmareHunt or StoryPhase.SpiderBossEscape
                ? "[R] RETRY ACT   |   [M] MENU" : "[R] RETRY   |   [M] MENU")
            : snapshot.IsGameWon ? "[R] PLAY AGAIN   |   [M] MENU"
            : WaypointGuidanceHelper.ResolveInteractionPrompt(snapshot, mode);

        var accent = snapshot.ActiveMood switch
        {
            WorldMood.OtherCozy => new Vector4(0.32f, 0.94f, 0.78f, 1f),
            WorldMood.OtherNightmare => new Vector4(0.95f, 0.36f, 0.44f, 1f),
            WorldMood.SpiderWebWorld => new Vector4(0.96f, 0.24f, 0.54f, 1f),
            _ => new Vector4(0.94f, 0.78f, 0.36f, 1f)
        };
        return new StoryHudBannerLayout(false, chapter, objective, prompt, accent);
    }

    public static string FormatStoryChapter(StoryPhase phase) => phase switch
    {
        StoryPhase.RealWorldIntro => "ACT 1: REAL WORLD",
        StoryPhase.TunnelToOther => "ACT 1: GLITTERY TUNNEL",
        StoryPhase.OtherWorldCozy => "ACT 2: COZY OTHER WORLD",
        StoryPhase.SleepToReal => "ACT 2: SLEEP RETURN",
        StoryPhase.RealWorldReturn => "ACT 3: DOOR CALLING",
        StoryPhase.ButtonOffer => "ACT 3: BUTTON OFFER",
        StoryPhase.NightmareHunt => "ACT 4: GHOST EYES HUNT",
        StoryPhase.SpiderBossEscape => "ACT 5: SPIDER LAIR",
        StoryPhase.Victory => "EPILOGUE: ESCAPED",
        _ => "STORY MODE"
    };

    public static DecodedTextureData RenderTitleMenuTexture()
    {
        const int w = 560, h = 240;
        var rgba = new byte[w * h * 4];
        BitmapTextRasterizer.DrawText(rgba, w, h, "CORALINE: OTHER WORLD", 32, 22, 3, new Vector4(0.96f, 0.80f, 0.34f, 1f));
        BitmapTextRasterizer.DrawText(rgba, w, h, "[1] STORY MODE (5-ACT)", 48, 86, 2, new Vector4(0.34f, 0.96f, 0.78f, 1f));
        BitmapTextRasterizer.DrawText(rgba, w, h, "PARENTS, TUNNEL, HUNT & BOSS", 68, 110, 2, new Vector4(0.82f, 0.84f, 0.92f, 1f));
        BitmapTextRasterizer.DrawText(rgba, w, h, "[2] CLASSIC STEALTH", 48, 150, 2, new Vector4(0.42f, 0.78f, 0.98f, 1f));
        BitmapTextRasterizer.DrawText(rgba, w, h, "WASD MOVE  E ACT  Q NOISE  TAB", 48, 204, 2, new Vector4(0.76f, 0.74f, 0.84f, 1f));
        return new DecodedTextureData(w, h, rgba);
    }

    public static DecodedTextureData RenderBannerTexture(StoryHudBannerLayout layout)
    {
        const int w = 680, h = 84;
        var rgba = new byte[w * h * 4];
        BitmapTextRasterizer.DrawText(rgba, w, h, layout.ChapterLabel, 14, 8, 2, layout.AccentColor);
        var wrapped = BitmapTextRasterizer.WrapWords(layout.ObjectiveText, 53);
        for (var i = 0; i < Math.Min(2, wrapped.Count); i++)
            BitmapTextRasterizer.DrawText(rgba, w, h, wrapped[i], 14, 34 + i * 22, 2, new Vector4(0.95f, 0.95f, 0.96f, 1f));
        return new DecodedTextureData(w, h, rgba);
    }

    public static DecodedTextureData RenderPromptTexture(string prompt)
    {
        const int w = 520, h = 38;
        var rgba = new byte[w * h * 4];
        var x = Math.Max(14, (w - prompt.Length * 12) / 2);
        BitmapTextRasterizer.DrawText(rgba, w, h, prompt, x, 12, 2, new Vector4(0.98f, 0.88f, 0.36f, 1f));
        return new DecodedTextureData(w, h, rgba);
    }

    public void Initialize()
    {
        var shaderDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders");
        _shader = new ShaderProgram(Path.Combine(shaderDir, "hud_vertex.glsl"), Path.Combine(shaderDir, "hud_fragment.glsl"));
        _titleTex = new Texture2D(RenderTitleMenuTexture());
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, 6 * 4 * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
        GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
        GL.BindVertexArray(0);
    }

    public void Render(RenderSnapshot snapshot, GamePlayMode mode)
    {
        if (_shader is null || _disposed) return;
        var layout = ComputeBannerLayout(snapshot, mode);

        GL.Disable(EnableCap.DepthTest); GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _shader.Use();
        var texLoc = GL.GetUniformLocation(_shader.Handle, "uHudTexture");
        if (texLoc != -1) GL.Uniform1(texLoc, 0);

        if (layout.ShowTitleMenu)
        {
            DrawSolidQuad(-1f, -1f, 2f, 2f, new Vector4(0.03f, 0.04f, 0.08f, 0.78f));
            DrawSolidQuad(-0.62f, -0.46f, 1.24f, 0.92f, layout.AccentColor with { W = 0.92f });
            DrawSolidQuad(-0.605f, -0.44f, 1.21f, 0.88f, new Vector4(0.06f, 0.07f, 0.13f, 0.96f));
            if (_titleTex is not null) DrawTexturedQuad(-0.58f, -0.40f, 1.16f, 0.80f, _titleTex);
        }
        else
        {
            EnsureBannerTextures(layout);
            DrawSolidQuad(-0.97f, 0.54f, 1.38f, 0.21f, layout.AccentColor with { W = 0.78f });
            DrawSolidQuad(-0.96f, 0.55f, 1.36f, 0.19f, new Vector4(0.05f, 0.06f, 0.11f, 0.86f));
            if (_bannerTex is not null) DrawTexturedQuad(-0.95f, 0.555f, 1.34f, 0.18f, _bannerTex);

            if (!string.IsNullOrEmpty(layout.ActionPrompt) && _promptTex is not null)
            {
                DrawSolidQuad(-0.46f, -0.58f, 0.92f, 0.15f, layout.AccentColor with { W = 0.92f });
                DrawSolidQuad(-0.45f, -0.565f, 0.90f, 0.12f, new Vector4(0.06f, 0.06f, 0.12f, 0.94f));
                DrawTexturedQuad(-0.43f, -0.555f, 0.86f, 0.10f, _promptTex);
            }
        }

        GL.BindVertexArray(0); GL.Disable(EnableCap.Blend); GL.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_vbo != 0) GL.DeleteBuffer(_vbo); if (_vao != 0) GL.DeleteVertexArray(_vao);
        _titleTex?.Dispose(); _bannerTex?.Dispose(); _promptTex?.Dispose(); _shader?.Dispose();
        _vbo = 0; _vao = 0; _disposed = true;
    }

    private void EnsureBannerTextures(StoryHudBannerLayout layout)
    {
        var bKey = $"{layout.ChapterLabel}|{layout.ObjectiveText}|{layout.AccentColor}";
        if (_bannerTex is null || !string.Equals(bKey, _bannerKey, StringComparison.Ordinal))
        {
            _bannerTex?.Dispose(); _bannerTex = new Texture2D(RenderBannerTexture(layout)); _bannerKey = bKey;
        }
        if (string.IsNullOrEmpty(layout.ActionPrompt)) return;
        if (_promptTex is null || !string.Equals(layout.ActionPrompt, _promptKey, StringComparison.Ordinal))
        {
            _promptTex?.Dispose(); _promptTex = new Texture2D(RenderPromptTexture(layout.ActionPrompt)); _promptKey = layout.ActionPrompt;
        }
    }

    private void DrawSolidQuad(float x, float y, float w, float h, Vector4 color) { _shader!.SetFloat("uUseTexture", 0f); _shader.SetFloat("uChromaTolerance", 0f); _shader.SetFloat("uDesaturate", 0f); _shader.SetVector4("uColor", color); DrawQuad(x, y, w, h); }
    private void DrawTexturedQuad(float x, float y, float w, float h, Texture2D tex) { tex.Bind(TextureUnit.Texture0); _shader!.SetFloat("uUseTexture", 1f); _shader.SetFloat("uChromaTolerance", 0f); _shader.SetFloat("uDesaturate", 0f); _shader.SetVector4("uColor", Vector4.One); DrawQuad(x, y, w, h); }
    private void DrawQuad(float x, float y, float w, float h)
    {
        float[] v = [x, y, 0f, 0f, x + w, y, 1f, 0f, x + w, y + h, 1f, 1f, x, y, 0f, 0f, x + w, y + h, 1f, 1f, x, y + h, 0f, 1f];
        GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, v.Length * sizeof(float), v); GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
    }
}
