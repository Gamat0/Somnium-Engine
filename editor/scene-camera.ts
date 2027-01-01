// SPDX-License-Identifier: MIT
// Estado exclusivo de uma vista do editor. Não recebe o projeto nem a câmera do Stage.
import {
  Box3,
  InstancedMesh,
  Line,
  MathUtils,
  Mesh,
  OrthographicCamera,
  PerspectiveCamera,
  Points,
  SkinnedMesh,
  Vector3,
} from 'three'
import type { Object3D } from 'three'
import { part, type Scene, type Vec } from '../engine/model'

const { clamp } = MathUtils
const fov = 45
const baseSlope = Math.tan(MathUtils.degToRad(fov / 2))
const halfTurn = Math.PI / 2
const minDistance = 0.0001
const maxDistance = 1e8
const sensitivity = 0.004
const margin = 1.25
const baseSpeed = 5
const orthographic = () => new OrthographicCamera(-10, 10, 6, -6, 0.01, 5000)
const perspective = () => new PerspectiveCamera(fov, 1, 0.01, 5000)

// Box3.setFromObject inclui descendentes ocultos. A seleção pode conter
// uma malha, um grupo, um mapa de blocos, uma luz ou apenas um Transform.
export function selectionBounds(nodes: readonly Object3D[]) {
  const bounds = new Box3(),
    piece = new Box3()
  for (const root of nodes) {
    root.updateWorldMatrix(true, true)
    const family = new Box3()
    root.traverseVisible((node) => {
      if (!(node instanceof Mesh || node instanceof Line || node instanceof Points)) return
      const source = node instanceof InstancedMesh || node instanceof SkinnedMesh ? node : node.geometry
      if (!source.boundingBox || source instanceof SkinnedMesh) source.computeBoundingBox()
      if (source.boundingBox) family.union(piece.copy(source.boundingBox).applyMatrix4(node.matrixWorld))
    })
    if (family.isEmpty()) bounds.expandByPoint(root.getWorldPosition(new Vector3()))
    else bounds.union(family)
  }
  return bounds
}

export class SceneCamera {
  camera: PerspectiveCamera | OrthographicCamera
  readonly pivot = new Vector3()
  speed = baseSpeed
  private width = 1
  private height = 1
  private field = fov
  private fitAspect = 0
  private authoredHeight?: number
  private get slope() {
    return this.camera instanceof PerspectiveCamera
      ? Math.tan(MathUtils.degToRad(this.camera.fov / 2))
      : baseSlope
  }
  private yaw = 0
  private pitch = 0
  private turn?: { start: number; yaw: number; pitch: number; dx: number; dy: number }

  constructor(
    public flat: boolean,
    ortho: boolean,
    sky: boolean,
    initial?: Scene['editorView'],
  ) {
    this.camera = flat || ortho ? orthographic() : perspective()
    this.home(sky, initial)
  }

  get distance() {
    return this.camera.position.distanceTo(this.pivot)
  }

  get rightDrag() {
    if (this.flat) return 'pan'
    return this.camera instanceof OrthographicCamera ? 'orbit' : 'look'
  }

  // Normal da grade. A vista frontal usa XY e a lateral usa ZY.
  // A posição da grade e a interseção do arraste devem usar o mesmo plano.
  get gridAxis() {
    const basis = this.camera.matrixWorld.elements
    if (this.flat || Math.abs(basis[10]) > 0.9999) return 2
    return Math.abs(basis[8]) > 0.9999 ? 0 : 1
  }

  get gridLevel() {
    const axis = this.gridAxis
    return this.flat || axis === 1 ? 0 : this.pivot.getComponent(axis)
  }

  // Altura do plano perpendicular à vista que passa pelo pivô.
  get visibleHeight() {
    const c = this.camera
    return c instanceof OrthographicCamera ? (c.top - c.bottom) / c.zoom : 2 * this.distance * this.slope
  }

  resize(width: number, height: number) {
    this.width = Math.max(1, width)
    this.height = Math.max(1, height)
    const aspect = this.width / this.height
    const c = this.camera
    if (c instanceof OrthographicCamera) {
      c.top = Math.max(5.6, 9.75 / aspect)
      c.right = c.top * aspect
      c.left = -c.right
      c.bottom = -c.top
      if (this.authoredHeight) c.zoom = (c.top - c.bottom) / this.authoredHeight
    } else {
      c.aspect = aspect
      const half = MathUtils.degToRad(this.field / 2)
      c.fov =
        this.fitAspect > aspect
          ? Math.min(165, MathUtils.radToDeg(2 * Math.atan((Math.tan(half) * this.fitAspect) / aspect)))
          : this.field
    }
    c.updateProjectionMatrix()
  }

  private rotate() {
    // YXZ evita inclinar o horizonte. Nos polos o azimute continua bem definido.
    this.camera.rotation.set(this.flat ? 0 : this.pitch, this.flat ? 0 : this.yaw, 0, 'YXZ')
  }

