// SPDX-License-Identifier: MIT
import { ShaderChunk } from 'three'
import scene from '../shaders/d3d12/Scene.hlsl'

// Os trechos são comuns a HLSL e GLSL. O sinal de decay só escolhe o cone.
const cone = /SOMNIUM_SPOT_CONE_BEGIN([\s\S]+?)\/\/ SOMNIUM_SPOT_CONE_END/.exec(scene)?.[1]
const range = /SOMNIUM_LOCAL_RANGE_BEGIN([\s\S]+?)\/\/ SOMNIUM_LOCAL_RANGE_END/.exec(scene)?.[1]
const lobe = /SOMNIUM_UNIVERSAL_LOBE_BEGIN([\s\S]+?)\/\/ SOMNIUM_UNIVERSAL_LOBE_END/.exec(scene)?.[1]
const angular = /getSpotAttenuation\(\s*spotLight\.coneCos,\s*spotLight\.penumbraCos,\s*angleCos\s*\)/
const radial = /getDistanceAttenuation\(\s*lightDistance,\s*(pointLight|spotLight)\.distance,\s*\1\.decay\s*\)/g
const pars = ShaderChunk.lights_pars_begin
if (!cone || !range || !angular.test(pars) || pars.match(radial)?.length !== 2)
  throw Error('Trecho de iluminação local incompatível com o shader de superfície.')
// O perfil vem da câmera a cada desenho. Preserve a resposta padrão nos outros perfis.
const physical = ShaderChunk.lights_physical_pars_fragment
const incidence = /vec3\s+irradiance\s*=\s*dotNL\s*\*\s*directLight\.color\s*;/g
if (!lobe || physical.match(incidence)?.length !== 1)
  throw Error('Trecho de iluminação direta incompatível com o shader de superfície.')
const surfaceLight = lobe + physical.replace(
  incidence,
  /* glsl */ `$&
    if (sgLightProfile == 1.0) {
      vec3 sum = directLight.direction + geometryViewDir;
      vec3 halfDir = sum * inversesqrt(max(dot(sum, sum), 1e-12));
      float width = material.roughness * material.roughness;
      float intensity = somUniversalLobe(width * width,
        clamp(dot(geometryNormal, halfDir), 0.0, 1.0),
        clamp(dot(directLight.direction, halfDir), 0.0, 1.0));
      reflectedLight.directDiffuse += irradiance * material.diffuseColor * 0.96;
      reflectedLight.directSpecular += irradiance * material.specularColor * intensity;
      return;
    }`,
)
const lightParams =
  'uniform float sgLightProfile;\n' + cone + range +
  pars
    // Para fontes antigas use a expressão original do Three, inclusive em cones estreitos.
    .replace(
      angular,
      'spotLight.decay < 0.0 ? somSpotCone(spotLight.coneCos, -spotLight.penumbraCos, angleCos) : $&',
    )
    .replace(
      radial,
      '(sgLightProfile == 0.0 ? getDistanceAttenuation(lightDistance, $1.distance, abs($1.decay))' +
        ' : somLocalEnergy(dot(lVector,lVector), $1.distance, sgLightProfile, 1.0, $1.decay))',
    )
    .replace(/normalize\(\s*lVector\s*\)/g, '(all(equal(lVector,vec3(0.0))) ? vec3(0.0) : $&)')

