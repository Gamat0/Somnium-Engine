// SPDX-License-Identifier: MIT
// A fase do emissor permanece em [0, 1) mesmo em jogos de longa duração.
uniform float emitterPhase;
uniform float lifetime;
uniform float3 velocity;
uniform float gravity;
uniform float3 startColor;
uniform float3 endColor;

float3 particleVertex(float3 origin, float phase, out float3 tint) {
    float f = frac(emitterPhase + phase);
    float t = f * lifetime;
    tint = lerp(startColor, endColor, f) * sin(f * 3.14159265359);
    return origin + velocity * t + float3(0.0, 0.5 * gravity * t * t, 0.0);
}

#ifndef SOMNIUM_WEBGL
float4x4 modelViewMatrix;
float4x4 projectionMatrix;
float4 VSMain(float3 origin : POSITION, float phase : TEXCOORD0, out float3 tint : COLOR0) : SV_Position {
    float3 pos = particleVertex(origin, phase, tint);
    return mul(projectionMatrix, mul(modelViewMatrix, float4(pos, 1.0)));
}
#endif
