// SPDX-License-Identifier: MIT
// O WebGL 2 recebe GLSL ES. Só usamos o subconjunto de HLSL em shaders/
// com equivalentes diretos. Os pontos de entrada Direct3D ficam nos .hlsl.
const aliases = `
#define SOMNIUM_WEBGL
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define float4x4 mat4
#define mul(a,b) ((a)*(b))
#define frac fract
#define lerp mix
`

export function vertexHlsl(source: string) {
  return `${aliases}#define SOMNIUM_VERTEX\n${source}\n`
}

export function pixelHlsl(source: string) {
  return `${aliases}#define SOMNIUM_PIXEL\n${source}\n`
}

export function screenHlsl(source: string, varying: string, vertex: string, pixel: string) {
  return {
    vertexShader: `${vertexHlsl(source)}${varying}\nvoid main() { gl_Position = ${vertex}; }`,
    fragmentShader: `${pixelHlsl(source)}${varying}\nvoid main() { gl_FragColor = ${pixel}; }`,
  }
}
