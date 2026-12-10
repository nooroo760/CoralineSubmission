#version 450 core

in vec2 vTexCoord;

uniform int uMode; // 0 = glittery tunnel, 1 = sleep fade, 2 = coraline sprite
uniform float uProgress;
uniform float uAlpha;
uniform float uTime;
uniform float uAspectRatio;
uniform vec4 uUvRect;
uniform sampler2D uSpriteTex;

out vec4 FragColor;

float hash21(vec2 p)
{
    p = fract(p * vec2(234.34, 435.345));
    p += dot(p, p + 34.23);
    return fract(p.x * p.y);
}

vec4 RenderTunnel(vec2 uv)
{
    vec2 centered = (uv - 0.5) * vec2(uAspectRatio, 1.0) * 2.0;
    float r = length(centered);
    float angle = atan(centered.y, centered.x);

    float depth = 1.15 / (r + 0.09) - uProgress * 6.5 - uTime * 1.1;
    float swirl = angle + r * 2.6 + sin(depth * 0.45) * 0.35 + uTime * 0.7;

    float rib = 0.5 + 0.5 * sin(depth * 3.8 + sin(swirl * 3.0) * 0.6);
    float ribbon = 0.5 + 0.5 * cos(swirl * 5.0 - depth * 1.4);

    vec3 indigo = vec3(0.05, 0.04, 0.18);
    vec3 violet = vec3(0.36, 0.12, 0.58);
    vec3 cyanSilk = vec3(0.14, 0.48, 0.78);
    vec3 gold = vec3(1.00, 0.82, 0.30);

    vec3 col = mix(indigo, violet, rib * 0.85);
    col = mix(col, cyanSilk, ribbon * 0.38);
    col += gold * pow(rib * ribbon, 3.0) * 0.55;

    // Multi-layer animated glitter sparkles streaming down the tunnel
    float glitter = 0.0;
    for (int i = 0; i < 3; i++)
    {
        float fi = float(i);
        vec2 freq = vec2(3.8197186 * (2.0 + fi), 2.5 + fi * 1.5);
        vec2 polarCell = floor(vec2(swirl, depth) * freq);
        vec2 polarFrac = fract(vec2(swirl, depth) * freq) - 0.5;
        float n = hash21(polarCell + fi * 17.3);
        if (n > 0.78)
        {
            float twinkle = 0.5 + 0.5 * sin(uTime * 9.0 + n * 42.0);
            float spot = smoothstep(0.32, 0.04, length(polarFrac));
            glitter += spot * twinkle * (0.7 + 0.3 * fi);
        }
    }

    vec3 sparkleCol = mix(gold, vec3(0.86, 0.96, 1.0), 0.35);
    col += sparkleCol * glitter;

    // Glowing distant portal center
    float coreGlow = exp(-r * 3.6);
    col += mix(violet, gold, 0.6) * coreGlow * 0.85;

    return vec4(col, clamp(uAlpha, 0.0, 1.0));
}

vec4 RenderSleepFade(vec2 uv)
{
    vec2 centered = (uv - 0.5) * vec2(uAspectRatio, 1.0) * 2.0;
    float dist = length(centered);
    float closing = smoothstep(1.35 - uProgress * 1.15, 0.45 - uProgress * 0.45, dist);
    float opacity = clamp(max(1.0 - closing, uAlpha), 0.0, 1.0);
    vec3 nightIndigo = vec3(0.03, 0.03, 0.08);
    return vec4(nightIndigo, opacity);
}

void main()
{
    if (uMode == 0)
    {
        FragColor = RenderTunnel(vTexCoord);
        return;
    }
    if (uMode == 1)
    {
        FragColor = RenderSleepFade(vTexCoord);
        return;
    }

    vec2 spriteUv = uUvRect.xy + vTexCoord * uUvRect.zw;
    vec4 texSample = texture(uSpriteTex, spriteUv);
    if (texSample.a < 0.35) discard;
    FragColor = vec4(texSample.rgb, texSample.a * uAlpha);
}