  private place(distance: number) {
    const c = this.camera
    // Amplie o intervalo só quando necessário. A projeção do jogo é independente.
    const near = Math.max(0.000001, Math.min(distance * 0.01, 0.01), distance * 0.00001)
    const far = Math.max(5000, distance * 3)
    if (c.near !== near || c.far !== far) {
      c.near = near
      c.far = far
      c.updateProjectionMatrix()
    }
    c.position.set(0, 0, distance).applyQuaternion(c.quaternion).add(this.pivot)
    c.updateMatrixWorld()
  }

  private scale(height: number, depth: number) {
    const c = this.camera
    if (c instanceof OrthographicCamera) {
      const size = clamp(height, 2 * minDistance * baseSlope, 2 * maxDistance * baseSlope)
      if (this.authoredHeight) this.authoredHeight = size
      c.zoom = (c.top - c.bottom) / size
      c.updateProjectionMatrix()
      this.place(depth)
    } else this.place(clamp(height / (2 * this.slope), minDistance, maxDistance))
  }

  projection(flat: boolean, ortho: boolean) {
    const parallel = flat || ortho
    if (this.flat === flat && this.camera instanceof OrthographicCamera === parallel) return false
    if (this.flat !== flat) this.cancelTurn()
    const height = this.visibleHeight
    const depth = Math.max(50, this.distance, height)
    this.flat = flat
    this.authoredHeight = undefined
    this.camera = parallel ? orthographic() : perspective()
    this.resize(this.width, this.height)
    this.rotate()
    this.scale(height, depth)
    return true
  }

  snapshot(): NonNullable<Scene['editorView']> {
    const c = this.camera
    return {
      position: c.position.toArray(),
      rotation: [MathUtils.radToDeg(c.rotation.x), MathUtils.radToDeg(c.rotation.y), 0],
      focusDepth: clamp(this.distance, minDistance, maxDistance),
      camera: part(
        'camera',
        c instanceof OrthographicCamera
          ? { projection: 'orthographic', size: clamp(this.visibleHeight, 0.1, 10000) }
          : { projection: 'perspective', fov: c.fov },
      ),
    }
  }

  home(sky: boolean, initial?: Scene['editorView']) {
    this.cancelTurn()
    this.speed = baseSpeed
    this.field = initial?.camera.fov ?? fov
    this.fitAspect = initial?.fitAspect ?? 0
    this.authoredHeight = initial?.camera.projection === 'orthographic' ? initial.camera.size : undefined
    this.camera.zoom = 1
    this.resize(this.width, this.height)
    if (initial) {
      this.pitch = clamp(MathUtils.degToRad(initial.rotation[0]), -halfTurn, halfTurn)
      this.yaw = MathUtils.degToRad(initial.rotation[1])
      this.rotate()
      // Uma vista antiga guarda o olho, mas não a distância até o pivô da órbita.
      const position = new Vector3(...initial.position)
      const legacyOrtho = this.camera instanceof OrthographicCamera && !this.flat
      const depth = legacyOrtho ? -position.dot(this.camera.getWorldDirection(new Vector3())) : position.length()
      const fallback = legacyOrtho ? (depth > 0.05 ? depth : 12) : Math.max(0.1, depth || 10)
      const distance = clamp(initial.focusDepth ?? fallback, minDistance, maxDistance)
      this.pivot.set(0, 0, -distance).applyQuaternion(this.camera.quaternion).add(position)
      this.place(distance)
      return
    }
    const studio = sky && !this.flat
    this.pivot.set(0, studio ? 0.42 : 0, 0)
    const offset = (studio ? new Vector3(4.2, 3.1, 8.8) : new Vector3(5.75, 9.25, 14.7)).sub(this.pivot)
    this.yaw = Math.atan2(offset.x, offset.z)
    this.pitch = -Math.atan2(offset.y, Math.hypot(offset.x, offset.z))
    this.rotate()
    this.camera.zoom = 1
    this.camera.updateProjectionMatrix()
    this.place(this.camera instanceof OrthographicCamera ? 50 : offset.length())
  }

  align([x, y, z]: Vec, now: number) {
    if (this.flat) return
    const angle = (y ? 0 : Math.atan2(x, z)) - this.yaw
    this.turn = {
      start: now,
      yaw: this.yaw,
      pitch: this.pitch,
      dx: Math.atan2(Math.sin(angle), Math.cos(angle)),
      dy: -y * halfTurn - this.pitch,
    }
  }

  cancelTurn() {
    this.turn = undefined
  }

  animate(now: number) {
    if (!this.turn) return false
    const { start, yaw, pitch, dx, dy } = this.turn
    const t = clamp((now - start) / 200, 0, 1)
    const k = t * t * (3 - 2 * t)
    this.yaw = yaw + dx * k
    this.pitch = pitch + dy * k
    this.rotate()
    this.place(this.distance)
    if (t === 1) this.cancelTurn()
    return true
  }

