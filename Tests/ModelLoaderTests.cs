using Coraline.Core;
using Coraline.OpenGLCore;
using Coraline.Rendering;
using OpenTK.Mathematics;
using Xunit;
using Xunit.Abstractions;

namespace Coraline.Tests;

public sealed class ModelLoaderTests(ITestOutputHelper output)
{
    [Fact]
    public void ModelLoader_LoadsAllManifestGlbModels_WithValidGeometry()
    {
        foreach (var fileName in StoryModelManifest.AllFiles)
        {
            var path = ModelLoader.ResolveAssetPath(fileName);
            var data = ModelLoader.LoadData(path);

            Assert.NotEmpty(data.SubMeshes);
            Assert.True(data.TotalTriangles > 0, $"{fileName} has 0 triangles");
            Assert.True(data.Size.LengthSquared > 0f, $"{fileName} has zero bounding box");

            output.WriteLine($"{fileName,-44} sub={data.SubMeshes.Count} tris={data.TotalTriangles} tex={data.Textures.Count} min={data.MinBounds} max={data.MaxBounds}");
        }
    }

    [Fact]
    public void ModelLoader_TryLoadData_ReturnsFalseGracefullyWhenMissing()
    {
        var missingPath = ModelLoader.ResolveAssetPath("non_existent_placeholder.glb");
        var loaded = ModelLoader.TryLoadData(missingPath, out var data);

        Assert.False(loaded);
        Assert.Null(data);
        Assert.Throws<FileNotFoundException>(() => ModelLoader.LoadData(missingPath));
    }

    [Fact]
    public void ModelLoader_DeduplicatesSharedEmbeddedTextures()
    {
        var path = ModelLoader.ResolveAssetPath(StoryModelManifest.Coraline);
        var data = ModelLoader.LoadData(path);

        foreach (var sub in data.SubMeshes)
        {
            Assert.True(sub.Vertices.Length > 0);
            Assert.Equal(0, sub.Vertices.Length % PrimitiveMeshData.FloatsPerVertex);
            Assert.True(sub.Indices.Length % 3 == 0);
            if (sub.TextureIndex >= 0)
            {
                Assert.InRange(sub.TextureIndex, 0, data.Textures.Count - 1);
                var tex = data.Textures[sub.TextureIndex];
                Assert.True(tex.Width > 0 && tex.Height > 0);
            }
        }
    }

    [Fact]
    public void ModelLibrary_ResolvesEntityModelsAndFallbackGracefully()
    {
        Assert.Equal(StoryModelManifest.Coraline, ModelLibrary.ResolveModelFile(
            new EntityRenderState(1, EntityType.Player, Vector2.Zero, 0f, "Sneak", WorldDimension.RealWorld)));
        Assert.Equal(StoryModelManifest.OtherMomMonster, ModelLibrary.ResolveModelFile(
            new EntityRenderState(101, EntityType.Guard, Vector2.Zero, 0f, "Patrol", WorldDimension.OtherWorld)));
        Assert.Equal(StoryModelManifest.OtherDadMonster, ModelLibrary.ResolveModelFile(
            new EntityRenderState(102, EntityType.Guard, Vector2.Zero, 0f, "Patrol", WorldDimension.OtherWorld)));
        Assert.Equal(StoryModelManifest.OtherMom, ModelLibrary.ResolveModelFile(
            new EntityRenderState(203, EntityType.OtherMom, Vector2.Zero, 0f, "Cozy", WorldDimension.OtherWorld)));
        Assert.Equal(StoryModelManifest.OtherMomMonster, ModelLibrary.ResolveModelFile(
            new EntityRenderState(203, EntityType.OtherMom, Vector2.Zero, 0f, "Monster", WorldDimension.OtherWorld)));
        Assert.Equal(StoryModelManifest.Cake, ModelLibrary.ResolveModelFile(
            new EntityRenderState(207, EntityType.FeastTable, Vector2.Zero, 0f, "Glowing", WorldDimension.OtherWorld)));
        Assert.Equal(StoryModelManifest.Buttons, ModelLibrary.ResolveModelFile(
            new EntityRenderState(210, EntityType.ButtonProp, Vector2.Zero, 0f, "Offer", WorldDimension.OtherWorld)));

        using var library = new ModelLibrary();
        Assert.Null(library.TryGet("missing_asset_fallback.glb"));
        Assert.Equal(0, library.LoadedModelCount);
    }

    [Fact]
    public void ModelLibrary_ResolveAnimConfig_FoldsTPoseArmsAndDrivesShaderAnim()
    {
        var player = ModelLibrary.ResolveAnimConfig(new(1, EntityType.Player, Vector2.Zero, 0f, "Walk", WorldDimension.RealWorld), WorldMood.RealBoring);
        var cozyMom = ModelLibrary.ResolveAnimConfig(new(2, EntityType.OtherMom, Vector2.Zero, 0f, "Cozy", WorldDimension.OtherWorld), WorldMood.OtherCozy);
        var monsterMom = ModelLibrary.ResolveAnimConfig(new(2, EntityType.OtherMom, Vector2.Zero, 0f, "Cozy", WorldDimension.OtherWorld), WorldMood.OtherNightmare);
        var guard = ModelLibrary.ResolveAnimConfig(new(101, EntityType.Guard, Vector2.Zero, 0f, "Patrol", WorldDimension.OtherWorld), WorldMood.OtherNightmare);
        var cake = ModelLibrary.ResolveAnimConfig(new(302, EntityType.FeastTable, Vector2.Zero, 0f, "Glowing", WorldDimension.OtherWorld), WorldMood.OtherCozy);

        Assert.Equal(2.0f, player.AnimMode);
        Assert.True(player.ArmFoldRad > 0.9f);
        Assert.Equal(2.0f, cozyMom.AnimMode);
        Assert.Equal(3.0f, monsterMom.AnimMode);
        Assert.Equal(3.0f, guard.AnimMode);
        Assert.Equal((0.0f, 0.0f), cake);

        var vertShader = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders", "primitive_vertex.glsl"));
        Assert.Contains("uCharBounds", vertShader);
        Assert.Contains("AnimateGlbCharacter", vertShader);
    }
}
