// SPDX-License-Identifier: MIT
import { Material, MeshBasicMaterial, MeshStandardMaterial } from 'three'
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

const fog = `
  #if defined(USE_FOG) && defined(FOG_EXP2)
    gl_FragColor.rgb = surfaceFog(gl_FragColor.rgb, fogColor, fogDensity, vFogDepth);
  #else
    #include <fog_fragment>
  #endif
`

const compile: Material['onBeforeCompile'] = (shader) => {
  shader.vertexShader = vertexHlsl(source) + shader.vertexShader.replace('#include <project_vertex>', project)
  shader.fragmentShader =
    pixelHlsl(source) +
    localShadowFilter(shader.fragmentShader)
      .replace('#include <map_fragment>', compose)
      .replace('#include <color_fragment>', '')
      .replace('#include <alphamap_fragment>', '')
      .replace('#include <fog_fragment>', fog)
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
