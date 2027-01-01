// SPDX-License-Identifier: MIT
import { Frustum, Matrix4, Sphere, SpotLight, Vector3 } from 'three'
import type { Camera, Object3D, PointLight, WebGLRenderTarget } from 'three'

type Local = SpotLight | PointLight

// Duas vagas para holofotes e uma para as seis vistas da pontual.
// O alvo pertence à vaga e só fica ligado à fonte que o Three vai desenhar.
export class LocalShadows {
  readonly lights: Local[] = []
  private readonly owners: (Local | undefined)[] = []
  private readonly maps: (WebGLRenderTarget | null)[] = []
  private readonly projection = new Matrix4()
  private readonly frustum = new Frustum()
  private readonly bounds = new Sphere()
  private readonly eye = new Vector3()
  private readonly axis = new Vector3()
  private used = 0

  reset() {
    // Desvincule antes que Stage.sync remova objetos ou troque seu tipo.
    this.detach()
    this.lights.length = 0
  }

  private detach() {
    for (let i = 0; i < this.owners.length; ++i) {
      const owner = this.owners[i]
      if (!owner) continue
      this.maps[i] = owner.shadow.map
      owner.shadow.map = null
      owner.castShadow = false
      this.owners[i] = undefined
    }
  }

  select(camera: Camera, enabled: boolean, size: number, maxTextureSize: number) {
    this.detach()
    if (!enabled || !this.lights.length) return
    camera.getWorldPosition(this.eye)
    this.projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse)
    this.frustum.setFromProjectionMatrix(this.projection)
    let first: SpotLight | undefined, second: SpotLight | undefined, point: PointLight | undefined
    let best = 0,
      next = 0,
      brightest = 0
    // A lista segue a ordem da cena. Só uma pontuação maior desloca outra fonte.
    candidates: for (const light of this.lights) {
      if (!light.layers.test(camera.layers)) continue
      for (let node: Object3D | null = light; node; node = node.parent) if (!node.visible) continue candidates
      const { r, g, b } = light.color
      const power = light.intensity * Math.max(r, g, b)
      if (!(power > 0)) continue
      light.getWorldPosition(this.bounds.center)
      this.bounds.radius = light.distance || 100
      if (!this.frustum.intersectsSphere(this.bounds)) continue
      const score = power / (1 + this.eye.distanceToSquared(this.bounds.center))
      if (light instanceof SpotLight) {
        if (!this.coneReachesCamera(light)) continue
        if (score > best) {
          second = first
          next = best
          first = light
          best = score
        } else if (score > next) {
          second = light
          next = score
        }
      } else if (score > brightest) {
        point = light
        brightest = score
      }
    }
    // No WebGL a pontual usa um atlas de quatro colunas por duas linhas.
    const spotSize = Math.min(size, maxTextureSize)
    const pointSize = Math.min(512, size, Math.floor(maxTextureSize / 4))
    if (first && spotSize >= 64) this.bind(0, first, spotSize)
    if (second && spotSize >= 64) this.bind(1, second, spotSize)
    if (point && pointSize >= 64) this.bind(2, point, pointSize)
  }

  // A esfera já passou pelo frustum. Se o emissor está fora de um plano,
  // o raio do cone que chega mais longe na direção da normal precisa
  // alcançar esse plano. Um cone que só cruza a borda continua elegível.
  private coneReachesCamera(light: SpotLight) {
    const { center, radius } = this.bounds
    const axis = light.target.getWorldPosition(this.axis).sub(center).normalize()
    if (!axis.lengthSq()) return false
    const cosine = Math.cos(light.angle)
    const sine = Math.sin(light.angle)
    for (const plane of this.frustum.planes) {
      const distance = plane.distanceToPoint(center)
      if (distance >= 0) continue
      const along = plane.normal.dot(axis)
      if (along >= cosine) continue
      const across = Math.sqrt(Math.max(0, 1 - along * along))
      const extent = Math.max(0, along * cosine + across * sine)
      if (distance + radius * extent < -1e-8 * radius) return false
    }
    return true
  }

  private bind(index: number, light: Local, size: number) {
    const spot = light instanceof SpotLight
    const shadow = light.shadow
    const camera = shadow.camera
    const far = light.distance || 100
    const near = Math.min(0.05 * far, Math.max(0.001, Math.min(0.05, far / 4096)))
    if (camera.near !== near || camera.far !== far) {
      camera.near = near
      camera.far = far
      camera.updateProjectionMatrix()
    }
    shadow.mapSize.set(size, size)
    const map = this.maps[index]
    if (map) map.setSize(spot ? size : size * 4, spot ? size : size * 2)
    shadow.map = map ?? null
    this.maps[index] = null
    this.owners[index] = light
    light.castShadow = true
    this.used |= 1 << index
  }

  // A câmera seguinte reutiliza o alvo e o preenche novamente. Só libere
  // uma vaga sem uso após todas as sobreposições, evitando realocá-la por camada.
  endFrame() {
    for (let i = 0; i < this.maps.length; ++i) {
      if (this.used & (1 << i)) continue
      this.maps[i]?.dispose()
      this.maps[i] = null
    }
    this.used = 0
  }

  dispose() {
    this.reset()
    this.used = 0
    this.endFrame()
  }
}
