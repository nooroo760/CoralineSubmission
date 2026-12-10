using Coraline.Core;
using OpenTK.Mathematics;
using SharpGLTF.Schema2;
using StbImageSharp;
using SysVec2 = System.Numerics.Vector2;
using SysVec3 = System.Numerics.Vector3;
using SysVec4 = System.Numerics.Vector4;
using SysMat4 = System.Numerics.Matrix4x4;

namespace Coraline.OpenGLCore;

public sealed record ModelSubMeshData(
    float[] Vertices,
    uint[] Indices,
    Vector4 BaseColor,
    int TextureIndex
);

public sealed record ModelData(
    IReadOnlyList<ModelSubMeshData> SubMeshes,
    IReadOnlyList<DecodedTextureData> Textures,
    Vector3 MinBounds,
    Vector3 MaxBounds
)
{
    public Vector3 Size => MaxBounds - MinBounds;
    public int TotalTriangles => SubMeshes.Sum(s => s.Indices.Length / 3);
}

public static class ModelLoader
{
    public static string ResolveAssetPath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Assets", "Models", fileName);

    public static bool TryLoadData(string filePath, out ModelData? data)
    {
        if (!File.Exists(filePath))
        {
            data = null;
            return false;
        }

        data = LoadData(filePath);
        return true;
    }

    public static ModelData LoadData(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Model asset not found: {filePath}", filePath);
        }

        var root = ModelRoot.Load(filePath);
        var textures = new List<DecodedTextureData>();
        var imageToTexIdx = new Dictionary<int, int>();
        var subMeshes = new List<ModelSubMeshData>();
        var minB = new Vector3(float.MaxValue);
        var maxB = new Vector3(float.MinValue);

        var roots = root.DefaultScene?.VisualChildren ?? (IEnumerable<Node>)root.LogicalNodes.Where(n => n.VisualParent is null);
        foreach (var node in roots)
        {
            TraverseNode(node, SysMat4.Identity, textures, imageToTexIdx, subMeshes, ref minB, ref maxB);
        }

        if (subMeshes.Count == 0)
        {
            minB = Vector3.Zero;
            maxB = Vector3.Zero;
        }

        return new ModelData(subMeshes, textures, minB, maxB);
    }

    private static void TraverseNode(
        Node node,
        SysMat4 parentWorld,
        List<DecodedTextureData> textures,
        Dictionary<int, int> imageToTexIdx,
        List<ModelSubMeshData> subMeshes,
        ref Vector3 minB,
        ref Vector3 maxB)
    {
        var world = node.LocalMatrix * parentWorld;
        if (node.Mesh is not null)
        {
            foreach (var prim in node.Mesh.Primitives)
            {
                var sub = ExtractPrimitive(prim, world, textures, imageToTexIdx, ref minB, ref maxB);
                if (sub is not null) subMeshes.Add(sub);
            }
        }

        foreach (var child in node.VisualChildren)
        {
            TraverseNode(child, world, textures, imageToTexIdx, subMeshes, ref minB, ref maxB);
        }
    }

    private static ModelSubMeshData? ExtractPrimitive(
        MeshPrimitive prim,
        SysMat4 world,
        List<DecodedTextureData> textures,
        Dictionary<int, int> imageToTexIdx,
        ref Vector3 minB,
        ref Vector3 maxB)
    {
        var posAcc = prim.GetVertexAccessor("POSITION");
        if (posAcc is null) return null;

        var positions = posAcc.AsVector3Array();
        var normals = prim.GetVertexAccessor("NORMAL")?.AsVector3Array();
        var uvs = prim.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array();
        var indices = prim.GetTriangleIndices().SelectMany(t => new[] { (uint)t.A, (uint)t.B, (uint)t.C }).ToArray();
        if (indices.Length == 0 || positions.Count == 0) return null;

        var verts = new float[positions.Count * PrimitiveMeshData.FloatsPerVertex];
        for (var i = 0; i < positions.Count; i++)
        {
            var wp = SysVec3.Transform(positions[i], world);
            var nRaw = normals is not null ? normals[i] : SysVec3.UnitY;
            var wn = SysVec3.TransformNormal(nRaw, world);
            var nLen = wn.Length();
            wn = nLen > 0.0001f ? wn / nLen : SysVec3.UnitY;
            var uv = uvs is not null ? uvs[i] : SysVec2.Zero;

            var o = i * PrimitiveMeshData.FloatsPerVertex;
            verts[o] = wp.X; verts[o + 1] = wp.Y; verts[o + 2] = wp.Z;
            verts[o + 3] = wn.X; verts[o + 4] = wn.Y; verts[o + 5] = wn.Z;
            verts[o + 6] = uv.X; verts[o + 7] = uv.Y;

            minB = Vector3.ComponentMin(minB, new Vector3(wp.X, wp.Y, wp.Z));
            maxB = Vector3.ComponentMax(maxB, new Vector3(wp.X, wp.Y, wp.Z));
        }

        var (baseColor, texIndex) = ExtractMaterial(prim.Material, textures, imageToTexIdx);
        return new ModelSubMeshData(verts, indices, baseColor, texIndex);
    }

    private static (Vector4 Color, int TextureIndex) ExtractMaterial(
        Material? material,
        List<DecodedTextureData> textures,
        Dictionary<int, int> imageToTexIdx)
    {
        var baseCol = Vector4.One;
        var texIdx = -1;
        if (material is null) return (baseCol, texIdx);

        var channel = material.FindChannel("BaseColor");
        if (channel is not null)
        {
            var c = channel.Value.Color;
            baseCol = new Vector4(c.X, c.Y, c.Z, c.W);
            var img = channel.Value.Texture?.PrimaryImage;
            if (img is not null && !imageToTexIdx.TryGetValue(img.LogicalIndex, out texIdx))
            {
                texIdx = DecodeEmbeddedTexture(img, textures);
                if (texIdx >= 0) imageToTexIdx[img.LogicalIndex] = texIdx;
            }
        }

        return (baseCol, texIdx);
    }

    private static int DecodeEmbeddedTexture(Image img, List<DecodedTextureData> textures)
    {
        var bytes = img.Content.Content;
        if (bytes.IsEmpty) return -1;

        StbImage.stbi_set_flip_vertically_on_load(0);
        var decoded = ImageResult.FromMemory(bytes.ToArray(), ColorComponents.RedGreenBlueAlpha);
        textures.Add(new DecodedTextureData(decoded.Width, decoded.Height, decoded.Data));
        return textures.Count - 1;
    }
}
