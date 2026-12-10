using Coraline.Core;
using OpenTK.Mathematics;

namespace Coraline.Rendering;

public readonly record struct CharacterAnimPose(
    int WalkFrame,
    float WalkPhase,
    float StrideAmount,
    bool IsBeldam,
    float IdleTime,
    bool FlipX,
    float ShadowScale
);

public sealed class CharacterAnimator
{
    private sealed class TrackedEntity
    {
        public Vector2 LastPosition;
        public float SmoothedSpeed;
        public float StrideBlend;
        public float WalkPhase;
        public bool FacingRight = true;
    }

    private readonly Dictionary<int, TrackedEntity> _states = [];

    public CharacterAnimPose SamplePose(EntityRenderState entity, Vector3 cameraRight, float elapsedTime, float deltaTime)
    {
        if (!_states.TryGetValue(entity.EntityId, out var state))
        {
            state = new TrackedEntity
            {
                LastPosition = entity.Position,
                FacingRight = InferFacingFromRotation(entity.RotationRad, cameraRight)
            };
            _states[entity.EntityId] = state;
        }

        var delta = entity.Position - state.LastPosition;
        state.LastPosition = entity.Position;

        if (delta.LengthSquared > 2.25f)
        {
            state.SmoothedSpeed = 0f;
            state.StrideBlend = 0f;
            state.FacingRight = InferFacingFromRotation(entity.RotationRad, cameraRight);
        }
        else if (deltaTime > 0.0001f)
        {
            var instSpeed = delta.Length / deltaTime;
            state.SmoothedSpeed += (instSpeed - state.SmoothedSpeed) * (1f - MathF.Exp(-14f * deltaTime));
            if (delta.LengthSquared > 0.00000004f)
            {
                var dot = delta.X * cameraRight.X + delta.Y * cameraRight.Z;
                if (MathF.Abs(dot) > 0.00005f) state.FacingRight = dot > 0f;
            }
        }

        var isFast = entity.StateTag is "Sprint" or "AlertChase";
        var isGuard = entity.Type == EntityType.Guard;
        var targetStride = state.SmoothedSpeed > 0.12f ? Math.Clamp(state.SmoothedSpeed / 3.8f, 0.45f, isFast ? 1.25f : 0.85f) : 0f;
        state.StrideBlend += (targetStride - state.StrideBlend) * (1f - MathF.Exp(-12f * MathF.Max(deltaTime, 0.001f)));

        if (state.StrideBlend > 0.02f)
        {
            var freq = isFast ? (isGuard ? 10.5f : 13.5f) : (isGuard ? 6.5f : 8.0f);
            state.WalkPhase = (state.WalkPhase + freq * deltaTime) % MathHelper.TwoPi;
        }

        var frame = ((int)(state.WalkPhase / MathHelper.TwoPi * 4f)) & 3;
        var shadowPulse = 1f - MathF.Abs(MathF.Cos(state.WalkPhase)) * 0.05f * Math.Min(state.StrideBlend, 1f);
        return new CharacterAnimPose(frame, state.WalkPhase, state.StrideBlend, isGuard, elapsedTime + entity.EntityId * 1.1f, !state.FacingRight, shadowPulse);
    }

    private static bool InferFacingFromRotation(float rotationRad, Vector3 cameraRight)
    {
        var dir = new Vector2(MathF.Cos(rotationRad), MathF.Sin(rotationRad));
        return dir.X * cameraRight.X + dir.Y * cameraRight.Z >= -0.05f;
    }
}
