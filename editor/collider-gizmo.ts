// SPDX-License-Identifier: MIT
import * as T from 'three'
import type { Entity, Vec } from '../engine/model'
import { fitCapsule, shapeCode } from '../engine/body-access'

type CollisionMesh = NonNullable<NonNullable<Entity['collider']>['triangleMesh']>
const edges = new WeakMap<CollisionMesh, T.BufferAttribute>()

// Reutilize os segmentos durante a seleção e os arrastos. A cena descarta
// cada geometria ao reconstruir os gizmos, mantendo somente o atributo local.
function outlineMesh(mesh: CollisionMesh) {
  let attribute = edges.get(mesh)
  if (!attribute) {
    const shape = new T.BufferGeometry()
    shape.setAttribute('position', new T.Float32BufferAttribute(mesh.vertices.flat(), 3))
    shape.setIndex(mesh.indices)
    const lines = new T.EdgesGeometry(shape)
    attribute = lines.getAttribute('position') as T.BufferAttribute
    edges.set(mesh, attribute)
    shape.dispose()
    lines.dispose()
  }
  return new T.BufferGeometry().setAttribute('position', attribute)
}

// O grupo vive na camada do editor. A posição vem da hierarquia e o deslocamento
// usa apenas a orientação, porque já está em unidades físicas.
export class ColliderGizmo extends T.Group {
  private lastScale = new T.Vector3(NaN, NaN, NaN)
  private delta = new T.Vector3()

  constructor(
    private source: T.Object3D,
    private collider: NonNullable<Entity['collider']>,
    private flat: boolean,
  ) {
    super()
    this.rebuild()
  }

  override updateMatrixWorld(force?: boolean) {
    const node = this.source
    if (this.collider.triangleMesh && !this.flat) this.scale.copy(node.scale)
    else if (!this.lastScale.equals(node.scale)) this.rebuild()
    node.getWorldPosition(this.position)
    // Com escala não uniforme, decompor matrixWorld pode introduzir cisalhamento.
    this.quaternion.identity()
    let angle = 0
    for (let n: T.Object3D | null = node; n; n = n.parent) {
      if (this.flat) angle += n.rotation.z
      else this.quaternion.premultiply(n.quaternion)
    }
    this.delta.fromArray(this.collider.offset)
    if (this.flat) {
      this.rotation.set(0, 0, angle)
      this.delta.z = 0
    }
    this.position.add(this.delta.applyQuaternion(this.quaternion))
    super.updateMatrixWorld(force)
  }

  private rebuild() {
    for (const line of this.children) {
      if (!(line instanceof T.Line)) continue
      line.geometry.dispose()
      line.material.dispose()
    }
    this.clear()
    const collider = this.collider
    this.lastScale.copy(this.source.scale)
    const size = collider.size.map((s, i) => Math.max(0.002, Math.abs(s * this.lastScale.getComponent(i)))) as Vec
    if (this.flat) size[2] = 0.001
    const color = collider.sensor ? 0xf5c567 : 0x60ddb3
    if (collider.triangleMesh && !this.flat) {
      const lines = new T.LineSegments(
        outlineMesh(collider.triangleMesh),
        new T.LineBasicMaterial({ color, depthTest: false, depthWrite: false, transparent: true, opacity: 0.95 }),
      )
      lines.renderOrder = 200
      this.add(lines)
    } else if (collider.shape === 'capsule') {
      const d = this.flat ? 2 : 3
      const axis = shapeCode(collider, d) - 2
      fitCapsule(size, 0, d, axis)
      const r = size[axis === 0 ? 1 : 0] / 2
      const shift = size[axis] / 2 - r
      const sides = [0, 1, 2].slice(0, d).filter((k) => k !== axis)
      const outline = (points: T.Vector3[]) => {
        const line = new T.LineLoop(
          new T.BufferGeometry().setFromPoints(points),
          new T.LineBasicMaterial({ color, depthTest: false, transparent: true, opacity: 0.95 }),
        )
        line.renderOrder = 200
        this.add(line)
      }
      for (const side of sides) {
        const points: T.Vector3[] = []
        for (const sign of [1, -1])
          for (let j = 0; j <= 32; ++j) {
            const a = (j * Math.PI) / 32
            points.push(
              new T.Vector3()
                .setComponent(axis, sign * (shift + r * Math.sin(a)))
                .setComponent(side, sign * r * Math.cos(a)),
            )
          }
        outline(points)
      }
      if (d === 3)
        for (const offset of shift ? [-shift, shift] : [0])
          outline(
            Array.from({ length: 64 }, (_, j) =>
              new T.Vector3()
                .setComponent(axis, offset)
                .setComponent(sides[0], r * Math.cos((j * Math.PI) / 32))
                .setComponent(sides[1], r * Math.sin((j * Math.PI) / 32)),
            ),
          )
    } else if (collider.shape === 'sphere') {
      const radius = Math.max(0.001, Math.min(...size.slice(0, this.flat ? 2 : 3)) / 2)
      for (let j = 0; j < (this.flat ? 1 : 3); j++) {
        const pts = Array.from(
          { length: 64 },
          (_, k) =>
            new T.Vector3(
              Math.cos((k * Math.PI) / 32) * radius,
              Math.sin((k * Math.PI) / 32) * radius,
              0,
            ),
        )
        const line = new T.LineLoop(
          new T.BufferGeometry().setFromPoints(pts),
          new T.LineBasicMaterial({ color, depthTest: false, transparent: true, opacity: 0.95 }),
        )
        line.rotation.set(j === 1 ? Math.PI / 2 : 0, j === 2 ? Math.PI / 2 : 0, 0)
        line.renderOrder = 200
        this.add(line)
      }
    } else {
      const box = new T.Box3().setFromCenterAndSize(new T.Vector3(), new T.Vector3(...size))
      const helper = new T.Box3Helper(box, color)
      const material = helper.material as T.LineBasicMaterial
      material.transparent = true
      material.depthTest = false
      material.opacity = 0.94
      helper.renderOrder = 200
      this.add(helper)
    }
  }
}
