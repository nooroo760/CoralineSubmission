#version 450 core

in vec2 vTexCoord;

uniform sampler2D uScreenTexture;
uniform float uDetectionPercent; // 0.0 -> 100.0
uniform float uOtherWorldBlend;  // 0.0 (RealWorld) -> 1.0 (OtherWorld)
uniform float uVignetteRadius;   // Tightens as detection rises
uniform float uFractureIntensity; // 0.0 -> 1.0 during monster swap flash

out vec4 FragColor;

void main()
{
    vec2 centered = vTexCoord * 2.0 - 1.0;
    float fracture = clamp(uFractureIntensity, 0.0, 1.0);
    vec2 split = centered * (0.018 * fracture);
    vec4 sceneColor = vec4(
        texture(uScreenTexture, vTexCoord + split).r,
        texture(uScreenTexture, vTexCoord).g,
        texture(uScreenTexture, vTexCoord - split).b,
        1.0);

    // Subtle spectral indigo-cyan atmospheric tint when in the Other World
    vec3 otherTinted = sceneColor.rgb * vec3(0.84, 0.92, 1.12);
    vec3 baseRgb = mix(sceneColor.rgb, otherTinted, clamp(uOtherWorldBlend, 0.0, 1.0) * 0.45);
    float shard = abs(sin(centered.x * 26.0 + centered.y * 19.0)) * fracture;
    baseRgb = mix(baseRgb, vec3(0.92, 0.22, 0.56), shard * 0.35 + fracture * 0.18);

    // Color-Drain tension as Detection rises (0% -> 100%)
    float drainFactor = clamp(uDetectionPercent / 100.0, 0.0, 1.0);
    float luma = dot(baseRgb, vec3(0.299, 0.587, 0.114));
    vec3 coldGray = vec3(luma * 0.90, luma * 0.95, luma * 1.06);
    vec3 drained = mix(baseRgb, coldGray, drainFactor);

    // Tightening vignette proportional to DetectionPercent
    float dist = length(centered);
    float vignette = smoothstep(uVignetteRadius, uVignetteRadius - 0.50, dist);

    // Subtle crimson dread edge when detection approaches 100%
    float dangerEdge = smoothstep(0.65, 1.0, drainFactor) * (1.0 - vignette);
    vec3 finalRgb = mix(drained * vignette, vec3(0.28, 0.03, 0.05), dangerEdge * 0.45);

    FragColor = vec4(finalRgb, 1.0);
}
