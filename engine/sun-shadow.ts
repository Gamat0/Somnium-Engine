// SPDX-License-Identifier: MIT
import { Matrix4, Vector3, Vector4 } from 'three'
import type { Camera, DirectionalLight, Object3D } from 'three'

const radius = 14

// Uma projeção por câmera, compartilhada entre os sóis da mesma camada.
// A direção continua sendo definida pela luz, inclusive no modo posicional.
export class SunShadow {
  private readonly eye = new Vector3()
  private readonly forward = new Vector3()
  private readonly projection = new Matrix4()
  private readonly clip = new Vector4()
  private readonly center = new Vector3()
  private readonly origin = new Vector3()
  private readonly sun = new Vector3()
  private readonly right = new Vector3()
  private readonly up = new Vector3()
  private weightSum = 0
  private depthSum = 0

  begin(camera: Camera) {
    camera.getWorldPosition(this.eye)
    camera.getWorldDirection(this.forward)
    this.projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse)
    this.weightSum = this.depthSum = 0
  }

  receiver(root: Object3D) {
    const pivot = root.getWorldPosition(this.origin)
    const p = this.clip.set(pivot.x, pivot.y, pivot.z, 1).applyMatrix4(this.projection)
    if (p.w <= 0 || Math.max(Math.abs(p.x), Math.abs(p.y), Math.abs(p.z)) > p.w) return
    const x = p.x / p.w, y = p.y / p.w
    // Mesma janela do Direct3D. O peso se anula nas bordas da imagem,
    // evitando que um único objeto lateral puxe o mapa até a câmera.
    const window = (1 - x * x) * (1 - y * y)
    const depth = Math.max(0, pivot.sub(this.eye).dot(this.forward))
    const weight = window * window / (depth + 0.5 * radius)
    this.depthSum += weight * depth
    this.weightSum += weight
  }

  fit(light: DirectionalLight) {
    // Mesmo alcance do Direct3D. Uma câmera ortográfica pode estar a dezenas
    // de unidades do cenário, mesmo quando o enquadramento é bem pequeno.
    const depth = this.weightSum > 0 ? this.depthSum / this.weightSum : 0.75 * radius
    const focus = this.center.copy(this.eye).addScaledVector(this.forward, depth)
    const position = light.getWorldPosition(this.origin)
    const sun = light.target.getWorldPosition(this.sun).sub(position).negate().normalize()
    if (!sun.lengthSq()) sun.set(0, 0, 1)
    const { camera, mapSize } = light.shadow
    if (Math.abs(sun.y) > 0.99) camera.up.set(1, 0, 0)
    else camera.up.set(0, 1, 0)
    const x = this.right.crossVectors(camera.up, sun).normalize()
    const y = this.up.crossVectors(sun, x)
    // Alinhe a grade em espaço mundial antes de subtrair a origem da luz.
    const texel = (2 * radius) / mapSize.x
    const cx = Math.round(focus.dot(x) / texel) * texel - position.dot(x)
    const cy = Math.round(focus.dot(y) / texel) * texel - position.dot(y)
    const cz = position.dot(sun) - focus.dot(sun)
    camera.left = cx - radius
    camera.right = cx + radius
    camera.bottom = cy - radius
    camera.top = cy + radius
    // A origem de uma direcional pode ficar dentro do volume ortográfico.
    camera.near = cz - 4 * radius
    camera.far = cz + 4 * radius
    camera.updateProjectionMatrix()
  }
}
