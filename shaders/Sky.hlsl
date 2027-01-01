// SPDX-License-Identifier: MIT
#ifndef SOMNIUM_WEBGL
float4x4 projectionMatrix;
float4x4 viewMatrix;
#endif

#ifndef SOMNIUM_PIXEL
float4 skyVertex(float2 corner, out float3 direction) {
    float3 ray = float3(corner.x / projectionMatrix[0][0], corner.y / projectionMatrix[1][1], -1.0);
    direction = mul(float4(ray, 0.0), viewMatrix).xyz;
    return float4(corner, 1.0, 1.0);
}
#endif

float4 skyPixel(float3 direction) {
    float h = normalize(direction).y;
    float3 horizon = float3(0.83, 0.88, 0.92);
    float3 top = float3(0.24, 0.48, 0.76);
    float3 bottom = float3(0.285, 0.315, 0.355);
    float3 sky = lerp(horizon, top, 1.0 - exp(-max(h, 0.0) * 5.2));
    float3 ground = lerp(float3(0.67, 0.7, 0.74), bottom, 1.0 - exp(min(h, 0.0) * 4.5));
    return float4(lerp(ground, sky, smoothstep(-0.01, 0.014, h)), 1.0);
}

#ifndef SOMNIUM_WEBGL
float4 VSMain(float2 corner : POSITION, out float3 direction : TEXCOORD0) : SV_Position {
    return skyVertex(corner, direction);
}
float4 PSMain(float3 direction : TEXCOORD0) : SV_Target {
    return skyPixel(direction);
}
#endif
