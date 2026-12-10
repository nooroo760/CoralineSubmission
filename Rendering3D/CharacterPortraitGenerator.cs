using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public static class CharacterPortraitGenerator
{
    public const int PortraitSize = 128;

    public static DecodedTextureData GenerateFor(DialoguePortraitKind kind)
    {
        var (modelFile, bgTop, bgBottom, rim) = ResolveSpec(kind);
        var rgba = new byte[PortraitSize * PortraitSize * 4];
        var zBuf = new float[PortraitSize * PortraitSize];
        Array.Fill(zBuf, float.NegativeInfinity);

        PaintBackdrop(rgba, bgTop, bgBottom, rim);

        var path = ModelLoader.ResolveAssetPath(modelFile);
        if (!ModelLoader.TryLoadData(path, out var model) || model is null || model.SubMeshes.Count == 0)
            return new DecodedTextureData(PortraitSize, PortraitSize, rgba);

        var min = model.MinBounds;
        var max = model.MaxBounds;
        var size = max - min;
        if (size.Y <= 0.0001f) return new DecodedTextureData(PortraitSize, PortraitSize, rgba);

        // Frame upper 52% (head & shoulders) centered horizontally
        var focusMinY = min.Y + size.Y * 0.48f;
        var focusMaxY = max.Y + size.Y * 0.04f;
        var spanY = focusMaxY - focusMinY;
        var centerX = (min.X + max.X) * 0.5f;
        var centerZ = (min.Z + max.Z) * 0.5f;
        var shoulderY = min.Y + size.Y * 0.78f;
        var shoulderOffset = MathF.Max(size.X * 0.13f, 0.04f);
        var armFold = kind == DialoguePortraitKind.Beldam ? 0.55f : 1.05f;

        foreach (var sub in model.SubMeshes)
        {
            var tex = sub.TextureIndex >= 0 && sub.TextureIndex < model.Textures.Count ? model.Textures[sub.TextureIndex] : (DecodedTextureData?)null;
            for (var i = 0; i + 2 < sub.Indices.Length; i += 3)
            {
                var v0 = ReadVertex(sub.Vertices, sub.Indices[i], centerX, centerZ, shoulderY, shoulderOffset, armFold);
                var v1 = ReadVertex(sub.Vertices, sub.Indices[i + 1], centerX, centerZ, shoulderY, shoulderOffset, armFold);
                var v2 = ReadVertex(sub.Vertices, sub.Indices[i + 2], centerX, centerZ, shoulderY, shoulderOffset, armFold);
                RasterizeTriangle(rgba, zBuf, v0, v1, v2, centerX, focusMinY, spanY, sub.BaseColor, tex, rim);
            }
        }

        return new DecodedTextureData(PortraitSize, PortraitSize, rgba);
    }

    private static (string ModelFile, Vector3 BgTop, Vector3 BgBottom, Vector3 Rim) ResolveSpec(DialoguePortraitKind kind) => kind switch
    {
        DialoguePortraitKind.Coraline => (StoryModelManifest.Coraline, new(0.14f, 0.28f, 0.48f), new(0.06f, 0.10f, 0.20f), new(0.38f, 0.80f, 0.98f)),
        DialoguePortraitKind.RealMom => (StoryModelManifest.RealMom, new(0.28f, 0.26f, 0.30f), new(0.12f, 0.11f, 0.14f), new(0.78f, 0.72f, 0.66f)),
        DialoguePortraitKind.RealDad => (StoryModelManifest.RealDad, new(0.24f, 0.27f, 0.32f), new(0.10f, 0.12f, 0.16f), new(0.68f, 0.76f, 0.86f)),
        DialoguePortraitKind.OtherMom => (StoryModelManifest.OtherMom, new(0.36f, 0.18f, 0.34f), new(0.14f, 0.07f, 0.18f), new(0.98f, 0.76f, 0.36f)),
        DialoguePortraitKind.OtherDad => (StoryModelManifest.OtherDad, new(0.16f, 0.34f, 0.30f), new(0.07f, 0.14f, 0.14f), new(0.38f, 0.94f, 0.74f)),
        DialoguePortraitKind.Beldam => (StoryModelManifest.OtherMomMonster, new(0.34f, 0.06f, 0.14f), new(0.10f, 0.02f, 0.06f), new(0.98f, 0.24f, 0.42f)),
        _ => (StoryModelManifest.KeyAndStuff, new(0.12f, 0.28f, 0.28f), new(0.05f, 0.10f, 0.14f), new(0.42f, 0.94f, 0.80f))
    };

    private readonly record struct PortraitVertex(Vector3 Pos, Vector3 Normal, Vector2 Uv);

    private static PortraitVertex ReadVertex(float[] verts, uint index, float cx, float cz, float shoulderY, float shoulderOff, float foldRad)
    {
        var o = (int)index * PrimitiveMeshData.FloatsPerVertex;
        var pos = new Vector3(verts[o], verts[o + 1], verts[o + 2]);
        var nrm = new Vector3(verts[o + 3], verts[o + 4], verts[o + 5]);
        var uv = new Vector2(verts[o + 6], verts[o + 7]);

        var dx = pos.X - cx;
        var absX = MathF.Abs(dx);
        if (absX > shoulderOff && pos.Y > shoulderY - shoulderOff * 1.4f)
        {
            var sign = dx >= 0f ? 1f : -1f;
            var pivotX = cx + sign * shoulderOff;
            var weight = Math.Clamp((absX - shoulderOff) / (shoulderOff * 1.1f), 0f, 1f);
            var angle = -sign * foldRad * weight;
            var (c, s) = (MathF.Cos(angle), MathF.Sin(angle));
            var rx = pos.X - pivotX;
            var ry = pos.Y - shoulderY;
            pos.X = pivotX + rx * c - ry * s;
            pos.Y = shoulderY + rx * s + ry * c;
        }
        pos.Z -= cz;
        return new PortraitVertex(pos, nrm, uv);
    }

    private static void RasterizeTriangle(
        byte[] rgba, float[] zBuf, PortraitVertex v0, PortraitVertex v1, PortraitVertex v2,
        float cx, float minY, float spanY, Vector4 baseCol, DecodedTextureData? tex, Vector3 rim)
    {
        var scale = (PortraitSize * 0.88f) / spanY;
        Vector2 Project(Vector3 p) => new(PortraitSize * 0.5f + (p.X - cx) * scale, PortraitSize * 0.06f + (p.Y - minY) * scale);

        var p0 = Project(v0.Pos); var p1 = Project(v1.Pos); var p2 = Project(v2.Pos);
        var area = (p1.X - p0.X) * (p2.Y - p0.Y) - (p1.Y - p0.Y) * (p2.X - p0.X);
        if (MathF.Abs(area) < 0.001f) return;

        var minPx = Math.Clamp((int)MathF.Floor(MathF.Min(p0.X, MathF.Min(p1.X, p2.X))), 2, PortraitSize - 3);
        var maxPx = Math.Clamp((int)MathF.Ceiling(MathF.Max(p0.X, MathF.Max(p1.X, p2.X))), 2, PortraitSize - 3);
        var minPy = Math.Clamp((int)MathF.Floor(MathF.Min(p0.Y, MathF.Min(p1.Y, p2.Y))), 2, PortraitSize - 3);
        var maxPy = Math.Clamp((int)MathF.Ceiling(MathF.Max(p0.Y, MathF.Max(p1.Y, p2.Y))), 2, PortraitSize - 3);
        var invArea = 1f / area;
        var lightDir = Vector3.Normalize(new Vector3(0.28f, 0.42f, 0.86f));

        for (var py = minPy; py <= maxPy; py++)
        {
            for (var px = minPx; px <= maxPx; px++)
            {
                var sample = new Vector2(px + 0.5f, py + 0.5f);
                var w0 = ((p1.X - sample.X) * (p2.Y - sample.Y) - (p1.Y - sample.Y) * (p2.X - sample.X)) * invArea;
                var w1 = ((p2.X - sample.X) * (p0.Y - sample.Y) - (p2.Y - sample.Y) * (p0.X - sample.X)) * invArea;
                var w2 = 1f - w0 - w1;
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;

                var z = w0 * v0.Pos.Z + w1 * v1.Pos.Z + w2 * v2.Pos.Z;
                var idx = py * PortraitSize + px;
                if (z <= zBuf[idx]) continue;

                var col = baseCol;
                if (tex is { Width: > 0, Height: > 0 } t)
                {
                    var uv = w0 * v0.Uv + w1 * v1.Uv + w2 * v2.Uv;
                    var u = uv.X - MathF.Floor(uv.X); var v = uv.Y - MathF.Floor(uv.Y);
                    var ti = (((int)(v * (t.Height - 1))) * t.Width + (int)(u * (t.Width - 1))) * 4;
                    col *= new Vector4(t.RgbaBytes[ti] / 255f, t.RgbaBytes[ti + 1] / 255f, t.RgbaBytes[ti + 2] / 255f, t.RgbaBytes[ti + 3] / 255f);
                }
                if (col.W < 0.2f) continue;

                zBuf[idx] = z;
                var n = Vector3.Normalize(w0 * v0.Normal + w1 * v1.Normal + w2 * v2.Normal);
                var ndotl = 0.46f + 0.58f * MathF.Max(Vector3.Dot(n, lightDir), 0f);
                var rimAmt = MathF.Pow(1f - MathF.Abs(n.Z), 2.2f) * 0.22f;
                var rgb = Vector3.Clamp(col.Xyz * ndotl + rim * rimAmt, Vector3.Zero, Vector3.One);
                var p = idx * 4;
                rgba[p] = (byte)(rgb.X * 255f); rgba[p + 1] = (byte)(rgb.Y * 255f); rgba[p + 2] = (byte)(rgb.Z * 255f); rgba[p + 3] = 255;
            }
        }
    }

    private static void PaintBackdrop(byte[] rgba, Vector3 top, Vector3 bottom, Vector3 rim)
    {
        for (var y = 0; y < PortraitSize; y++)
        {
            var t = y / (float)(PortraitSize - 1);
            for (var x = 0; x < PortraitSize; x++)
            {
                var border = x < 2 || x >= PortraitSize - 2 || y < 2 || y >= PortraitSize - 2;
                var radial = Vector2.Distance(new(x / (float)PortraitSize, t), new(0.5f, 0.58f));
                var glow = Math.Clamp(1f - radial * 1.45f, 0f, 1f) * 0.16f;
                var c = border ? rim * 0.75f : Vector3.Lerp(bottom, top, t) + rim * glow;
                var p = (y * PortraitSize + x) * 4;
                rgba[p] = (byte)(Math.Clamp(c.X, 0f, 1f) * 255f);
                rgba[p + 1] = (byte)(Math.Clamp(c.Y, 0f, 1f) * 255f);
                rgba[p + 2] = (byte)(Math.Clamp(c.Z, 0f, 1f) * 255f);
                rgba[p + 3] = 255;
            }
        }
    }
}
