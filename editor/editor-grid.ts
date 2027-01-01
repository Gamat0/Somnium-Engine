// SPDX-License-Identifier: MIT
// O céu e as linhas de referência pertencem apenas à vista de autoria.
// A geometria fica fora do Stage.root para não entrar na seleção ou no jogo.
import * as T from 'three'
import { screenHlsl } from '../engine/hlsl'
import skySource from '../shaders/Sky.hlsl'
import gridSource from '../shaders/Grid.hlsl'

export function editorSky() {
  const sky = new T.Mesh(
    new T.PlaneGeometry(2, 2),
    new T.ShaderMaterial({
      depthWrite: false,
      depthTest: false,
      ...screenHlsl(
        skySource,
        'varying vec3 direction;',
        'skyVertex(position.xy, direction)',
        'skyPixel(direction)',
      ),
    }),
  )
  sky.frustumCulled = false
  sky.renderOrder = -1000
  return sky
}

// Interseção analítica por pixel. Uma malha grande demais perde precisão
// perto do observador, especialmente em renderizadores por software.
export function editorGrid() {
  const grid = new T.Mesh(
    new T.PlaneGeometry(2, 2),
    new T.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: {
        toWorld: { value: new T.Matrix4() },
        normalAxis: { value: 1 },
        level: { value: 0 },
        spacing: { value: 1 },
        intensity: { value: 1 },
        ink: { value: new T.Vector3(0.18, 0.22, 0.29) },
      },
      ...screenHlsl(
        gridSource,
        'varying vec3 start; varying vec3 finish;',
        'gridVertex(position.xy, start, finish)',
        'gridPixel(start, finish, gl_FragDepth)',
      ),
    }),
  )
  grid.frustumCulled = false
  grid.onBeforeRender = (_, __, camera) => {
    grid.material.uniforms.toWorld.value.multiplyMatrices(camera.matrixWorld, camera.projectionMatrixInverse)
  }
  return grid
}
