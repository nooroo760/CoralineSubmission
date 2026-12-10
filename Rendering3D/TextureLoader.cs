using OpenTK.Graphics.OpenGL4;
using StbImageSharp;

namespace Coraline.OpenGLCore;

public readonly record struct DecodedTextureData(int Width, int Height, byte[] RgbaBytes);

public static class TextureLoader
{
    public static string ResolveAssetPath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Assets", "Textures", fileName);

    public static DecodedTextureData DecodeImage(string filePath, float exteriorCutoutTolerance = 0f)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Texture asset not found: {filePath}", filePath);
        }

        StbImage.stbi_set_flip_vertically_on_load(1);
        using var stream = File.OpenRead(filePath);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        if (exteriorCutoutTolerance > 0f)
            StripExteriorBackground(image.Data, image.Width, image.Height, exteriorCutoutTolerance);
        return new DecodedTextureData(image.Width, image.Height, image.Data);
    }

    public static void StripExteriorBackground(byte[] rgba, int width, int height, float tolerance)
    {
        if (width < 4 || height < 4) return;
        var sampleIdx = (2 * width + 2) * 4;
        var (bgR, bgG, bgB) = (rgba[sampleIdx] / 255f, rgba[sampleIdx + 1] / 255f, rgba[sampleIdx + 2] / 255f);
        var tolSq = tolerance * tolerance;
        var visited = new bool[width * height];
        var queue = new Queue<int>(width * 2 + height * 2);

        void TrySeed(int idx)
        {
            if (visited[idx]) return;
            var p = idx * 4;
            var dr = rgba[p] / 255f - bgR;
            var dg = rgba[p + 1] / 255f - bgG;
            var db = rgba[p + 2] / 255f - bgB;
            if (dr * dr + dg * dg + db * db <= tolSq)
            {
                visited[idx] = true;
                queue.Enqueue(idx);
            }
        }

        for (var x = 0; x < width; x++) { TrySeed(x); TrySeed((height - 1) * width + x); }
        for (var y = 1; y < height - 1; y++) { TrySeed(y * width); TrySeed(y * width + width - 1); }

        while (queue.Count > 0)
        {
            var idx = queue.Dequeue();
            rgba[idx * 4 + 3] = 0;
            var x = idx % width;
            var y = idx / width;
            if (x > 0) TrySeed(idx - 1);
            if (x + 1 < width) TrySeed(idx + 1);
            if (y > 0) TrySeed(idx - width);
            if (y + 1 < height) TrySeed(idx + width);
        }
    }

    public static Texture2D Load(string fileName, float exteriorCutoutTolerance = 0f) =>
        new(ResolveAssetPath(fileName), exteriorCutoutTolerance);
}

public sealed class Texture2D : IDisposable
{
    private bool _disposed;

    public int Handle { get; private set; }
    public int Width { get; }
    public int Height { get; }

    public Texture2D(string filePath, float exteriorCutoutTolerance = 0f)
        : this(TextureLoader.DecodeImage(filePath, exteriorCutoutTolerance))
    {
    }

    public Texture2D(DecodedTextureData decoded)
    {
        Width = decoded.Width;
        Height = decoded.Height;

        Handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, Handle);
        GL.TexImage2D(
            TextureTarget.Texture2D,
            0,
            PixelInternalFormat.Rgba,
            decoded.Width,
            decoded.Height,
            0,
            PixelFormat.Rgba,
            PixelType.UnsignedByte,
            decoded.RgbaBytes);

        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }

    public void Bind(TextureUnit unit = TextureUnit.Texture0)
    {
        GL.ActiveTexture(unit);
        GL.BindTexture(TextureTarget.Texture2D, Handle);
    }

    public void Dispose()
    {
        if (_disposed) return;

        if (Handle != 0)
        {
            GL.DeleteTexture(Handle);
            Handle = 0;
        }

        _disposed = true;
    }
}