// Em cada texel a profundidade de comparação pertence ao plano geométrico
// do receptor. Um deslocamento constante nas normais separaria o contato do piso.
const filter = /* glsl */ `
#if defined(USE_SHADOWMAP) && NUM_DIR_LIGHT_SHADOWS > 0
  float somSun(sampler2D depthMap, vec2 size, float intensity, float bias, float radius, vec4 clip) {
    if (clip.w <= 0.0) return 1.0;
    vec3 p = clip.xyz / clip.w;
    // A profundidade cobre quatro vezes a largura. Dissolva a sombra nos
    // 24 texels finais da face mais próxima, inclusive no modo rígido.
    vec3 margin = min(p, 1.0-p) * vec3(size, 4.0 * min(size.x, size.y));
    float border = min(min(margin.x, margin.y), margin.z);
    if (border <= 0.0) return 1.0;
    float strength = intensity * smoothstep(0.0, 24.0, border);
    if (radius > 0.0) return getShadow(depthMap, size, strength, bias, radius, clip);
    vec2 texel = clamp(floor(p.xy * size), vec2(0.0), size-1.0);
    return mix(1.0, texture2DCompare(depthMap, (texel+0.5)/size, p.z+bias), strength);
  }
#endif
#if defined(USE_SHADOWMAP) && (NUM_SPOT_LIGHT_SHADOWS > 0 || NUM_POINT_LIGHT_SHADOWS > 0)
  vec4 somWeights(float x) {
    return vec4(1.0 - x, 2.0 - x, 1.0 + x, x) * 0.25;
  }
  float somStrength(float strength, float range, float distanceToSource) {
    return range > 0.0 ? strength : strength * (1.0 - smoothstep(90.0, 100.0, distanceToSource));
  }
#endif

#if defined(USE_SHADOWMAP) && NUM_SPOT_LIGHT_SHADOWS > 0
  float somSpot(sampler2D depthMap, SpotLightShadow shadow, vec4 clip, float range, vec3 delta, bool enabled) {
    // A projeção de um triângulo é plana em (u,v,z/w). Calcule as derivadas
    // antes de ramificar para que sejam válidas na borda iluminada do cone.
    float invW = 1.0 / max(clip.w, 1.0e-8);
    vec3 p = clip.xyz * invW;
    // 1/w conserva os algarismos que se perderiam ao derivar z/w próximo a 1.
    vec3 reciprocal = vec3(p.xy, invW);
    vec3 plane = cross(dFdx(reciprocal), dFdy(reciprocal));
    if (!enabled || clip.w <= 0.0 || any(lessThan(p, vec3(0.0))) || any(greaterThan(p, vec3(1.0)))) return 1.0;
    vec2 size = shadow.shadowMapSize;
    float farZ = range > 0.0 ? range : 100.0;
    float nearZ = min(0.05 * farZ, clamp(farZ / 4096.0, 0.001, 0.05));
    float scale = nearZ * farZ / (farZ - nearZ);
    vec2 gradient = abs(plane.z) > 1.0e-25 ? scale * plane.xy / (plane.z * size) : vec2(0.0);
    float margin = 4.0e-7 + dot(abs(gradient), vec2(1.0/32.0));
    vec2 center = p.xy * size - 0.5;
    if (shadow.shadowRadius <= 0.0) {
      vec2 tap = clamp(floor(center+0.5), vec2(0.0), size-1.0);
      float z = p.z + dot(tap-center, gradient) - margin;
      float lit = texture2DCompare(depthMap, (tap+0.5)/size, clamp(z,0.0,1.0));
      return mix(1.0, lit, somStrength(shadow.shadowIntensity, range, length(delta)));
    }
    vec4 wx = somWeights(fract(center.x));
    vec4 wy = somWeights(fract(center.y));
    float value = 0.0;
    for (int y = 0; y < 4; ++y) {
      for (int x = 0; x < 4; ++x) {
        vec2 tap = clamp(floor(center) + vec2(x-1, y-1), vec2(0.0), size-1.0);
        float z = p.z + dot(tap - center, gradient) - margin;
        value += wx[x] * wy[y] * texture2DCompare(depthMap, (tap+0.5)/size, clamp(z,0.0,1.0));
      }
    }
    return mix(1.0, value, somStrength(shadow.shadowIntensity, range, length(delta)));
  }
#endif

#if defined(USE_SHADOWMAP) && NUM_POINT_LIGHT_SHADOWS > 0
  // As colunas são os eixos horizontal, vertical e frontal da face no
  // atlas 4 x 2 de PointLightShadow. Nenhuma borda deve ler a face vizinha
  // por proximidade na textura, pois ela pode estar no lado oposto do cubo.
  mat3 somFace(vec3 v, out vec2 tile) {
    vec3 a = abs(v);
    if (a.z >= max(a.x, a.y)) {
      tile = vec2(v.z > 0.0 ? 3.0 : 1.0, 1.0);
      float s = sign(v.z);
      return mat3(-s,0.,0., 0.,1.,0., 0.,0.,s);
    }
    if (a.x >= a.y) {
      tile = vec2(v.x > 0.0 ? 2.0 : 0.0, 1.0);
      float s = sign(v.x);
      return mat3(0.,0.,s, 0.,1.,0., s,0.,0.);
    }
    tile = vec2(v.y > 0.0 ? 3.0 : 1.0, 0.0);
    float s = sign(v.y);
    return mat3(1.,0.,0., 0.,0.,s, 0.,s,0.);
  }
  float somPoint(sampler2D depthMap, PointLightShadow shadow, vec3 delta, float range, bool enabled) {
    vec3 plane = cross(dFdx(delta),dFdy(delta));
    float d = length(delta);
    float start = shadow.shadowCameraNear, end = shadow.shadowCameraFar;
    if (!enabled || d <= start || d >= end) return 1.0;
    vec2 tile;
    mat3 face = somFace(delta, tile);
    vec3 local = delta * face;
    vec2 size = shadow.shadowMapSize;
    vec2 center = (local.xy / local.z * 0.5 + 0.5) * size - 0.5;
    vec4 wx = somWeights(fract(center.x));
    vec4 wy = somWeights(fract(center.y));
    float offset = dot(plane, delta);
    float slope = d * length(plane) / max(abs(offset), 1.0e-25);
    float margin = end * 4.0e-7 + d * min(0.01, 0.04 * slope / size.x);
    float value = 0.0;
    bool hard = shadow.shadowRadius <= 0.0;
    int taps = hard ? 1 : 4;
    for (int y = 0; y < taps; ++y) {
      for (int x = 0; x < taps; ++x) {
        vec2 tap = (hard ? clamp(floor(center+0.5), vec2(0.0), size-1.0) : floor(center) + vec2(x-1, y-1)) + 0.5;
        vec2 sampleTile = tile;
        mat3 sampleFace = face;
        if (any(lessThan(tap, vec2(0.0))) || any(greaterThan(tap, size))) {
          vec3 v = face * vec3(2.0 * tap / size - 1.0, 1.0);
          sampleFace = somFace(v, sampleTile);
          vec3 adjacent = v * sampleFace;
          tap = clamp(floor((adjacent.xy / adjacent.z * 0.5 + 0.5) * size), vec2(0.0), size-1.0) + 0.5;
        }
        vec2 uv = (sampleTile + tap / size) * vec2(0.25, 0.5);
        vec3 ray = sampleFace * vec3(2.0 * tap / size - 1.0, 1.0);
        // O atlas grava distância radial. Compare quadrados para não normalizar
        // cada raio nem dividir por zero quando o plano é quase tangente.
        float depth = unpackRGBAToDepth(texture2D(depthMap, uv));
        float denom = dot(ray, plane);
        float radial = mix(start, end, depth) + margin;
        float projected = radial * denom;
        bool lit = depth >= 1.0 || denom * offset <= 0.0 || projected * projected >= offset * offset * dot(ray, ray);
        if (lit) value += hard ? 1.0 : wx[x] * wy[y];
      }
    }
    return mix(1.0, value, somStrength(shadow.shadowIntensity, range, d));
  }
#endif
`

