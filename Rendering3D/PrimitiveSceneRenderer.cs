using Coraline.Core;
using Coraline.OpenGLCore;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public sealed class PrimitiveSceneRenderer : IDisposable
{
    private ShaderProgram? _shader;
    private GpuMesh? _cubeMesh, _planeMesh, _cylinderMesh, _billboardMesh, _characterMesh;
    private Texture2D? _coralineTex, _coralineWalkTex, _beldamTex, _doorTex, _eyeTex;
    private readonly ModelLibrary _models = new();
    private readonly CharacterAnimator _animator = new();
    private float _lastElapsedTime;
    private bool _hasRendered, _disposed;

    public void Initialize()
    {
        _shader = ShaderLoader.Load("primitive_vertex.glsl", "primitive_fragment.glsl");
        _cubeMesh = new GpuMesh(PrimitiveMeshBuilder.CreateCube(1.0f)); _planeMesh = new GpuMesh(PrimitiveMeshBuilder.CreatePlane(1.0f, 1.0f));
        _cylinderMesh = new GpuMesh(PrimitiveMeshBuilder.CreateCylinder(0.34f, 0.55f, 16));
        _billboardMesh = new GpuMesh(PrimitiveMeshBuilder.CreateBillboardQuad(2.4f, 1.8f));
        _characterMesh = new GpuMesh(PrimitiveMeshBuilder.CreateSubdividedQuad(2.4f, 1.8f, 16, 24));
        _coralineTex = TextureLoader.Load("coraline_player.jpg", exteriorCutoutTolerance: 0.14f);
        _coralineWalkTex = TextureLoader.Load("coraline_walk_sheet.png"); _beldamTex = TextureLoader.Load("beldam_enemy.jpg", exteriorCutoutTolerance: 0.14f);
        _doorTex = TextureLoader.Load("small_door.jpg"); _eyeTex = TextureLoader.Load("ui_ghost_eye.jpg");
        _models.Preload(StoryModelManifest.Coraline, StoryModelManifest.RealMom, StoryModelManifest.RealDad, StoryModelManifest.OtherMom, StoryModelManifest.OtherDad, StoryModelManifest.OtherMomMonster, StoryModelManifest.OtherDadMonster, StoryModelManifest.Garden);
    }

    public void Render(RenderSnapshot snapshot, TacticalCamera3D camera, float aspectRatio, float elapsedTime = 0f)
    {
        if (_shader is null) return;

        var deltaTime = _hasRendered ? Math.Clamp(elapsedTime - _lastElapsedTime, 0f, 0.1f) : 0.016f;
        _lastElapsedTime = elapsedTime;
        _hasRendered = true;

        var mood = MoodPalette.ResolveEffectiveMood(snapshot);
        var light = MoodPalette.GetLightSettings(mood);

        _shader.Use();
        _shader.SetMatrix4("uView", camera.GetViewMatrix());
        _shader.SetMatrix4("uProjection", camera.GetProjectionMatrix(aspectRatio));
        _shader.SetVector3("uLightDir", light.LightDirection);
        _shader.SetInt("uMainTex", 0);
        _shader.SetBool("uFlipX", false); _shader.SetVector4("uUvRect", new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", Vector4.Zero); _shader.SetVector4("uCharBounds", Vector4.Zero);

        DrawTiles(snapshot, mood);
        DrawEntities(snapshot, camera, elapsedTime, deltaTime);
        _shader.SetBool("uFlipX", false); _shader.SetVector4("uUvRect", new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", Vector4.Zero); _shader.SetVector4("uCharBounds", Vector4.Zero);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _models.Dispose(); _cubeMesh?.Dispose(); _planeMesh?.Dispose(); _cylinderMesh?.Dispose(); _billboardMesh?.Dispose(); _characterMesh?.Dispose();
        _coralineTex?.Dispose(); _coralineWalkTex?.Dispose(); _beldamTex?.Dispose(); _doorTex?.Dispose(); _eyeTex?.Dispose();
        _shader?.Dispose(); _disposed = true;
    }

    private void DrawTiles(RenderSnapshot snapshot, WorldMood mood)
    {
        _shader!.SetBool("uUseTexture", false); _shader.SetFloat("uChromaTolerance", 0.0f);
        DrawMesh(_planeMesh!, Matrix4.CreateScale(76.0f, 1.0f, 76.0f) * Matrix4.CreateTranslation(12.0f, -0.04f, 10.0f), ExteriorSurroundingsLayout.GetTerrainGroundColor(mood));
        var hasGarden = false;
        foreach (var tile in snapshot.Tiles)
        {
            var cx = tile.X + 0.5f; var cz = tile.Y + 0.5f;
            if (tile.Y >= 16) hasGarden = true;
            if (tile.IsWalkable) { DrawMesh(_planeMesh!, Matrix4.CreateTranslation(cx, 0.0f, cz), MoodPalette.GetFloorColor(tile, mood)); continue; }
            var wallCol = MoodPalette.GetWallColor(tile, mood);
            if (tile.Y >= 16 && !tile.DiffersBetweenWorlds)
            {
                DrawMesh(_planeMesh!, Matrix4.CreateTranslation(cx, 0.0f, cz), MoodPalette.GetFloorColor(tile with { IsWalkable = true }, mood));
                var h = mood == WorldMood.RealBoring ? 0.38f : 0.62f;
                DrawMesh(_cubeMesh!, Matrix4.CreateScale(0.84f, h, 0.84f) * Matrix4.CreateTranslation(cx, h * 0.5f, cz), wallCol);
                if (mood == WorldMood.OtherCozy)
                    DrawMesh(_cylinderMesh!, Matrix4.CreateScale(0.75f, 0.42f, 0.75f) * Matrix4.CreateTranslation(cx, 0.74f, cz), (tile.X + tile.Y) % 2 == 0 ? new(1.0f, 0.82f, 0.24f, 1f) : new(0.98f, 0.38f, 0.72f, 1f));
                continue;
            }
            var wallH = tile.DiffersBetweenWorlds ? 1.15f : 1.55f;
            DrawMesh(_cubeMesh!, Matrix4.CreateScale(0.98f, wallH, 0.98f) * Matrix4.CreateTranslation(cx, wallH * 0.5f, cz), wallCol);
            DrawMesh(_cubeMesh!, Matrix4.CreateScale(1.02f, 0.12f, 1.02f) * Matrix4.CreateTranslation(cx, wallH + 0.06f, cz), new Vector4(wallCol.X * 0.72f, wallCol.Y * 0.72f, wallCol.Z * 0.78f, 1.0f));
        }
        if (hasGarden && mood != WorldMood.RealBoring && _models.TryGet(StoryModelManifest.Garden) is { } gModel)
        {
            gModel.Draw(_shader, gModel.ComputeNormalizedTransform(new(4.6f, 0.02f, 18.4f), 3.15f, 0f, false), mood == WorldMood.OtherCozy ? Vector4.One : new(0.45f, 0.42f, 0.72f, 1f));
        }
    }

    private void DrawEntities(RenderSnapshot snapshot, TacticalCamera3D camera, float elapsedTime, float deltaTime)
    {
        var (billboardYaw, camRight, mood) = (MathF.Atan2(camera.Offset.X, camera.Offset.Z), camera.Right, MoodPalette.ResolveEffectiveMood(snapshot));
        foreach (var entity in snapshot.Entities)
        {
            if (entity.VisibleIn != snapshot.ActiveWorld) continue;
            var pos = new Vector3(entity.Position.X, 0.02f, entity.Position.Y);
            if (entity.Type == EntityType.Player)
            {
                var pose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime); DrawContactShadow(pos, 0.88f * pose.ShadowScale);
                if (!TryDrawGlbEntity(entity, mood, pos, pose, Vector4.One))
                {
                    var w = pose.StrideAmount >= 0.08f;
                    DrawBillboard(pos, billboardYaw, 1.15f, w ? _coralineWalkTex! : _coralineTex!, Vector4.One, 0.0f, pose, w ? new(pose.WalkFrame * 0.25f, 0f, 0.25f, 1f) : new(0f, 0f, 1f, 1f));
                }
                continue;
            }
            if (entity.Type == EntityType.Guard)
            {
                var pose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime); DrawContactShadow(pos, 1.12f * pose.ShadowScale);
                var tint = entity.StateTag == "AlertChase" ? new Vector4(1.0f, 0.45f, 0.45f, 1.0f) : Vector4.One;
                if (!TryDrawGlbEntity(entity, mood, pos, pose, tint)) DrawBillboard(pos, billboardYaw, 1.45f, _beldamTex!, tint, 0.0f, pose);
                continue;
            }
            DrawSpecialOrFallbackEntity(entity, snapshot, mood, pos, billboardYaw, elapsedTime, deltaTime, camRight);
        }
    }

    private void DrawSpecialOrFallbackEntity(EntityRenderState entity, RenderSnapshot snapshot, WorldMood mood, Vector3 pos, float billboardYaw, float elapsedTime, float deltaTime, Vector3 camRight)
    {
        if (entity.Type == EntityType.SpiderBeldam) { DrawSpiderBoss(entity, snapshot.BossState, mood, pos, billboardYaw, elapsedTime, deltaTime, camRight); return; }
        if (entity.Type == EntityType.SmallDoor)
        {
            var doorTint = snapshot.IsSmallDoorLocked || entity.StateTag == "Locked" ? new Vector4(0.62f, 0.56f, 0.72f, 1f)
                : snapshot.IsGameWon ? new Vector4(1.0f, 0.94f, 0.68f, 1f) : Vector4.One;
            DrawBillboard(pos, billboardYaw, 1.20f, _doorTex!, doorTint, 0.09f);
            return;
        }
        if (entity.Type == EntityType.GhostEye)
        {
            ResetMeshShader(); DrawMesh(_cylinderMesh!, Matrix4.CreateTranslation(pos.X, 0.28f, pos.Z), new Vector4(0.35f, 0.40f, 0.52f, 1.0f));
            DrawBillboard(new Vector3(pos.X, 0.62f + MathF.Sin(elapsedTime * 3.0f + entity.EntityId) * 0.08f, pos.Z), billboardYaw, 0.65f, _eyeTex!, Vector4.One, 0.10f);
        }
        else if (entity.Type == EntityType.WebProjectile)
        {
            ResetMeshShader();
            var pulse = 0.26f + 0.05f * MathF.Sin(elapsedTime * 20f + entity.EntityId);
            DrawMesh(_cubeMesh!, Matrix4.CreateScale(pulse) * Matrix4.CreateRotationY(elapsedTime * 8f) * Matrix4.CreateTranslation(pos.X, 0.52f, pos.Z), new Vector4(0.92f, 0.94f, 1.0f, 1f));
        }
        else if (entity.Type is not (EntityType.WebZone or EntityType.WebTrap or EntityType.Bed))
        {
            var pose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime);
            if (entity.Type is EntityType.RealMom or EntityType.RealDad or EntityType.OtherMom or EntityType.OtherDad) DrawContactShadow(pos, 1.02f * pose.ShadowScale);
            if (!TryDrawGlbEntity(entity, mood, pos, pose, Vector4.One)) { ResetMeshShader(); DrawMesh(_cylinderMesh!, Matrix4.CreateTranslation(pos.X, 0.35f, pos.Z), new Vector4(0.62f, 0.54f, 0.72f, 1f)); }
        }
    }

    private void DrawSpiderBoss(EntityRenderState entity, BossSnapshot? bossState, WorldMood mood, Vector3 pos, float billboardYaw, float elapsedTime, float deltaTime, Vector3 camRight)
    {
        var spiderPose = SpiderBossVisualLayout.ComputeBossPose(entity, bossState, elapsedTime);
        var animPose = _animator.SamplePose(entity, camRight, elapsedTime, deltaTime);
        var bossPos = pos + spiderPose.Offset;
        DrawContactShadow(pos, 1.38f * spiderPose.ScaleMultiplier);
        ResetMeshShader();
        foreach (var leg in SpiderBossVisualLayout.BuildArachnidLegs(bossPos, entity.RotationRad, spiderPose.LegSwingPhase))
            DrawMesh(_cubeMesh!, Matrix4.CreateScale(leg.Scale) * Matrix4.CreateRotationY(leg.RotationYRad) * Matrix4.CreateTranslation(leg.Position), leg.Color);

        if (!TryDrawGlbEntity(entity, mood, bossPos, animPose, spiderPose.Tint, spiderPose.ScaleMultiplier))
            DrawBillboard(bossPos, billboardYaw, 1.55f * spiderPose.ScaleMultiplier, _beldamTex!, spiderPose.Tint, 0.0f);
    }

    private void ResetMeshShader() { _shader!.SetBool("uUseTexture", false); _shader.SetBool("uFlipX", false); _shader.SetVector4("uCharAnim", Vector4.Zero); _shader.SetVector4("uCharBounds", Vector4.Zero); _shader.SetFloat("uChromaTolerance", 0.0f); }

    private void DrawContactShadow(Vector3 groundPos, float radiusScale)
    {
        GL.Enable(EnableCap.Blend); GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha); ResetMeshShader();
        DrawMesh(_cylinderMesh!, Matrix4.CreateScale(radiusScale, 0.02f, radiusScale) * Matrix4.CreateTranslation(groundPos.X, 0.015f, groundPos.Z), new Vector4(0.03f, 0.03f, 0.05f, 0.45f));
        GL.Disable(EnableCap.Blend);
    }

    private void DrawBillboard(Vector3 position, float yaw, float scale, Texture2D texture, Vector4 tint, float chromaTolerance, CharacterAnimPose? pose = null, Vector4? uvRect = null)
    {
        var anim = pose ?? new CharacterAnimPose(0, 0f, 0f, false, 0f, false, 1f);
        texture.Bind(TextureUnit.Texture0); _shader!.SetBool("uUseTexture", true); _shader.SetBool("uFlipX", anim.FlipX);
        _shader.SetVector4("uUvRect", uvRect ?? new Vector4(0f, 0f, 1f, 1f));
        _shader.SetVector4("uCharAnim", pose.HasValue ? new Vector4(anim.WalkPhase, anim.StrideAmount, anim.IsBeldam ? 1f : 0f, anim.IdleTime) : Vector4.Zero);
        _shader.SetFloat("uChromaTolerance", chromaTolerance);
        DrawMesh(pose is { IsBeldam: true } ? _characterMesh! : _billboardMesh!, Matrix4.CreateScale(scale) * Matrix4.CreateRotationY(yaw) * Matrix4.CreateTranslation(position), tint);
    }

    private bool TryDrawGlbEntity(EntityRenderState entity, WorldMood mood, Vector3 pos, CharacterAnimPose? pose, Vector4 tint, float scaleMult = 1.0f)
    {
        var model = _models.TryGet(ModelLibrary.ResolveModelFile(entity, mood)); if (model is null) return false;
        var (size, byHeight) = ModelLibrary.ResolveRenderSpec(entity.Type);
        var (animMode, armFold) = ModelLibrary.ResolveAnimConfig(entity, mood);
        var charAnim = pose is { } p && animMode > 0.5f ? new Vector4(p.WalkPhase, p.StrideAmount, animMode, p.IdleTime) : Vector4.Zero;
        var bobY = pose is { StrideAmount: > 0.05f } b ? MathF.Abs(MathF.Sin(b.WalkPhase)) * 0.045f * b.StrideAmount : 0f;
        model.Draw(_shader!, model.ComputeNormalizedTransform(new(pos.X, pos.Y + bobY, pos.Z), size * scaleMult, MathF.PI * 0.5f - entity.RotationRad, byHeight), tint, charAnim, armFold);
        return true;
    }

    private void DrawMesh(GpuMesh mesh, Matrix4 model, Vector4 baseColor) { _shader!.SetMatrix4("uModel", model); _shader.SetVector4("uBaseColor", baseColor); mesh.Draw(); }
}
