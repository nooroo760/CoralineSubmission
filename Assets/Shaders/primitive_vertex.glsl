#version 450 core

layout (location = 0) in vec3 aPosition;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoord;

uniform mat4 uModel;
uniform mat4 uView;
uniform mat4 uProjection;
uniform vec4 uCharAnim;   // x=walkPhase, y=strideAmount, z=mode(0=none,1=beldam2D,2=human3D,3=monster3D), w=idleTime
uniform vec4 uCharBounds; // x=centerX, y=minY, z=height, w=armFoldRad

out vec3 vNormal;
out vec3 vFragPos;
out vec2 vTexCoord;

vec2 Rotate2D(vec2 v, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec2(v.x * c + v.y * s, -v.x * s + v.y * c);
}

vec2 RotateX2D(vec2 yz, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec2(yz.x * c + yz.y * s, -yz.x * s + yz.y * c);
}

vec3 AnimateBeldam2D(vec3 p, vec2 uv)
{
    float phase = uCharAnim.x;
    float stride = uCharAnim.y;
    float idleTime = uCharAnim.w;
    float hemMask = smoothstep(0.42, 0.06, uv.y);
    p.x += hemMask * sin(phase - uv.x * 8.0) * 0.032 * stride;
    p.y += smoothstep(0.40, 0.85, uv.y) * sin(idleTime * 1.8) * 0.010 * (1.0 - min(stride, 1.0));
    return p;
}

void AnimateGlbCharacter(inout vec3 p, inout vec3 n)
{
    float centerX = uCharBounds.x;
    float minY = uCharBounds.y;
    float h = uCharBounds.z;
    float foldRad = uCharBounds.w;
    float ny = clamp((p.y - minY) / h, 0.0, 1.0);
    float dx = p.x - centerX;
    float side = dx >= 0.0 ? 1.0 : -1.0;

    float phase = uCharAnim.x;
    float stride = min(uCharAnim.y, 1.35);
    bool isMonster = uCharAnim.z > 2.5;
    float idle = uCharAnim.w;

    float armMask = smoothstep(0.115 * h, 0.150 * h, abs(dx))
        * smoothstep(0.48, 0.55, ny)
        * smoothstep(0.93, 0.86, ny);
    if (armMask > 0.001)
    {
        vec3 shPivot = vec3(centerX + side * (0.115 * h), minY + 0.79 * h, 0.0);
        vec3 rel = p - shPivot;
        float foldA = side * foldRad * armMask;
        rel.xy = Rotate2D(rel.xy, foldA);
        n.xy = Rotate2D(n.xy, foldA);

        float baseFwd = isMonster ? 0.52 : 0.16;
        float walkSwing = side * sin(phase) * (isMonster ? 0.72 : 0.58) * stride;
        float idleSwing = sin(idle * (isMonster ? 2.8 : 2.0) + side * 1.2) * (isMonster ? 0.10 : 0.04);
        float rx = (baseFwd + walkSwing + idleSwing) * armMask;
        rel.yz = RotateX2D(rel.yz, -rx);
        n.yz = RotateX2D(n.yz, -rx);
        p = shPivot + rel;
    }

    vec3 hipPivot = vec3(centerX, minY + 0.44 * h, 0.0);
    if (!isMonster && ny < 0.46)
    {
        float legMask = smoothstep(0.46, 0.34, ny) * smoothstep(0.015 * h, 0.055 * h, abs(dx));
        if (legMask > 0.001)
        {
            float legA = -side * sin(phase) * 0.44 * stride * legMask;
            vec3 rel = p - hipPivot;
            rel.yz = RotateX2D(rel.yz, -legA);
            n.yz = RotateX2D(n.yz, -legA);
            rel.y += max(0.0, -side * sin(phase)) * 0.035 * h * stride * legMask;
            p = hipPivot + rel;
        }
    }

    float torsoMask = smoothstep(0.38, 0.82, ny);
    vec3 hipRel = p - hipPivot;
    float twist = sin(phase) * (isMonster ? 0.14 : 0.09) * stride * torsoMask;
    hipRel.xz = Rotate2D(hipRel.xz, twist);
    n.xz = Rotate2D(n.xz, twist);
    float lean = (stride * 0.12 + (isMonster ? 0.16 : 0.0)) * torsoMask;
    hipRel.yz = RotateX2D(hipRel.yz, -lean);
    n.yz = RotateX2D(n.yz, -lean);
    p = hipPivot + hipRel;

    float breath = sin(idle * 2.2) * 0.014 * h * torsoMask * (1.0 - min(stride, 1.0));
    float bounce = abs(sin(phase)) * 0.025 * h * stride;
    p.y += breath + bounce;
}

void main()
{
    vec3 animPos = aPosition;
    vec3 animNormal = aNormal;
    if (uCharAnim.z >= 1.5 && uCharBounds.z > 0.001) AnimateGlbCharacter(animPos, animNormal);
    else if (uCharAnim.z > 0.5) animPos = AnimateBeldam2D(aPosition, aTexCoord);

    vec4 worldPos = uModel * vec4(animPos, 1.0);
    vFragPos = worldPos.xyz;
    vNormal = normalize(mat3(transpose(inverse(uModel))) * animNormal);
    vTexCoord = aTexCoord;
    gl_Position = uProjection * uView * worldPos;
}
