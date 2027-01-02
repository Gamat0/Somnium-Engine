// SPDX-License-Identifier: MIT
import { Material, MeshBasicMaterial, MeshStandardMaterial, Vector4, type WebGLRenderer } from 'three'
import source from '../shaders/Surface.hlsl'
import { pixelHlsl, vertexHlsl } from './hlsl'
import { webGraph } from './graph'
import { localShadowFilter } from './local-shadow-filter'
import type { MaterialGraph } from './graph'

// As etapas abaixo ocupam o lugar dos blocos do material original, no mesmo passe.
// A iluminação, as sombras, a animação e o gerenciamento de cores continuam no Three.
const project = `
  vec4 localSurface = vec4(transformed, 1.0);
  #ifdef USE_BATCHING
    localSurface = batchingMatrix * localSurface;
  #endif
  #ifdef USE_INSTANCING
    localSurface = instanceMatrix * localSurface;
  #endif
  vec4 mvPosition;
  gl_Position = projectSurface(localSurface, mvPosition);
`

const compose = `
  vec4 surfaceTexel = vec4(1.0);
  vec4 surfaceTint = vec4(1.0);
  float surfaceMask = 1.0;
  #ifdef USE_MAP
    surfaceTexel = texture2D(map, vMapUv);
    #ifdef DECODE_VIDEO_TEXTURE
      surfaceTexel = sRGBTransferEOTF(surfaceTexel);
    #endif
  #endif
  #ifdef USE_COLOR_ALPHA
    surfaceTint = vColor;
  #elif defined(USE_COLOR)
    surfaceTint.rgb = vColor;
  #endif
  #ifdef USE_ALPHAMAP
    surfaceMask = texture2D(alphaMap, vAlphaMapUv).g;
  #endif
  diffuseColor = composeSurface(diffuseColor, surfaceTexel, surfaceTint, surfaceMask);
`

// A cor da névoa do Three depende do alvo ativo. Guarde a cor linear e
// misture antes da conversão para sRGB, inclusive no canvas sem pós-processamento.
const finish = `
  #ifdef USE_FOG
    float depthFromNear = max(vFogDepth - sgFog.w, 0.0);
    #ifdef FOG_EXP2
      gl_FragColor.rgb = sgExponential
        ? mix(sgFog.rgb, gl_FragColor.rgb, exp(-fogDensity * depthFromNear * 0.832554611))
        : surfaceFog(gl_FragColor.rgb, sgFog.rgb, fogDensity, depthFromNear);
    #else
      float visibilityFog = clamp((fogFar-depthFromNear)/max(0.001, fogFar-fogNear), 0.0, 1.0);
      gl_FragColor.rgb = mix(sgFog.rgb, gl_FragColor.rgb, visibilityFog);
    #endif
  #endif
  // Um pico acima do limite do alvo FP16 viraria infinito antes da curva fílmica.
  gl_FragColor.rgb = min(gl_FragColor.rgb, vec3(65504.0));
`

// Os materiais da mesma vista compartilham o estado do renderizador.
// O editor e a partida podem manter contextos ativos simultaneamente.
const frame = () => ({
  sgLightProfile: { value: 0 },
  sgFog: { value: new Vector4() },
  sgExponential: { value: false },
})
const frames = new WeakMap<WebGLRenderer, ReturnType<typeof frame>>()
export function surfaceFrame(renderer: WebGLRenderer) {
  let state = frames.get(renderer)
  if (!state) frames.set(renderer, (state = frame()))
  return state
}

const compile: Material['onBeforeCompile'] = (shader, renderer) => {
  Object.assign(shader.uniforms, surfaceFrame(renderer))
  shader.vertexShader = vertexHlsl(source) + shader.vertexShader.replace('#include <project_vertex>', project)
  shader.fragmentShader =
    pixelHlsl(source) + 'uniform vec4 sgFog;\nuniform bool sgExponential;\n' +
    localShadowFilter(shader.fragmentShader)
      .replace('#include <map_fragment>', compose)
      .replace('#include <color_fragment>', '')
      .replace('#include <alphamap_fragment>', '')
      .replace('#include <fog_fragment>', '')
      .replace('#include <tonemapping_fragment>', finish + '$&')
}

export function applySurface(material: Material) {
  if (material instanceof MeshBasicMaterial || material instanceof MeshStandardMaterial)
    material.onBeforeCompile = compile
}

export function applyGraph(
  material: Material,
  graph: MaterialGraph,
  tile: [number, number],
  offset: [number, number],
) {
  const program = webGraph(graph)
  const clock = { value: 0 }
  material.userData.graphTime = clock
  const io = 'varying vec2 sgUV; varying vec3 sgNormal; varying vec3 sgPosition;\n'
  material.customProgramCacheKey = () => 'somnium-graph:' + program
  material.onBeforeCompile = function (shader, renderer) {
    compile.call(this, shader, renderer)
    shader.uniforms.sgTime = clock
    shader.uniforms.sgTile = { value: tile }
    shader.uniforms.sgOffset = { value: offset }
    shader.vertexShader =
      io +
      'uniform vec2 sgTile,sgOffset;\n' +
      shader.vertexShader.replace(
        '#include <begin_vertex>',
        '#include <begin_vertex>\nsgUV=vec2(uv.x,1.0-uv.y)*sgTile+sgOffset; sgPosition=(modelMatrix*vec4(position,1.0)).xyz; sgNormal=mat3(modelMatrix)*normal;\n',
      )
    shader.fragmentShader =
      io + 'uniform float sgTime;\n' + shader.fragmentShader.replace(compose, compose + '\n' + program)
  }
}
