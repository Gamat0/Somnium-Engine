// SPDX-License-Identifier: MIT
import * as T from 'three'
import { screenHlsl } from '../engine/hlsl'
import outlineSource from '../shaders/Outline.hlsl'

// Máscara do objeto e seus filhos. Os materiais originais preservam os recortes
// de transparência dos sprites, a geometria animada e as instâncias dos mapas.
export class SelectionOutline {
  private mask = new T.WebGLRenderTarget(1, 1, { depthBuffer: false })
  private quad = new T.Mesh(
    new T.PlaneGeometry(2, 2),
    new T.ShaderMaterial({
      transparent: true,
      depthTest: false,
      depthWrite: false,
      uniforms: { silhouette: { value: this.mask.texture }, pixel: { value: new T.Vector2() } },
      ...screenHlsl(
        outlineSource,
        'varying vec2 vUv;',
        'outlineVertex(position.xy, uv, vUv)',
        'outlinePixel(vUv)',
      ),
    }),
  )
  private surface = new T.Scene()
  private camera = new T.OrthographicCamera(-1, 1, 1, -1, 0, 1)
  private size = new T.Vector2()
  private color = new T.Color()
  constructor() {
    this.quad.frustumCulled = false
    this.surface.add(this.quad)
  }

  draw(renderer: T.WebGLRenderer, scene: T.Scene, camera: T.Camera, selected: T.Object3D[]) {
    // Reservar a camada só durante esta passagem, sem alterar o projeto.
    const meshes: T.Mesh[] = []
    for (const root of selected)
      root.traverseVisible((node) => {
        if (node instanceof T.Mesh) meshes.push(node)
      })
    if (!meshes.length) return
    const background = scene.background
    const previous = renderer.getRenderTarget()
    const alpha = renderer.getClearAlpha()
    const auto = renderer.autoClear
    const shadows = renderer.shadowMap.autoUpdate
    const original = camera.layers.mask
    const masks = meshes.map((node) => node.layers.mask)
    renderer.getClearColor(this.color)
    renderer.getDrawingBufferSize(this.size)
    this.mask.setSize(this.size.x, this.size.y)
    const width = 1.55 * renderer.getPixelRatio()
    this.quad.material.uniforms.pixel.value.set(width / this.size.x, width / this.size.y)
    try {
      renderer.shadowMap.autoUpdate = false
      renderer.autoClear = true
      camera.layers.set(31)
      meshes.forEach((node) => node.layers.enable(31))
      renderer.setRenderTarget(this.mask)
      scene.background = null
      renderer.setClearColor(0, 0)
      renderer.render(scene, camera)
      renderer.setRenderTarget(previous)
      renderer.autoClear = false
      renderer.render(this.surface, this.camera)
    } finally {
      renderer.setRenderTarget(previous)
      renderer.setClearColor(this.color, alpha)
      scene.background = background
      renderer.autoClear = auto
      renderer.shadowMap.autoUpdate = shadows
      camera.layers.mask = original
      meshes.forEach((node, i) => (node.layers.mask = masks[i]))
    }
  }
  dispose() {
    this.quad.geometry.dispose()
    this.quad.material.dispose()
    this.mask.dispose()
  }
}
