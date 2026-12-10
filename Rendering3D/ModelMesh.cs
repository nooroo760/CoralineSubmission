using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.OpenGLCore;

public sealed class ModelMesh : IDisposable
{
    private readonly record struct SubMeshGpu(int Vao, int Vbo, int Ebo, int IndexCount, Vector4 BaseColor, int TextureIndex);

    private readonly List<SubMeshGpu> _subMeshes = [];
    private readonly List<Texture2D> _textures = [];
    private bool _disposed;

    public Vector3 MinBounds { get; }
    public Vector3 MaxBounds { get; }
    public int SubMeshCount => _subMeshes.Count;
    public int TextureCount => _textures.Count;

    public ModelMesh(ModelData data)
    {
        MinBounds = data.MinBounds;
        MaxBounds = data.MaxBounds;

        foreach (var tex in data.Textures)
        {
            _textures.Add(new Texture2D(tex));
        }

        foreach (var sub in data.SubMeshes)
        {
            _subMeshes.Add(UploadSubMesh(sub));
        }
    }

    public static ModelMesh? TryLoad(string fileName)
    {
        var path = ModelLoader.ResolveAssetPath(fileName);
        return ModelLoader.TryLoadData(path, out var data) && data is not null ? new ModelMesh(data) : null;
    }

    public Matrix4 ComputeNormalizedTransform(
        Vector3 worldPos,
        float targetSize,
        float yawRad = 0f,
        bool scaleByHeight = true)
    {
        var size = MaxBounds - MinBounds;
        var referenceDim = scaleByHeight ? size.Y : MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        var scale = referenceDim > 0.0001f ? targetSize / referenceDim : 1f;
        var centerX = (MinBounds.X + MaxBounds.X) * 0.5f;
        var centerZ = (MinBounds.Z + MaxBounds.Z) * 0.5f;

        return Matrix4.CreateTranslation(-centerX, -MinBounds.Y, -centerZ)
            * Matrix4.CreateScale(scale)
            * Matrix4.CreateRotationY(yawRad)
            * Matrix4.CreateTranslation(worldPos);
    }

    public void Draw(ShaderProgram shader, Matrix4 modelMatrix, Vector4? tintOverride = null) =>
        Draw(shader, modelMatrix, tintOverride, Vector4.Zero, 0.0f);

    public void Draw(ShaderProgram shader, Matrix4 modelMatrix, Vector4? tintOverride, Vector4 charAnim, float armFoldRad)
    {
        if (_disposed) return;

        var tint = tintOverride ?? Vector4.One;
        var centerX = (MinBounds.X + MaxBounds.X) * 0.5f;
        var height = MathF.Max(0.001f, MaxBounds.Y - MinBounds.Y);
        shader.SetMatrix4("uModel", modelMatrix);
        shader.SetBool("uFlipX", false);
        shader.SetFloat("uChromaTolerance", 0.0f);
        shader.SetVector4("uUvRect", new Vector4(0f, 0f, 1f, 1f));
        shader.SetVector4("uCharAnim", charAnim);
        shader.SetVector4("uCharBounds", new Vector4(centerX, MinBounds.Y, height, armFoldRad));

        foreach (var sub in _subMeshes)
        {
            var hasTex = sub.TextureIndex >= 0 && sub.TextureIndex < _textures.Count;
            if (hasTex) _textures[sub.TextureIndex].Bind(TextureUnit.Texture0);

            shader.SetBool("uUseTexture", hasTex);
            shader.SetVector4("uBaseColor", sub.BaseColor * tint);
            GL.BindVertexArray(sub.Vao);
            GL.DrawElements(PrimitiveType.Triangles, sub.IndexCount, DrawElementsType.UnsignedInt, 0);
        }

        GL.BindVertexArray(0);
        shader.SetBool("uUseTexture", false);
        shader.SetVector4("uCharAnim", Vector4.Zero);
        shader.SetVector4("uCharBounds", Vector4.Zero);
    }

    public void Dispose()
    {
        if (_disposed) return;

        foreach (var sub in _subMeshes)
        {
            if (sub.Ebo != 0) GL.DeleteBuffer(sub.Ebo);
            if (sub.Vbo != 0) GL.DeleteBuffer(sub.Vbo);
            if (sub.Vao != 0) GL.DeleteVertexArray(sub.Vao);
        }
        _subMeshes.Clear();

        foreach (var tex in _textures)
        {
            tex.Dispose();
        }
        _textures.Clear();
        _disposed = true;
    }

    private static SubMeshGpu UploadSubMesh(ModelSubMeshData sub)
    {
        var vao = GL.GenVertexArray();
        var vbo = GL.GenBuffer();
        var ebo = GL.GenBuffer();

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, sub.Vertices.Length * sizeof(float), sub.Vertices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, sub.Indices.Length * sizeof(uint), sub.Indices, BufferUsageHint.StaticDraw);

        const int stride = PrimitiveMeshData.FloatsPerVertex * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
        GL.BindVertexArray(0);

        return new SubMeshGpu(vao, vbo, ebo, sub.Indices.Length, sub.BaseColor, sub.TextureIndex);
    }
}
