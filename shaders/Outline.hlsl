// SPDX-License-Identifier: MIT
float4 outlineVertex(float2 corner, float2 texCoord, out float2 coords) {
    coords = texCoord;
    return float4(corner, 0.0, 1.0);
}

#ifndef SOMNIUM_VERTEX
uniform float2 pixel;
#ifdef SOMNIUM_WEBGL
uniform sampler2D silhouette;
float opacityAt(float2 coords) { return texture(silhouette, coords).a; }
#else
Texture2D silhouette;
SamplerState linearClamp;
float opacityAt(float2 coords) { return silhouette.Sample(linearClamp, coords).a; }
#endif

float4 outlinePixel(float2 uv) {
    float2 x = float2(pixel.x, 0.0);
    float2 y = float2(0.0, pixel.y);
    float2 a = 0.707 * (x + y);
    float2 b = 0.707 * (x - y);
    float edge = max(max(opacityAt(uv + x), opacityAt(uv - x)), max(opacityAt(uv + y), opacityAt(uv - y)));
    edge = max(edge, max(max(opacityAt(uv + a), opacityAt(uv - a)), max(opacityAt(uv + b), opacityAt(uv - b))));
    return float4(1.0, 0.585, 0.15, smoothstep(0.01, 0.6, edge - opacityAt(uv)));
}
#endif

#ifndef SOMNIUM_WEBGL
float4 VSMain(float2 corner : POSITION, float2 texCoord : TEXCOORD0, out float2 coords : TEXCOORD0) : SV_Position {
    return outlineVertex(corner, texCoord, coords);
}
float4 PSMain(float2 coords : TEXCOORD0) : SV_Target {
    return outlinePixel(coords);
}
#endif
