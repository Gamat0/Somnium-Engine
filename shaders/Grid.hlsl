// SPDX-License-Identifier: MIT
// Os extremos do raio e a profundidade usam a projeção da câmera do Stage.
#ifndef SOMNIUM_PIXEL
uniform float4x4 toWorld;

float4 gridVertex(float2 corner, out float3 start, out float3 finish) {
    float4 a = mul(toWorld, float4(corner, -1.0, 1.0));
    float4 b = mul(toWorld, float4(corner, 0.998, 1.0));
    start = a.xyz / a.w;
    finish = b.xyz / b.w;
    return float4(corner, 0.0, 1.0);
}
#endif

#ifndef SOMNIUM_VERTEX
uniform float spacing;
uniform float intensity;
uniform int normalAxis;
uniform float level;
uniform float3 ink;
uniform float4x4 projectionMatrix;
#ifndef SOMNIUM_WEBGL
float4x4 viewMatrix;
#endif

float lineAt(float2 cell) {
    float2 d = max(fwidth(cell), float2(0.00001, 0.00001));
    float2 offset = abs(frac(cell + 0.5) - 0.5) / d;
    float2 alpha = (1.0 - smoothstep(0.0, 0.95, offset)) * (1.0 - smoothstep(0.065, 0.19, d));
    return max(alpha.x, alpha.y);
}

float4 gridPixel(float3 start, float3 finish, out float depth) {
    float3 ray = normalize(finish - start);
    float denom = ray[normalAxis];
    if (abs(denom) < 0.000001) discard;
    float distanceToGrid = (level - start[normalAxis]) / denom;
    if (distanceToGrid <= 0.0) discard;
    float3 hit = start + ray * distanceToGrid;
    float4 pos = mul(mul(projectionMatrix, viewMatrix), float4(hit, 1.0));
    depth = pos.z / pos.w * 0.5 + 0.5;
    float2 cell = (normalAxis == 0 ? hit.zy : normalAxis == 2 ? hit.xy : hit.xz) / spacing;
    float thin = lineAt(cell);
    float thick = lineAt(cell / 10.0);
    float2 axes = 1.0 - smoothstep(0.1, 1.05, abs(cell) / max(fwidth(cell), float2(0.00001, 0.00001)));
    float alpha = max(thin * 0.32, thick * 0.52);
    float3 xColor = float3(0.86, 0.32, 0.35);
    float3 yColor = float3(0.34, 0.74, 0.44);
    float3 zColor = float3(0.25, 0.52, 0.87);
    float3 color = lerp(ink, normalAxis == 1 ? zColor : yColor, axes.x);
    color = lerp(color, normalAxis == 0 ? zColor : xColor, axes.y);
    float axis = max(axes.x, axes.y);
    float fade = 1.0 - smoothstep(0.04, 1.45, length(fwidth(cell)));
    return float4(color, max(alpha, axis * 0.84) * intensity * fade);
}
#endif

#ifndef SOMNIUM_WEBGL
float4 VSMain(float2 corner : POSITION, out float3 start : TEXCOORD0, out float3 finish : TEXCOORD1) : SV_Position {
    return gridVertex(corner, start, finish);
}
float4 PSMain(float3 start : TEXCOORD0, float3 finish : TEXCOORD1, out float depth : SV_Depth) : SV_Target {
    return gridPixel(start, finish, depth);
}
#endif
