// SPDX-License-Identifier: MIT
// A cena de autoria usa o Stage do Player. Os gizmos pertencem somente ao editor.
import { useLayoutEffect, useMemo, useRef, useState } from 'react'
import * as T from 'three'
import { SceneCamera, selectionBounds } from './scene-camera'
import { SceneNavigation } from './scene-navigation'
import type { Flight } from './scene-navigation'
import { TransformControls } from 'three/addons/controls/TransformControls.js'
import {
  Box,
  Camera,
  ChevronDown,
  CircleFadingPlus,
  Globe2,
  Grid2X2,
  Hand,
  Lightbulb,
  Magnet,
  Sunset,
  Move,
  Paintbrush,
  Rotate3D,
  Scaling,
  SquareDashed,
  Sun,
  VectorSquare,
  Volume2,
} from 'lucide-react'
import { Stage, free, solarAxis } from '../engine/stage'
import { spriteMoves } from '../engine/sprites'
import { gameUi } from '../player/session'
import { translate } from '../engine/locale'
import { part, vec } from '../engine/model'
import { ColliderGizmo } from './collider-gizmo'
import type { Project, Scene, Entity, Vec } from '../engine/model'
import { previewFrame } from '../engine/animation'
import { Icon } from './ui'
import { preferences } from './hub'
import { enabled } from '../engine/world'
import type { World } from '../engine/world'
import type { Popup } from './menu'
import { Orientation } from './orientation'
import { FloatingTools, useSceneOverlays } from './scene-overlays'
import { SelectionOutline } from './overlay-selection'
import { assetDrag } from './hierarchy-ops'
import { materialDrag } from './material-controls'
import { editorGrid, editorSky } from './editor-grid'
import { SpriteBand } from '../engine/sprite-lighting'
import type { PickMode, selectedRoots } from './selection'
import { alignGrid, prepareGroup } from './group-motion'
import type { Changes } from './group-motion'
export type Tool = 'translate' | 'rotate' | 'scale' | 'pan' | 'paint'
export type TransformDraft = { source: Scene; apply: (entity: Entity) => Entity }
export type PreviewTransform = (apply?: TransformDraft['apply']) => void
export interface ViewProps {
  p: Project
  s: Scene
  e?: Entity
  hidden?: ReadonlySet<string>
  tool: Tool
  setTool: (k: Tool) => void
  mode: 'scene' | 'camera'
  select: (key: string, mode?: PickMode) => void
  group?: ReturnType<typeof selectedRoots>
  transformDraft: React.RefObject<TransformDraft | undefined>
  transformGroup: (changes: Changes) => void
  change: (id: string, v: Partial<Entity>, group?: string) => void
  log: (s: string, err?: boolean) => void
  focus: number
  follow?: number
  home: number
  saveView: (value: Scene['editorView']) => void
  resetView: () => void
  time?: number
  onDrop: (key: string, x: number, y: number, z: number) => void
  onMaterial: (key: string, id: string) => void
  thumb: (get: () => string) => void
  live: boolean
  simulation: () => World | undefined
  popup: Popup
  showCamera: () => void
}
type Options = ViewProps & {
  hidden: ReadonlySet<string>
  handles: boolean
  outline: boolean
  grid: boolean
  snap: boolean
  colliders: boolean
  paint: string
  step: number
  local: boolean
  flat: boolean
  ortho: boolean
  wireframe: boolean
  lights: boolean
  sky: boolean
  orient: (q: T.Quaternion) => void
  flight: (value: Flight | undefined) => void
  following: (active: boolean) => void
  labels: Map<string, HTMLButtonElement>
  inset: () => HTMLElement | null
  readout: () => HTMLElement | null
}
// Os olhos não mudam a ativação, o projeto salvo ou a cena do Player.
function sceneHidden(s: Scene, roots?: ReadonlySet<string>) {
  const hidden = new Set(roots)
  if (!hidden.size) return hidden
  const children = new Map<string, string[]>()
  for (const o of s.entities) {
    if (!o.parent) continue
    if (!children.has(o.parent)) children.set(o.parent, [])
    children.get(o.parent)!.push(o.id)
  }
  for (const id of hidden) for (const child of children.get(id) ?? []) hidden.add(child)
  return hidden
}
function cursor(ev: MouseEvent, canvas: HTMLCanvasElement) {
  const r = canvas.getBoundingClientRect()
  return new T.Vector2((2 * (ev.clientX - r.left)) / r.width - 1, 1 - (2 * (ev.clientY - r.top)) / r.height)
}
const point = (v: T.Vector3) => vec(+v.x.toFixed(5), +v.y.toFixed(5), +v.z.toFixed(5))
const radians = 180 / Math.PI
function wire(color: number, box: T.Box3) {
  const helper = new T.Box3Helper(box, color)
  const mat = helper.material as T.LineBasicMaterial
  mat.transparent = true
  mat.depthTest = false
  mat.opacity = 0.94
  helper.renderOrder = 200
  return helper
}
// O enquadramento de uma Cena 3D nova não cria uma vista salva no projeto.
function initialView({ s, flat, ortho }: Options): Scene['editorView'] {
  if (s.editorView || s.mode !== '3D' || s.sky !== 'skybox' || flat || ortho) return s.editorView
  return {
    position: vec(3.5, 2.7, 10),
    rotation: vec(-10, 18, 0),
    camera: part('camera', { projection: 'perspective', fov: 60 }),
  }
}
function lightRays() {
  const points: T.Vector3[] = []
  const rim = (i: number, z = 0, r = 1) => new T.Vector3(Math.cos(i * Math.PI / 24) * r, Math.sin(i * Math.PI / 24) * r, z)
  for (let i = 0; i < 48; i++) {
    points.push(rim(i), rim(i + 1))
    if (i % 8) continue
    const tip = rim(i, -2.7)
    points.push(rim(i), tip, tip, rim(i, -2.32, 0.86), tip, rim(i, -2.32, 1.14))
  }
  const rays = new T.LineSegments(
    new T.BufferGeometry().setFromPoints(points),
    new T.LineBasicMaterial({ color: 0xffcc66, transparent: true, opacity: 0.95, depthTest: false, depthWrite: false }),
  )
  rays.renderOrder = 201
  rays.visible = false
  return rays
}
class View {
  private stage: Stage
  private rig: SceneCamera
  snapshot(){return this.rig.snapshot()}
  private navigation!: SceneNavigation
  private get editor() {
    return this.rig.camera
  }
  private get flat() {
    return this.rig.flat
  }
  private gizmo: TransformControls
  private dims: ResizeObserver
  private layer = new T.Group()
  private bounds = new T.Group()
  private pivot = new T.Object3D()
  private motion: ReturnType<typeof prepareGroup>
  private outlined: T.Object3D[] = []
  private grid = editorGrid()
  private sky = editorSky()
  private rays = lightRays()
  private outline = new SelectionOutline()
  private raf = 0
  private dirty = true
  private moving = false
  private alive = true
  private dragging = false
  private transformDraft?: TransformDraft
  private distance = 0
  private down?: T.Vector2
  private startPoint?: T.Vector3
  private offset?: T.Vector3
  private lastCell = ''
  private controller = new AbortController()
  private lastFocus = 0
  private lastFollow?: number
  private tracked?: { scene: string; ids: string[]; simulationOnly: boolean }
  private restoreFollow?: () => void
  private lastHome = 0
  private frameSkip = 0
  private lastDirection = new T.Quaternion(0, 0, 0, 0)
  private shaded = new WeakMap<T.Material, boolean>()
  private step = 0.5
  private time = 0
  constructor(
    private canvas: HTMLCanvasElement,
    private current: () => Options,
  ) {
    const opt = this.current()
    this.lastFocus = opt.focus
    this.lastFollow = opt.follow
    this.lastHome = opt.home
    this.stage = new Stage(
      canvas,
      (msg) => this.current().log(msg, true),
      () => this.mark(),
    )
    this.rig = new SceneCamera(opt.flat, opt.ortho, opt.sky, initialView(opt))
    this.gizmo = new TransformControls(this.editor, canvas)
    this.gizmo.setSize(0.83)
    this.gizmo.setColors('#f34e60', '#5bd477', '#539aff', '#ffcf4f')
    this.gizmo.addEventListener('change', this.mark)
    this.gizmo.addEventListener('dragging-changed', (ev) => {
      this.dragging = !!ev.value
    })
    this.gizmo.addEventListener('mouseDown', () => {
      this.down = undefined
    })
    this.gizmo.addEventListener('mouseUp', () => {
      this.commit()
      this.down = undefined
    })
    this.gizmo.addEventListener('objectChange', () => this.motion?.apply())
    this.layer.add(this.sky, this.grid, this.rays, this.gizmo.getHelper(), this.bounds, this.pivot)
    this.configureGrid()
    this.stage.scene.add(this.layer)
    this.dims = new ResizeObserver(this.resize)
    this.dims.observe(canvas.parentElement!)
    this.bind()
    this.resize()
    this.update()
    this.raf = requestAnimationFrame(this.loop)
  }
  private mark = () => {
    this.dirty = true
  }
  private resize = () => {
    const node = this.canvas.parentElement!
    const w = Math.max(1, node.clientWidth),
      h = Math.max(1, node.clientHeight)
    this.stage.resize(w, h)
    if (!node.clientWidth || !node.clientHeight) this.navigation.stop()
    else this.rig.resize(w, h)
    this.mark()
  }
  private configureGrid() {
    const { sky, step, snap, s } = this.current()
    this.sky.visible = sky && !this.flat && (!s.sky || s.sky === 'clear') && this.editor instanceof T.PerspectiveCamera
    const uniforms = this.grid.material.uniforms
    uniforms.intensity.value = this.flat ? 0.37 : sky ? 0.82 : 0.26
    if (this.flat) uniforms.ink.value.set(0.55, 0.64, 0.76)
    else uniforms.ink.value.set(0.17, 0.21, 0.28)
    uniforms.spacing.value = snap ? step : 1
  }
  align(axis: Vec) {
    this.releaseFollow(true)
    this.rig.align(axis, performance.now())
    this.mark()
  }
  private center(nodes: T.Object3D[]) {
    this.releaseFollow(true)
    this.rig.frame(selectionBounds(nodes))
    this.mark()
  }
  private releaseFollow(manual = false) {
    if (manual) this.restoreFollow = undefined
    if (!this.tracked) return
    this.tracked = undefined
    this.current().following(false)
  }
  private updateFollow(opt: Options, scene: Scene) {
    const toggle = this.lastFollow !== opt.follow
    this.lastFollow = opt.follow
    if (!this.tracked && !toggle) return
    const members = opt.group?.members ?? (opt.e ? [opt.e] : [])
    if (
      (!opt.live && (opt.mode === 'camera' || this.tracked?.simulationOnly)) ||
      scene.id !== opt.s.id ||
      !members.length ||
      members.some((o) => o.ui || opt.hidden.has(o.id) || !this.stage.items.has(o.id))
    )
      return this.releaseFollow()
    const ids = members.map((o) => o.id)
    if (this.tracked) {
      const target = this.tracked
      if (
        toggle ||
        target.scene !== scene.id ||
        target.ids.length !== ids.length ||
        ids.some((id, i) => target.ids[i] !== id)
      )
        return this.releaseFollow()
    } else {
      if (opt.mode !== 'scene') return
      this.resize()
      this.tracked = { scene: scene.id, ids, simulationOnly: opt.live }
      opt.following(true)
    }
    if (opt.live) this.restoreFollow ??= this.rig.beforeFollow()
    this.rig.follow(ids.map((id) => this.stage.items.get(id)!.root), toggle)
  }
  private location(ev: MouseEvent, z?: number) {
    const ray = new T.Raycaster()
    ray.setFromCamera(cursor(ev, this.canvas), this.editor)
    const normal = new T.Vector3().setComponent(this.rig.gridAxis, 1)
    const plane = new T.Plane(normal, -(z ?? this.rig.gridLevel))
    return ray.ray.intersectPlane(plane, new T.Vector3())
  }
  private commit() {
    const opt = this.current()
    if (opt.group) {
      if (!this.motion || opt.live) return
      const updates = this.motion.apply(true)
      if (updates?.size) opt.transformGroup(updates)
      else {
        if (!updates)
          opt.log('Transformação de grupo recusada. Confira os limites e as escalas dos pais.', true)
        this.motion.reset()
        this.mark()
      }
      return
    }
    const { change, e } = this.current(),
      node = e && this.stage.items.get(e.id)?.root
    if (!node || !e || e.locked || this.current().live || this.current().hidden.has(e.id)) return
    const { x, y, z } = node.rotation
    const next = {
      position: point(node.position),
      rotation: point(new T.Vector3(x * radians, y * radians, z * radians)),
      scale: point(node.scale),
    }
    if (
      Object.values(next)
        .flat()
        .some((n) => !Number.isFinite(n) || Math.abs(n) > 1e6)
    ) {
      this.current().log('Transformação fora dos limites. O objeto voltou ao estado anterior.', true)
      queueMicrotask(() => {
        if (this.alive) this.update()
      })
      return
    }
    const changed = (['position', 'rotation', 'scale'] as const).some((k) =>
      next[k].some((v, i) => Math.abs(v - e[k][i]) > 1e-5),
    )
    if (changed) change(e.id, next)
  }
  private abortTransform = () => {
    if (!this.dragging && !this.startPoint) return
    this.motion?.reset()
    if (this.dragging) {
      this.gizmo.reset()
      this.gizmo.pointerUp(null)
    }
    this.startPoint = this.offset = this.down = undefined
    this.update()
  }
  private feedback() {
    const { e, tool, readout } = this.current(),
      label = readout()
    if (!label) return
    const root = this.motion ? this.pivot : e && this.stage.items.get(e.id)?.root
    if (!root || (!this.dragging && !(this.startPoint && this.distance >= 0.008))) {
      label.hidden = true
      return
    }
    const rotation = tool === 'rotate',
      scale = tool === 'scale'
    const v = rotation ? root.rotation : scale ? root.scale : root.position
    const text = [v.x, v.y, v.z].map(
      (n, i) =>
        'XYZ'[i] + ' ' + (n * (rotation ? radians : 1)).toFixed(2).replace('.', ',') + (rotation ? '°' : ''),
    )
    label.textContent = (rotation ? 'Rotação' : scale ? 'Escala' : 'Posição') + '    ' + text.join('    ')
    label.hidden = false
  }
  private paint(ev: PointerEvent) {
    const { e, change, paint } = this.current()
    if (!e?.tiles || e.locked || this.current().hidden.has(e.id)) return
    const node = this.stage.items.get(e.id)?.root
    if (!node) return
    const origin = node.getWorldPosition(new T.Vector3())
    const normal = new T.Vector3(0, 0, 1).applyQuaternion(node.getWorldQuaternion(new T.Quaternion()))
    const ray = new T.Raycaster()
    ray.setFromCamera(cursor(ev, this.canvas), this.editor)
    const plane = new T.Plane().setFromNormalAndCoplanarPoint(normal, origin)
    const p = ray.ray.intersectPlane(plane, new T.Vector3())
    if (!p) return
    const local = node.worldToLocal(p)
    const key = Math.round(local.x / e.tiles.cell) + ',' + Math.round(local.y / e.tiles.cell)
    if (this.lastCell === key) return
    this.lastCell = key
    const data = { ...e.tiles.data }
    if (ev.buttons === 2 || ev.shiftKey) delete data[key]
    else data[key] = paint
    change(e.id, { tiles: { ...e.tiles, data } }, 'paint.' + e.id)
  }
  private bind() {
    const c = this.canvas
    const opts = { signal: this.controller.signal }
    c.addEventListener('contextmenu', (ev) => ev.preventDefault(), opts)
    c.addEventListener('pointercancel', this.abortTransform, opts)
    window.addEventListener('blur', this.abortTransform, opts)
    this.navigation = new SceneNavigation(
      c,
      this.rig,
      {
        state: this.current,
        busy: () => this.dragging || !!this.startPoint,
        cancelPick: () => {
          this.down = undefined
          this.gizmo.axis = null
        },
        mark: () => {
          this.releaseFollow(true)
          this.mark()
        },
        flight: this.current().flight,
      },
      this.controller.signal,
    )
    window.addEventListener(
      'keydown',
      (ev) => {
        if (ev.key === 'Escape' && (this.dragging || this.startPoint)) {
          ev.preventDefault()
          ev.stopPropagation()
          this.abortTransform()
        }
      },
      { ...opts, capture: true },
    )
    c.addEventListener(
      'pointerdown',
      (ev) => {
        const opt = this.current()
        const snap = opt.snap || ev.ctrlKey
        this.gizmo.translationSnap = snap ? this.step : null
        this.gizmo.rotationSnap = snap ? Math.PI / 12 : null
        this.gizmo.scaleSnap = snap ? 0.1 : null
      },
      { ...opts, capture: true },
    )
    c.addEventListener(
      'pointerdown',
      (ev) => {
        const opt = this.current()
        if (
          opt.live ||
          ev.altKey ||
          opt.mode === 'camera' ||
          opt.tool === 'pan' ||
          this.dragging ||
          (this.gizmo.enabled && this.gizmo.axis)
        )
          return
        if (opt.tool === 'paint') {
          if (ev.buttons === 1 || ev.buttons === 2) {
            this.lastCell = ''
            this.paint(ev)
          }
          return
        }
        if (ev.button !== 0) return
        this.down = cursor(ev, c)
        this.distance = 0
        const e = this.stage.pick(this.down.x, this.down.y, this.editor, true)
        if (
          this.flat &&
          e &&
          opt.tool === 'translate' &&
          opt.time === undefined &&
          !ev.ctrlKey &&
          !ev.metaKey &&
          !ev.shiftKey
        ) {
          const included = opt.group?.ids.has(e.id)
          if (included && !this.motion) return
          const root = included ? this.pivot : this.stage.items.get(e.id)?.root
          this.offset = root?.getWorldPosition(new T.Vector3())
          this.startPoint = this.location(ev, this.offset?.z) ?? undefined
          if (!included && opt.e?.id !== e.id) opt.select(e.id)
          c.setPointerCapture(ev.pointerId)
        }
      },
      opts,
    )
    c.addEventListener(
      'pointermove',
      (ev) => {
        const opt = this.current()
        if (opt.mode === 'camera' || opt.live) return
        if (opt.tool === 'paint' && !ev.altKey && (ev.buttons === 1 || ev.buttons === 2)) {
          this.paint(ev)
          return
        }
        if (!this.down || this.dragging) return
        this.distance = Math.max(this.distance, this.down.distanceTo(cursor(ev, c)))
        if (this.distance < 0.008 || !ev.buttons || !this.startPoint || !this.offset || !opt.e) return
        const p = this.location(ev, this.offset.z),
          obj = this.motion ? this.pivot : this.stage.items.get(opt.e.id)?.root
        if (!p || !obj || opt.e.locked) return
        p.sub(this.startPoint).add(this.offset)
        if (opt.snap || ev.ctrlKey) {
          p.x = Math.round(p.x / this.step) * this.step
          p.y = Math.round(p.y / this.step) * this.step
        }
        if (obj.parent) obj.parent.worldToLocal(p)
        obj.position.copy(p)
        this.motion?.apply()
        this.mark()
      },
      opts,
    )
    c.addEventListener(
      'pointerup',
      (ev) => {
        if (ev.button !== 0) return
        const opt = this.current()
        if (this.down && opt.mode === 'scene' && opt.tool !== 'pan' && !this.dragging) {
          if (this.distance < 0.008)
            opt.select(this.stage.pick(this.down.x, this.down.y, this.editor, true)?.id ?? '', {
              toggle: ev.ctrlKey || ev.metaKey || ev.shiftKey,
            })
          else if (this.startPoint) this.commit()
        }
        this.down = this.startPoint = this.offset = undefined
        this.mark()
      },
      opts,
    )
    c.addEventListener(
      'dblclick',
      (ev) => {
        const { mode, tool } = this.current()
        if (ev.button !== 0 || ev.altKey || mode === 'camera' || tool === 'paint' || tool === 'pan') return
        const { x, y } = cursor(ev, c)
        const e = this.stage.pick(x, y, this.editor, true)
        if (e) this.center([this.stage.items.get(e.id)!.root])
      },
      opts,
    )
    c.addEventListener('dragover', (ev) => ev.preventDefault(), opts)
    c.addEventListener(
      'drop',
      (ev) => {
        ev.preventDefault()
        const mat = ev.dataTransfer?.getData(materialDrag)
        if (mat && !this.current().live && this.current().mode === 'scene') {
          const point = cursor(ev, c)
          this.current().onMaterial(mat, this.stage.pick(point.x, point.y, this.editor, true)?.id ?? '')
          return
        }
        const key = ev.dataTransfer?.getData(assetDrag)
        if (!key || this.current().live || this.current().mode === 'camera') return
        const p = this.location(ev)
        if (p) {
          if (this.current().snap) p.divideScalar(this.step).round().multiplyScalar(this.step)
          this.current().onDrop(key, ...point(p))
        }
      },
      opts,
    )
  }
  private display(authored: boolean) {
    const opt = this.current(),
      wireframe = opt.wireframe && !authored
    this.stage.sceneLighting = authored || opt.lights
    this.stage.showSky = authored || (this.flat ? opt.s.sky === 'lagoon' : opt.sky)
    for (const item of this.stage.items.values()) {
      if (item.source) {
        item.root.visible = item.source.active && (authored || opt.live || !opt.hidden.has(item.source.id))
      }
      if (item.light) item.light.visible = this.stage.sceneLighting ||
        (item.light instanceof T.DirectionalLight && (opt.s.sky === 'skybox' || !!opt.s.sun))
      if (!item.source?.mesh) continue
      const materials = (node: T.Object3D) => {
        if (!(node instanceof T.Mesh)) return
        for (const mat of Array.isArray(node.material) ? node.material : [node.material]) {
          if (!('wireframe' in mat)) continue
          if (!this.shaded.has(mat)) this.shaded.set(mat, mat.wireframe)
          mat.wireframe = wireframe || this.shaded.get(mat)
        }
      }
      if (item.mesh) materials(item.mesh)
      else if (item.source?.mesh.shape === 'model') item.root.traverse(materials)
    }
    if (!authored && !opt.lights) this.stage.ambient.intensity = 2.6
    else if (!opt.live) this.stage.ambient.intensity = opt.s.power
  }
  update() {
    if (this.dragging) return
    const opt = this.current(),
      e = opt.e
    const preview = opt.mode === 'camera'
    if (!opt.live && this.restoreFollow) {
      this.restoreFollow()
      this.restoreFollow = undefined
    }
    if (preview || this.flat !== opt.flat || this.lastHome !== opt.home) this.navigation.stop()
    this.step = opt.step
    const restore = this.lastHome !== opt.home ? opt.s.editorView : undefined
    if (
      this.rig.projection(
        restore ? opt.s.mode === '2D' && restore.camera.projection === 'orthographic' : opt.flat,
        restore ? restore.camera.projection === 'orthographic' : opt.ortho,
      )
    ) {
      this.navigation.stop()
      this.releaseFollow(true)
      this.gizmo.camera = this.editor
    }
    let scene = (opt.live ? opt.simulation()?.scene : undefined) ?? opt.s
    if (opt.time !== undefined && e?.animator) {
      const sampleEntity = previewFrame(e, opt.time)
      scene = { ...scene, entities: scene.entities.map((v) => (v.id === e.id ? sampleEntity : v)) }
    }
    this.transformDraft = opt.transformDraft.current
    if (!opt.live && this.transformDraft?.source === opt.s)
      scene = { ...scene, entities: scene.entities.map(this.transformDraft.apply) }
    this.stage.sync(scene, opt.p)
    this.updateFollow(opt, scene)
    this.moving = scene.entities.some(
      (o) => o.particles || o.mesh?.shape === 'model' || (o.mesh && spriteMoves(o.mesh)),
    )
    this.display(preview)
    this.layer.visible = !preview
    this.grid.visible = opt.grid
    this.configureGrid()
    const edit = !opt.live && opt.tool !== 'pan' && opt.tool !== 'paint' && !preview && opt.time === undefined
    this.canvas.style.cursor = opt.tool === 'pan' ? 'grab' : opt.tool === 'paint' ? 'crosshair' : 'default'
    const roots = opt.group?.roots ?? (e ? [e] : [])
    const visible = roots.flatMap((entity) => {
      if (entity.ui || opt.hidden.has(entity.id)) return []
      const node = this.stage.items.get(entity.id)?.root
      return node ? [{ entity, node }] : []
    })
    this.outlined = visible.map((v) => v.node)
    this.motion =
      opt.group &&
      edit &&
      visible.length === roots.length &&
      !opt.group.members.some((o) => o.locked || o.ui || opt.hidden.has(o.id))
        ? prepareGroup(this.pivot, visible, opt.local)
        : undefined
    const target = opt.group ? (this.motion ? this.pivot : undefined) : this.outlined[0]
    if (target && edit && opt.handles && !e?.locked && !e?.ui) {
      this.gizmo.setSpace(opt.local ? 'local' : 'world')
      this.gizmo.enabled = true
      this.gizmo.setMode(opt.tool as 'translate' | 'rotate' | 'scale')
      this.gizmo.showX = this.gizmo.showY = !this.flat || opt.tool !== 'rotate'
      this.gizmo.showZ = !this.flat || opt.tool === 'rotate'
      this.gizmo.translationSnap = opt.snap ? this.step : null
      this.gizmo.rotationSnap = opt.snap ? Math.PI / 12 : null
      this.gizmo.scaleSnap = opt.snap ? 0.1 : null
      if (this.gizmo.object !== target) this.gizmo.attach(target)
    } else {
      this.gizmo.enabled = false
      this.gizmo.detach()
    }
    if (this.lastFocus !== opt.focus && !preview && this.outlined.length) {
      // F pode abrir a Cena a partir de outra aba com proporção diferente.
      this.resize()
      this.center(this.outlined)
    }
    if (this.lastHome !== opt.home) {
      this.releaseFollow(true)
      this.rig.home(opt.sky, initialView(opt))
    }
    this.lastHome = opt.home
    this.lastFocus = opt.focus
    for (const old of [...this.bounds.children]) free(old)
    if (!preview && !opt.live) {
      for (const ent of scene.entities) {
        if (opt.hidden.has(ent.id)) continue
        if (ent.id === e?.id && ent.light?.type === 'spot2d' && opt.handles) {
          // Reutilize a direção e os limites reais do shader. O guia continua
          // visível durante o ajuste de intensidade, mesmo com a luz apagada.
          const node = this.stage.items.get(ent.id)?.root
          const band = new SpriteBand()
          if (node) band.addLocal(ent.light, node, new T.Color(0xffffff))
          if (node && band.count) {
            const [x, y, inner, outer] = band.radii
            const [dx, dy, start, end] = band.cones
            const bearing = Math.atan2(dy, dx)
            const center = node.getWorldPosition(new T.Vector3())
            const arc = (radius: number, angle: number, opacity: number) => {
              const points = Array.from({ length: 97 }, (_, i) => {
                const a = bearing + angle * (i / 48 - 1)
                return new T.Vector3(x + radius * Math.cos(a), y + radius * Math.sin(a), center.z)
              })
              if (angle < Math.PI) {
                points.unshift(center)
                points.push(center)
              }
              const line = new T.Line(
                new T.BufferGeometry().setFromPoints(points),
                new T.LineBasicMaterial({ color: 0xffd282, depthTest: false, depthWrite: false, transparent: true, opacity }),
              )
              line.renderOrder = 200
              this.bounds.add(line)
            }
            arc(outer, end, 0.95)
            if (inner > 0 && inner < outer) arc(inner, end, 0.65)
            if (start > 0 && start < end && end < Math.PI) arc(outer, start, 0.38)
          }
        }
        if (ent.collider && (opt.colliders || ent.id === e?.id)) {
          const node = this.stage.items.get(ent.id)?.root
          if (node) this.bounds.add(new ColliderGizmo(node, ent.collider, scene.mode === '2D'))
        }
        if (ent.camera && ent.id === scene.camera && (this.flat || ent.id === e?.id)) {
          if (this.flat) {
            const h = ent.camera!.size
            this.bounds.add(
              wire(
                0x93b8c5,
                new T.Box3().setFromCenterAndSize(
                  new T.Vector3(ent.position[0], ent.position[1], 0),
                  new T.Vector3((h * opt.p.width) / opt.p.height, h, 0.001),
                ),
              ),
            )
          } else {
            const camera = this.stage.camera.clone()
            if (camera instanceof T.PerspectiveCamera || camera instanceof T.OrthographicCamera) {
              camera.far = Math.min(25, Math.max(4, camera.position.length()))
              camera.updateProjectionMatrix()
              camera.updateMatrixWorld()
            }
            const helper = new T.CameraHelper(camera)
            const mat = helper.material as T.LineBasicMaterial
            mat.transparent = true
            mat.opacity = 0.65
            this.bounds.add(helper)
          }
        }
      }
    }
    opt.thumb(() => this.thumbnail())
    this.mark()
  }
  alignToGrid(axes: string, together: boolean) {
    const opt = this.current()
    if (opt.live || opt.mode !== 'scene' || opt.time !== undefined || this.dragging || this.startPoint) return
    const items = new Map(opt.s.entities.map((obj) => [obj.id, obj]))
    const roots = opt.group?.roots ?? (opt.e ? [opt.e] : [])
    const parts = roots.flatMap((entity) => {
      if (entity.ui || entity.locked || opt.hidden.has(entity.id) || !enabled(entity, items)) return []
      const node = this.stage.items.get(entity.id)?.root
      return node ? [{ entity, node }] : []
    })
    if (!parts.length) return opt.log('Selecione objetos visíveis, ativos e desbloqueados.')
    const changes = alignGrid(parts, opt.step, axes, together)
    if (!changes) return opt.log('Alinhamento cancelado. Confira a escala dos pais e os limites de posição.', true)
    if (changes.size) opt.transformGroup(changes)
    else opt.log('A seleção já está alinhada nos eixos escolhidos.')
  }
  private markers() {
    const pos = new T.Vector3()
    for (const [id, button] of this.current().labels) {
      const target = this.stage.items.get(id)
      if (!target) continue
      target.root.getWorldPosition(pos).project(this.editor)
      button.hidden = Math.max(Math.abs(pos.x), Math.abs(pos.y)) > 0.968 || Math.abs(pos.z) > 1
      if (!button.hidden) {
        button.style.left = (pos.x + 1) * 50 + '%'
        button.style.top = (1 - pos.y) * 50 + '%'
      }
    }
  }
  private cameraInset(time: number) {
    const el = this.current().inset()
    if (!el || !el.clientWidth || !el.clientHeight) return
    // O mesmo renderizador desenha uma segunda vista no retângulo da prévia.
    // A simulação e os scripts não são iniciados para mostrar este quadro.
    const box = el.getBoundingClientRect(),
      frame = this.canvas.getBoundingClientRect()
    const renderer = this.stage.renderer
    const area = new T.Vector4(
      Math.round(box.x - frame.x),
      Math.round(frame.bottom - box.bottom),
      el.clientWidth,
      el.clientHeight,
    )
    const previous = renderer.getViewport(new T.Vector4())
    try {
      this.layer.visible = false
      this.display(true)
      renderer.setScissor(area)
      renderer.setViewport(area)
      renderer.setScissorTest(true)
      this.stage.draw(time)
    } finally {
      renderer.setScissorTest(false)
      renderer.setViewport(previous)
      this.layer.visible = true
      this.display(false)
    }
  }
  private thumbnail() {
    this.layer.visible = false
    this.display(true)
    try {
      this.stage.resize(576, Math.round((576 * this.current().p.height) / this.current().p.width))
      this.stage.draw(0)
      return this.stage.thumbnail()
    } finally {
      this.layer.visible = this.current().mode === 'scene'
      this.display(!this.layer.visible)
      this.resize()
      this.mark()
    }
  }
  private loop = (now: number) => {
    if (!this.alive) return
    const opt = this.current()
    // Consome só o último movimento do quadro, sem renderizar todo o editor.
    if (this.transformDraft !== opt.transformDraft.current) this.update()
    this.navigation.tick(now)
    if (
      !(opt.live && opt.mode === 'camera') &&
      (this.dirty || ((opt.live || this.moving) && now - this.frameSkip > 55))
    ) {
      const world = opt.live && opt.simulation()
      if (world) {
        this.stage.sync(world.scene, opt.p)
        this.updateFollow(opt, world.scene)
        this.display(false)
      }
      if (!this.lastDirection.equals(this.editor.quaternion)) {
        this.lastDirection.copy(this.editor.quaternion)
        opt.orient(this.lastDirection.clone())
      }
      this.time = world ? world.time : now / 1000
      this.grid.material.uniforms.normalAxis.value = this.rig.gridAxis
      // Em 2D as linhas continuam acima das camadas de sprites.
      this.grid.material.uniforms.level.value = this.flat ? 2.9 : this.rig.gridLevel
      const selected = opt.e
      const sun = !opt.live && selected?.light?.type === 'sun' &&
        (opt.s.sky === 'skybox' || opt.s.sun === selected.id || selected.light.aimFromRotation)
        ? this.stage.items.get(selected.id)?.root : undefined
      this.rays.visible = opt.handles && !!sun && sun.visible && !!selected && !opt.hidden.has(selected.id)
      if (this.rays.visible && sun) {
        sun.getWorldPosition(this.rays.position)
        this.rays.quaternion.setFromUnitVectors(new T.Vector3(0,0,1), solarAxis(sun, new T.Vector3()))
        const height = this.editor instanceof T.OrthographicCamera
          ? (this.editor.top - this.editor.bottom) / this.editor.zoom
          : 2 * Math.tan(this.editor.fov * Math.PI / 360) * this.rays.position.distanceTo(this.editor.position)
        this.rays.scale.setScalar(height * 0.05)
      }
      this.stage.draw(opt.time ?? this.time, opt.mode === 'camera' ? this.stage.camera : this.editor)
      if (!opt.live && opt.mode === 'scene') {
        if (opt.outline && this.outlined.length)
          this.outline.draw(this.stage.renderer, this.stage.scene, this.editor, this.outlined)
        this.markers()
        this.feedback()
        if (opt.e?.camera && opt.s.camera === opt.e.id) this.cameraInset(opt.time ?? this.time)
      }
      this.dirty = false
      this.frameSkip = now
    }
    this.raf = requestAnimationFrame(this.loop)
  }
  dispose() {
    this.alive = false
    cancelAnimationFrame(this.raf)
    this.controller.abort()
    this.dims.disconnect()
    this.gizmo.detach()
    this.gizmo.dispose()
    this.outline.dispose()
    free(this.layer)
    this.stage.dispose()
  }
}
export function Viewport(props: ViewProps) {
  const { p, s, e, tool, setTool, mode, live, popup } = props
  const overlays = useSceneOverlays(popup)
  const hidden = useMemo(() => sceneHidden(s, live ? undefined : props.hidden), [s, live, props.hidden])
  const [grid, setGrid] = useState(() => preferences().grid)
  const [snap, setSnap] = useState(() => preferences().snap)
  const [step, increment] = useState(() => preferences().step || 0.5)
  const [together, keepTogether] = useState(false)
  const [colliders, setColliders] = useState(false)
  const [paint, brush] = useState('#62bcf2')
  const [flat, setFlat] = useState(s.mode === '2D' && s.editorView?.camera.projection !== 'perspective')
  const [ortho, orthographic] = useState(s.mode!=='2D'&&s.editorView?.camera.projection==='orthographic')
  const homeRequest=useRef(props.home)
  useLayoutEffect(()=>{
    if(homeRequest.current===props.home)return
    homeRequest.current=props.home
    if(s.editorView){
      setFlat(s.mode==='2D'&&s.editorView.camera.projection==='orthographic')
      orthographic(s.mode!=='2D'&&s.editorView.camera.projection==='orthographic')
    }
  },[props.home,s.mode,s.editorView])
  const [direction, orient] = useState(() => new T.Quaternion())
  const [flight, setFlight] = useState<Flight>()
  const [following, setFollowing] = useState(false)
  const [local, space] = useState(false)
  const [wireframe, wire] = useState(false)
  const [lights, light] = useState(true)
  const authoredSky = s.sky === 'skybox' || s.sky === 'lagoon'
  const defaultSky = s.mode === '3D' && (authoredSky || (!s.sky && s.background === '#94adc9'))
  const [sky, setSky] = useState(defaultSky)
  useLayoutEffect(() => setSky(defaultSky), [s.id, s.sky, defaultSky])
  const labels = useRef(new Map<string, HTMLButtonElement>())
  const inset = useRef<HTMLElement>(null)
  const readout = useRef<HTMLDivElement>(null)
  const current = useRef<Options>(null!)
  const node = useRef<HTMLCanvasElement>(null)
  const view = useRef<View>(null)
  const [fail, error] = useState('')
  current.current = {
    ...props,
    hidden,
    handles: overlays.state.handles,
    outline: overlays.state.outline,
    grid,
    snap,
    colliders,
    paint,
    flat,
    ortho,
    step,
    local,
    orient,
    flight: setFlight,
    following: setFollowing,
    wireframe,
    lights,
    sky,
    labels: labels.current,
    inset: () => inset.current,
    readout: () => readout.current,
  }
  useLayoutEffect(() => {
    try {
      view.current = new View(node.current!, () => current.current)
    } catch (reason) {
      error(String(reason))
      props.log(String(reason), true)
    }
    return () => view.current?.dispose()
  }, [])
  useLayoutEffect(() => {
    view.current?.update()
  }, [
    hidden,
    overlays.state,
    s,
    e,
    p,
    props.time,
    props.group,
    props.focus,
    props.follow,
    props.home,
    tool,
    mode,
    grid,
    colliders,
    snap,
    flat,
    ortho,
    step,
    local,
    wireframe,
    lights,
    sky,
    live,
  ])
  const entities = new Map(s.entities.map((o) => [o.id, o]))
  const gridRoots = (props.group?.roots ?? (e ? [e] : [])).filter(
    (o) => !o.locked && !o.ui && !hidden.has(o.id) && enabled(o, entities),
  )
  const canAlign = gridRoots.length > 0 && !live && mode === 'scene' && props.time === undefined
  const markers =
    live || flat || mode === 'camera' || !overlays.state.markers
      ? []
      : s.entities.filter(
          (o) =>
            o.id !== e?.id &&
            !hidden.has(o.id) &&
            !o.mesh &&
            !o.locked &&
            (o.camera || o.light || o.sound) &&
            enabled(o, entities),
        )
  const layers = s.entities.filter((o) => o.ui && enabled(o, entities))
  const initialHealth = s.entities.find((o) => o.controller && enabled(o, entities))?.controller?.health ?? 3
  const previewText = (text: string) =>
    translate(p, text).replace(/\{([\w.-]+)\}/g, (_, key) => String(key === 'health' ? initialHealth : 0))
  const [area, size] = useState([0, 0])
  const frame = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const observer = new ResizeObserver(([entry]) => {
      const r = entry.contentRect,
        w = Math.min(r.width, (r.height * p.width) / p.height)
      size([w, (w * p.height) / p.width])
    })
    observer.observe(frame.current!)
    return () => observer.disconnect()
  }, [p.width, p.height])
  function dragUi(ev: React.PointerEvent<HTMLDivElement>, layer: Entity) {
    if (layer.locked || !layer.ui || ev.button !== 0 || live) return
    const target = ev.currentTarget,
      [x, y] = [ev.clientX, ev.clientY],
      ui = layer.ui
    props.select(layer.id)
    target.setPointerCapture(ev.pointerId)
    target.onpointermove = (evt) => {
      const nextX = ui.x + (100 * (evt.clientX - x)) / area[0],
        nextY = ui.y + (100 * (evt.clientY - y)) / area[1]
      props.change(layer.id, { ui: { ...ui, x: +nextX.toFixed(2), y: +nextY.toFixed(2) } }, 'ui.' + layer.id)
    }
    target.onlostpointercapture = () => {
      target.onpointermove = null
    }
  }
  return (
    <div className={'world-view' + (live && mode === 'camera' ? ' covered' : '')}>
      {mode === 'scene' && (
        <div className="scene-tools sn-scene-tools" role="group" aria-label="Controles da cena">
          <button
            className="scene-space"
            title="Alternar eixos locais e globais"
            aria-pressed={local}
            onClick={() => space(!local)}
          >
            {local ? <Box size={14} /> : <Globe2 size={14} />}
            <span>{local ? 'Local' : 'Global'}</span>
          </button>
          <i />
          <Icon title="Grade" icon={Grid2X2} active={grid} aria-pressed={grid} size={14} onClick={() => setGrid(!grid)} />
          <Icon
            title={'Encaixar a cada ' + step.toLocaleString('pt-BR') + ' unidade'}
            icon={Magnet}
            active={snap}
            aria-pressed={snap}
            size={14}
            onClick={() => setSnap(!snap)}
          />
          <button
            className="snap-step"
            aria-label="Intervalo de encaixe"
            aria-haspopup="menu"
            title="Intervalo de encaixe"
            onClick={(ev) =>
              popup(
                ev,
                [...[0.1, 0.25, 0.5, 1, 2, 5].map((v) => ({
                  label: v.toLocaleString('pt-BR') + ' un.',
                  checked: step === v,
                  action: () => {
                    increment(v)
                    setSnap(true)
                  },
                })),
                '-',
                ...[s.mode === '2D' ? 'xy' : 'xyz', 'x', 'y', 'z'].map((axes) => ({
                  label: 'Alinhar à grade ' + axes.toUpperCase(),
                  disabled: !canAlign,
                  action: () => view.current?.alignToGrid(axes, together),
                })),
                {
                  label: 'Manter distâncias do grupo',
                  checked: together,
                  disabled: !canAlign || gridRoots.length < 2,
                  action: () => keepTogether(!together),
                }],
              )
            }
          >
            {step.toLocaleString('pt-BR')}
            <ChevronDown size={12} />
          </button>
          <div className="grow" />
          {live && <span className="read-only">Simulação</span>}
          <button
            className={'scene-shading' + (wireframe ? ' enabled' : '')}
            title="Exibir em arame"
            aria-label="Exibir em arame"
            aria-pressed={wireframe}
            onClick={() => wire(!wireframe)}
          >
            {wireframe ? <VectorSquare size={14} /> : <i className="scene-sphere" />}
            <span>{wireframe ? 'Arame' : lights ? 'Sombreado' : 'Luz padrão'}</span>
          </button>
          <Icon
            title="Modo de exibição da cena"
            className="scene-shading-menu"
            aria-haspopup="menu"
            icon={ChevronDown}
            size={12}
            onClick={(ev) =>
              popup(ev, [
                {
                  label: 'Sombreado',
                  checked: !wireframe && lights,
                  action: () => {
                    wire(false)
                    light(true)
                  },
                },
                {
                  label: 'Luz padrão',
                  checked: !wireframe && !lights,
                  action: () => {
                    wire(false)
                    light(false)
                  },
                },
                { label: 'Arame', checked: wireframe, action: () => wire(true) },
              ])
            }
          />
          <i />
          <button
            className={'view-2d' + (flat ? ' enabled' : '')}
            title="Alternar vista 2D"
            aria-pressed={flat}
            onClick={() => setFlat(!flat)}
          >
            2D
          </button>
          {!flat && (!ortho || authoredSky) && (
            <Icon title="Céu do editor" icon={Sunset} size={15} active={sky} aria-pressed={sky} onClick={() => setSky(!sky)} />
          )}
          <Icon
            title="Iluminação da cena"
            icon={Lightbulb}
            size={15}
            active={lights}
            aria-pressed={lights}
            onClick={() => light(!lights)}
          />
          <Icon
            title="Mostrar colisores"
            icon={SquareDashed}
            size={15}
            active={colliders}
            aria-pressed={colliders}
            disabled={live}
            onClick={() => setColliders(!colliders)}
          />
          <Icon title="Vista inicial" icon={Camera} aria-haspopup="menu" size={15} disabled={live} onClick={ev=>popup(ev,[
            {label:'Restaurar vista inicial',action:props.resetView},
            {label:'Salvar vista inicial',action:()=>{const current=view.current?.snapshot();if(current)props.saveView(current)}},
            ...(s.editorView?[{label:'Remover vista inicial',action:()=>{props.saveView(undefined);props.resetView()}}]:[]),
          ])}/>
          <i />
          {!live && !flat && (
            <button
              className={'scene-gizmos' + (overlays.state.markers ? ' enabled' : '')}
              aria-label="Mostrar marcadores da cena"
              aria-pressed={overlays.state.markers}
              title="Mostrar marcadores de câmera, luz e áudio"
              onClick={overlays.toggleMarkers}
              onContextMenu={overlays.openMenu}
            >
              <CircleFadingPlus size={14} />
              <span>Gizmos</span>
            </button>
          )}
          {overlays.button}
        </div>
      )}
      <div ref={frame} className="scene-frame">
        <div
          className="artboard"
          style={mode === 'camera' ? { width: area[0], height: area[1] } : { width: '100%', height: '100%' }}
        >
          <canvas ref={node} aria-label="Área da cena" tabIndex={-1} />
          {mode === 'camera' && !live && (
            <div className="sn-ui">
              {layers.map((layer) => (
                <div
                  key={layer.id}
                  ref={(n) => {
                    if (n) {
                      n.style.backgroundImage = ''
                      gameUi(n, layer, p, previewText(layer.ui!.text))
                    }
                  }}
                  className={e?.id === layer.id ? 'selected' : ''}
                  title={layer.name}
                  style={{ cursor: layer.locked ? 'default' : 'move' }}
                  onPointerDown={(ev) => dragUi(ev, layer)}
                />
              ))}
            </div>
          )}
        </div>
        {markers.map((o) => {
          const Icon = o.camera ? Camera : o.light?.type === 'sun' ? Sun : o.light ? Lightbulb : Volume2
          const title = 'Selecionar ' + o.name
          return (
            <button
              key={o.id}
              className={'scene-marker' + (o.light ? ' lamp' : '')}
              title={title}
              aria-label={title}
              ref={(node) => {
                if (node) labels.current.set(o.id, node)
                else labels.current.delete(o.id)
              }}
              onClick={(ev) => props.select(o.id, { toggle: ev.ctrlKey || ev.metaKey || ev.shiftKey })}
            >
              <Icon size={17} />
            </button>
          )
        })}
        {!live && overlays.state.preview && mode === 'scene' && e?.camera && e.id === s.camera && (
          <button
            className="camera-inset"
            title="Abrir prévia na aba Jogo"
            aria-label="Abrir prévia na aba Jogo"
            onClick={props.showCamera}
            style={{ '--camera-aspect': p.width / p.height } as React.CSSProperties}
          >
            <span>
              <Camera size={13} />
              {e.name}
            </span>
            <i ref={inset} />
          </button>
        )}
        {fail && <div className="viewport-error">Não foi possível iniciar WebGL 2. {fail}</div>}
        {mode === 'scene' && (
          <>
            {!live && <div ref={readout} className="transform-readout" hidden />}
            {following && !flight && (
              <div className="flight-readout" role="status">
                <b>Acompanhando seleção</b>
                <span>Shift+F</span>
                <small>para soltar</small>
              </div>
            )}
            {flight && (
              <div className="flight-readout" role="status">
                <span>Voo</span>
                <b>{flight.speed.toLocaleString('pt-BR', { maximumFractionDigits: 2 })} u/s</b>
                <span className={flight.boost ? 'boost' : ''}>Shift ×3</span>
                <small>Roda para ajustar</small>
              </div>
            )}
            {!live && overlays.state.toolbar && (
              <FloatingTools position={overlays.state.place} onChange={overlays.place} openMenu={overlays.openMenu}>
                {(
                  [
                    ['pan', 'Panorâmica (Q)', Hand],
                    ['translate', 'Mover (W)', Move],
                    ['rotate', 'Girar (E)', Rotate3D],
                    ['scale', 'Escala (R)', Scaling],
                  ] as const
                ).map(([key, label, Glyph]) => (
                  <Icon
                    key={key}
                    title={label}
                    icon={Glyph}
                    active={tool === key}
                    aria-pressed={tool === key}
                    aria-keyshortcuts={{ pan: 'Q', translate: 'W', rotate: 'E', scale: 'R' }[key]}
                    onClick={() => setTool(key)}
                  />
                ))}
                {e?.tiles && (
                  <Icon
                    title="Pintar blocos (B)"
                    icon={Paintbrush}
                    active={tool === 'paint'}
                    aria-pressed={tool === 'paint'}
                    aria-keyshortcuts="B"
                    onClick={() => setTool('paint')}
                  />
                )}
              </FloatingTools>
            )}
            {!flat && overlays.state.orientation && (
              <Orientation
                direction={direction}
                popup={popup}
                align={(axis) => view.current?.align(axis)}
                ortho={ortho}
                toggle={() => orthographic(!ortho)}
              />
            )}
            {!live && tool === 'paint' && (
              <div className="brush">
                <input
                  type="color"
                  aria-label="Cor dos blocos"
                  value={paint}
                  onChange={(e) => brush(e.target.value)}
                />
                Pintar · Shift para apagar
              </div>
            )}
          </>
        )}
      </div>
    </div>
  )
}