  drag(mode: 'look' | 'orbit' | 'pan', dx: number, dy: number) {
    if (!Number.isFinite(dx) || !Number.isFinite(dy)) return
    this.cancelTurn()
    if (mode === 'pan') {
      const delta = new Vector3(-dx, dy, 0).multiplyScalar(this.visibleHeight / this.height)
      this.translate(delta.applyQuaternion(this.camera.quaternion))
      return
    }
    if (this.flat) return
    const radius = this.distance
    this.yaw = (this.yaw - dx * sensitivity) % (2 * Math.PI)
    this.pitch = clamp(this.pitch - dy * sensitivity, -halfTurn, halfTurn)
    this.rotate()
    if (mode === 'orbit') this.place(radius)
    else {
      const c = this.camera
      this.pivot.set(0, 0, -radius).applyQuaternion(c.quaternion).add(c.position)
      c.updateMatrixWorld()
    }
  }

  private translate(delta: Vector3) {
    this.pivot.add(delta)
    this.camera.position.add(delta)
    this.camera.updateMatrixWorld()
  }

  // Enquadre uma vez. Depois, acompanhe só o deslocamento dos pivôs mundiais.
  // Girar uma malha ou animar a escala não deve alterar o zoom.
  follow(nodes: readonly Object3D[], frame = false) {
    if (!nodes.length) return
    const center = new Vector3()
    const point = new Vector3()
    for (const node of nodes) center.add(node.getWorldPosition(point))
    center.divideScalar(nodes.length)
    if (frame) {
      const bounds = selectionBounds(nodes)
      const half = bounds.max.clone().sub(center).max(point.subVectors(center, bounds.min))
      this.frame(bounds.setFromCenterAndSize(center, half.multiplyScalar(2)))
    } else this.translate(center.sub(this.pivot))
  }

  // A simulação pode destruir o alvo. Guarde também a vista anterior para
  // quando o acompanhamento começar com o jogo já em execução.
  beforeFollow() {
    const pivot = this.pivot.clone()
    const distance = this.distance
    const height = this.authoredHeight
    const zoom = this.camera.zoom
    return () => {
      this.pivot.copy(pivot)
      this.authoredHeight = height
      this.camera.zoom = zoom
      this.resize(this.width, this.height)
      this.place(distance)
    }
  }

  zoom(factor: number, x: number, y: number) {
    this.cancelTurn()
    const height = this.visibleHeight
    this.scale(height * factor, this.distance)
    // x e y em [-1,1]. Compensa a mudança de escala sob o ponteiro.
    const delta = new Vector3((x * this.width) / this.height, y, 0).multiplyScalar(
      (height - this.visibleHeight) / 2,
    )
    this.translate(delta.applyQuaternion(this.camera.quaternion))
  }

  adjustSpeed(steps: number) {
    this.speed = clamp(this.speed * 1.25 ** -steps, 0.05, 500)
  }

  flightSpeed(boost: boolean) {
    return this.speed * (boost ? 3 : 1)
  }

  fly(keys: ReadonlySet<string>, boost: boolean, seconds: number) {
    if (this.rightDrag !== 'look' || seconds <= 0) return false
    const down = (code: string) => Number(keys.has(code))
    const velocity = new Vector3(down('KeyD') - down('KeyA'), 0, down('KeyS') - down('KeyW'))
    velocity.applyQuaternion(this.camera.quaternion)
    velocity.y += down('KeyE') - down('KeyQ')
    if (velocity.lengthSq() < 1e-12) return false
    this.cancelTurn()
    this.translate(velocity.setLength(seconds * this.flightSpeed(boost)))
    return true
  }

  frame(bounds: Box3) {
    if (bounds.isEmpty()) return
    if (this.turn) this.animate(this.turn.start + 200)
    bounds.getCenter(this.pivot)
    const half = bounds.getSize(new Vector3()).multiplyScalar(0.5)
    const inverse = this.camera.quaternion.clone().invert()
    const aspect = this.width / this.height
    const corner = new Vector3()
    let distance = minDistance,
      extent = 0,
      depth = 0
    // Cada canto tem sua própria profundidade. Isso inclui objetos alongados
    // vistos em diagonal e painéis estreitos ao lado da aba Jogo.
    for (const x of [-half.x, half.x])
      for (const y of [-half.y, half.y])
        for (const z of [-half.z, half.z]) {
          corner.set(x, y, z).applyQuaternion(inverse)
          const size = Math.max(Math.abs(corner.y), Math.abs(corner.x) / aspect) * margin
          extent = Math.max(extent, size)
          depth = Math.max(depth, corner.z)
          distance = Math.max(distance, corner.z + Math.max(minDistance, size / this.slope))
        }
    // Câmeras, luzes e objetos vazios também podem se tornar o pivô.
    if (extent < 1e-5) {
      extent = Math.max(1, 1 / aspect)
      distance = depth + extent / this.slope
    }
    if (this.camera instanceof OrthographicCamera)
      this.scale(2 * extent, Math.max(50, half.length() * 1.01 + 1))
    else this.place(Math.min(maxDistance, Math.max(distance, depth * 1.0001)))
  }
}
