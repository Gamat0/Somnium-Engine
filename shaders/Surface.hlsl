// SPDX-License-Identifier: MIT
// O vértice já recebeu a animação, a deformação e a transformação da instância.
#ifndef SOMNIUM_PIXEL
#ifndef SOMNIUM_WEBGL
float4x4 modelViewMatrix;
float4x4 projectionMatrix;
#endif

float4 projectSurface(float4 localPosition, out float4 viewPosition) {
    viewPosition = mul(modelViewMatrix, localPosition);
    return mul(projectionMatrix, viewPosition);
}
#endif

#ifndef SOMNIUM_VERTEX
// A textura já está em espaço linear. Preserve o alfa até o teste de recorte.
float4 composeSurface(float4 base, float4 texel, float4 tint, float coverage) {
    float4 color = base * texel * tint;
    color.a *= coverage;
    return color;
}

float3 surfaceFog(float3 color, float3 fog, float density, float depth) {
    float amount = 1.0 - exp(-density * density * depth * depth);
    return lerp(color, fog, amount);
}
#endif

#ifndef SOMNIUM_WEBGL
Texture2D baseMap;
Texture2D alphaMap;
SamplerState surfaceSampler;
float4 baseColor;
float3 fogColor;
float fogDensity;

struct SurfaceVertex {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float depth : TEXCOORD1;
    float4 tint : COLOR0;
};

SurfaceVertex VSMain(float3 position : POSITION, float2 uv : TEXCOORD0, float4 tint : COLOR0) {
    SurfaceVertex v;
    float4 viewPosition;
    v.position = projectSurface(float4(position, 1.0), viewPosition);
    v.uv = uv;
    v.tint = tint;
    v.depth = -viewPosition.z;
    return v;
}

float4 PSMain(SurfaceVertex v) : SV_Target {
    float4 texel = baseMap.Sample(surfaceSampler, v.uv);
    float coverage = alphaMap.Sample(surfaceSampler, v.uv).g;
    float4 color = composeSurface(baseColor, texel, v.tint, coverage);
    color.rgb = surfaceFog(color.rgb, fogColor, fogDensity, v.depth);
    return color;
}
#endif
