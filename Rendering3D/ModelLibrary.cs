using Coraline.Core;
using Coraline.OpenGLCore;

namespace Coraline.Rendering;

public sealed class ModelLibrary : IDisposable
{
    private readonly Dictionary<string, ModelMesh?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public int LoadedModelCount => _cache.Values.Count(m => m is not null);

    public void Preload(params string[] fileNames)
    {
        foreach (var file in fileNames)
        {
            TryGet(file);
        }
    }

    public ModelMesh? TryGet(string? fileName)
    {
        if (_disposed || string.IsNullOrWhiteSpace(fileName)) return null;
        if (_cache.TryGetValue(fileName, out var cached)) return cached;

        var mesh = ModelMesh.TryLoad(fileName);
        _cache[fileName] = mesh;
        return mesh;
    }

    public static string? ResolveModelFile(EntityRenderState entity) =>
        ResolveModelFile(entity, WorldMood.RealBoring);

    public static string? ResolveModelFile(EntityRenderState entity, WorldMood mood)
    {
        var isMonster = mood is WorldMood.OtherNightmare or WorldMood.SpiderWebWorld
            || entity.StateTag.Contains("Monster", StringComparison.OrdinalIgnoreCase)
            || entity.StateTag.Contains("Alert", StringComparison.OrdinalIgnoreCase);

        return entity.Type switch
        {
            EntityType.Player => StoryModelManifest.Coraline,
            EntityType.Guard => ResolveGuardMonsterModel(entity),
            EntityType.RealMom => StoryModelManifest.RealMom,
            EntityType.RealDad => StoryModelManifest.RealDad,
            EntityType.OtherMom => isMonster ? StoryModelManifest.OtherMomMonster : StoryModelManifest.OtherMom,
            EntityType.OtherDad => isMonster ? StoryModelManifest.OtherDadMonster : StoryModelManifest.OtherDad,
            EntityType.SpiderBeldam => ResolveSpiderBeldamFile(),
            EntityType.FeastTable => StoryModelManifest.Cake,
            EntityType.ButtonProp => StoryModelManifest.Buttons,
            _ => null
        };
    }

    private static string ResolveSpiderBeldamFile() =>
        File.Exists(ModelLoader.ResolveAssetPath("spider_beldam.glb"))
            ? "spider_beldam.glb"
            : StoryModelManifest.OtherMomMonster;

    private static string ResolveGuardMonsterModel(EntityRenderState entity)
    {
        if (entity.StateTag.Contains("Mom", StringComparison.OrdinalIgnoreCase)) return StoryModelManifest.OtherMomMonster;
        if (entity.StateTag.Contains("Dad", StringComparison.OrdinalIgnoreCase)) return StoryModelManifest.OtherDadMonster;
        return entity.EntityId % 2 == 0 ? StoryModelManifest.OtherDadMonster : StoryModelManifest.OtherMomMonster;
    }

    public static (float AnimMode, float ArmFoldRad) ResolveAnimConfig(EntityRenderState entity, WorldMood mood)
    {
        var isMonster = mood is WorldMood.OtherNightmare or WorldMood.SpiderWebWorld
            || entity.StateTag.Contains("Monster", StringComparison.OrdinalIgnoreCase)
            || entity.StateTag.Contains("Alert", StringComparison.OrdinalIgnoreCase);

        return entity.Type switch
        {
            EntityType.Player or EntityType.RealMom or EntityType.RealDad => (2.0f, 1.08f),
            EntityType.OtherMom or EntityType.OtherDad => isMonster ? (3.0f, 0.62f) : (2.0f, 1.08f),
            EntityType.Guard or EntityType.SpiderBeldam => (3.0f, 0.62f),
            _ => (0.0f, 0.0f)
        };
    }

    public static (float TargetSize, bool ScaleByHeight) ResolveRenderSpec(EntityType type) => type switch
    {
        EntityType.Player => (1.42f, true),
        EntityType.Guard or EntityType.SpiderBeldam => (1.78f, true),
        EntityType.RealMom or EntityType.RealDad or EntityType.OtherMom or EntityType.OtherDad => (1.65f, true),
        EntityType.FeastTable => (0.95f, false),
        EntityType.ButtonProp => (0.55f, false),
        _ => (1.0f, true)
    };

    public void Dispose()
    {
        if (_disposed) return;

        foreach (var mesh in _cache.Values)
        {
            mesh?.Dispose();
        }
        _cache.Clear();
        _disposed = true;
    }
}