// Mantenha os samplers com índices constantes.
const lighting = ShaderChunk.lights_fragment_begin
  .replace('getShadow( directionalShadowMap', 'somSun( directionalShadowMap')
  .replace(
    /directLight\.color \*= [^;]*getShadow\( spotShadowMap\[ i \][^;]*;/,
    'directLight.color *= somSpot(spotShadowMap[ i ], spotLightShadow, vSpotLightCoord[ i ], spotLight.distance, spotLight.position - geometryPosition, directLight.visible && receiveShadow);',
  )
  .replace(
    /directLight\.color \*= [^;]*getPointShadow\( pointShadowMap\[ i \][^;]*;/,
    'directLight.color *= somPoint(pointShadowMap[ i ], pointLightShadow, vPointShadowCoord[ i ].xyz, pointLight.distance, directLight.visible && receiveShadow);',
  )

export function localShadowFilter(fragment: string) {
  if (!fragment.includes('#include <lights_fragment_begin>')) return fragment
  return fragment
    .replace('#include <lights_pars_begin>', lightParams)
    .replace('#include <lights_physical_pars_fragment>', () => surfaceLight)
    .replace('#include <shadowmap_pars_fragment>', '#include <shadowmap_pars_fragment>\n' + filter)
    .replace('#include <lights_fragment_begin>', lighting)
}
