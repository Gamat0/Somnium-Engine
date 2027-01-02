// SPDX-License-Identifier: MIT
import * as T from 'three'
import { sampleBody } from './body-interpolation'
import { terrainIndices, terrainWeights } from './terrain-surface'
import type { MotionView } from './body-interpolation'
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js'
import type { Entity, Project, Scene, Asset, LiveEntity } from './model'
import { activeBaseCamera } from './model'
import { spriteFrame, spriteUV } from './sprites'
import { hideDetails } from './lod'
import { LocalShadows } from './local-shadows'
import { SunShadow } from './sun-shadow'
import { ScenePreview } from './scene-set'
import { vertexHlsl } from './hlsl'
import { applySurface, applyGraph, surfaceFrame } from './surface'
import { SpriteBand, spriteProgram } from './sprite-lighting'
import { rendererVisible, renderEntity } from './material-runtime'
import particleSource from '../shaders/Particles.hlsl'
import { ColorPass, skyMesh, blendVolumes, screenProgram } from './post'
const rad = Math.PI / 180
const seed = (x: number) => {
  const f = Math.sin(x * 91.115 + 3.25) * 423.84
  return f - Math.floor(f)
}

export function terrain(e: Entity) {
  const t = e.terrain ?? { detail: 48, seed: 4, height: 1, color: '#ffcbaa' }
  const geo = new T.PlaneGeometry(1, 1, t.detail, t.detail)
  geo.rotateX(-Math.PI / 2)
  const attr = geo.getAttribute('position')
  const colors = new Float32Array(attr.count * 3)
  const top = new T.Color(t.color)
  const base = new T.Color(e.mesh!.color)
  const palette = e.terrain?.layers?.map((color) => new T.Color(color))
  const weights = e.terrain && terrainWeights(e.terrain)
  const tint = new T.Color()
  const heights = e.terrain?.heights
  const side = heights ? Math.sqrt(heights.length) : 0
  // Linhas em +Z e colunas em +X, mesmo quando a resolução de exibição muda.
  function elevation(x: number, z: number, k: number) {
    if (!heights || !Number.isInteger(side) || side < 3) {
      return (
        (Math.sin(x * 9 + k) * Math.cos(z * 11 - k) +
          0.4 * Math.sin((x + z) * 18 - k) +
          0.16 * Math.sin(x * 34) * Math.sin(z * 34 + k)) *
        0.32
      )
    }
    const u = T.MathUtils.clamp(x + 0.5, 0, 1) * (side - 1)
    const v = T.MathUtils.clamp(z + 0.5, 0, 1) * (side - 1)
    const a = Math.min(Math.floor(u), side - 2)
    const b = Math.min(Math.floor(v), side - 2)
    const i = a + b * side
    return T.MathUtils.lerp(
      T.MathUtils.lerp(heights[i], heights[i + 1], u - a),
      T.MathUtils.lerp(heights[i + side], heights[i + side + 1], u - a),
      v - b,
    )
  }
  for (let i = 0; i < attr.count; i++) {
    const x = attr.getX(i),
      z = attr.getZ(i),
      k = t.seed
    const h = elevation(x, z, k)
    attr.setY(i, h * t.height)
    tint.copy(base).lerp(top, T.MathUtils.clamp(h * 2, 0, 1))
    if (weights && palette) {
      const j = i * 4
      const count = weights[j] + weights[j + 1] + weights[j + 2] + weights[j + 3]
      tint.multiplyScalar(Math.max(0, 1 - count / 255))
      for (let k = 0; k < 4; k++) {
        const w = weights[j + k] / Math.max(255, count)
        tint.r += palette[k].r * w
        tint.g += palette[k].g * w
        tint.b += palette[k].b * w
      }
    }
    tint.toArray(colors, i * 3)
  }
  geo.setIndex(terrainIndices(t.detail, e.terrain?.holes))
  geo.setAttribute('color', new T.BufferAttribute(colors, 3))
  geo.computeVertexNormals()
  return geo
}
export function geometry(e: Entity) {
  switch (e.mesh!.shape) {
    case 'sphere':
      return new T.SphereGeometry(0.5, 32, 18)
    case 'torus':
      return new T.TorusGeometry(0.455, 0.045, 10, 48)
    case 'cone':
      return new T.ConeGeometry(0.5, 1, 9)
    case 'crystal':
      return new T.OctahedronGeometry(0.5)
    case 'cylinder':
      return new T.CylinderGeometry(0.5, 0.5, 1, 24)
    case 'capsule':
      return new T.CapsuleGeometry(0.5, 0.73, 8, 18).scale(1, 1 / 1.73, 1)
    case 'plane':
    case 'sprite':
    case 'text':
      return new T.PlaneGeometry()
    case 'circle':
      return new T.CircleGeometry(0.5, 40)
    case 'terrain':
      return terrain(e)
    default:
      return new T.BoxGeometry()
  }
}
type CullFace = NonNullable<Entity['mesh']>['cullFace']
function syncFaces(material: T.Material, cull: CullFace, fallback: T.Side) {
  const side =
    cull === 'back' ? T.FrontSide : cull === 'front' ? T.BackSide : cull === 'none' ? T.DoubleSide : fallback
  if (material.side === side) return
  // O Three.js já inverte a orientação pelo determinante da transformação mundial.
  material.side = side
  material.needsUpdate = true
}
// Os passes de profundidade e distância do Three leem o alfa da textura,
// mas começam com opacidade 1. Aplique o mesmo teste de PSShadow sem
// alterar o alfa do passe de cor ou o material compartilhado do modelo.
const shadowCut: T.Mesh['onBeforeShadow'] = function (this: T.Mesh, _renderer, _scene, _eye, _light, _geometry, depth) {
  const m = this.material
  if (Array.isArray(m) || (!m.transparent && !m.alphaTest)) return
  depth.alphaTest = m.opacity > 0 ? Math.max(0.02, m.alphaTest) / m.opacity : 2
}
function syncCaster(mesh: T.Mesh, cast: boolean) {
  mesh.castShadow = cast
  const m = mesh.material
  if (!cast || Array.isArray(m) || (!m.transparent && !m.alphaTest)) return
  if (m.opacity < Math.max(0.02, m.alphaTest)) {
    mesh.castShadow = false
    return
  }
  if (!('map' in m && m.map) && !('alphaMap' in m && m.alphaMap)) return
  // O Three já separa o material por textura quando há recorte explícito.
  // Para blend sem recorte, isole também os mapas de oclusores vizinhos.
  if (!m.alphaTest) {
    mesh.customDepthMaterial ??= new T.MeshDepthMaterial({ depthPacking: T.RGBADepthPacking })
    mesh.customDistanceMaterial ??= new T.MeshDistanceMaterial()
  }
  mesh.onBeforeShadow = shadowCut
}
function textTexture(text: string) {
  const canvas = document.createElement('canvas')
  canvas.width = 1024
  canvas.height = 256
  const c = canvas.getContext('2d')!
  c.fillStyle = '#ffffff'
  c.font = 'bold 170px system-ui'
  c.textAlign = 'center'
  c.textBaseline = 'middle'
  c.fillText(text, 512, 128, 1000)
  const tex = new T.CanvasTexture(canvas)
  tex.colorSpace = T.SRGBColorSpace
  return tex
}
function tiles(t: NonNullable<Entity['tiles']>) {
  const cells = Object.entries(t.data)
  const plane = new T.PlaneGeometry(t.cell, t.cell)
  const mesh = new T.InstancedMesh(plane, new T.MeshBasicMaterial({ side: T.DoubleSide }), cells.length)
  applySurface(mesh.material)
  const matrix = new T.Matrix4()
  cells.forEach(([key, color], i) => {
    const [x, y] = key.split(',').map(Number)
    mesh.setMatrixAt(i, matrix.makeTranslation(x * t.cell, y * t.cell, 0))
    mesh.setColorAt(i, new T.Color(color))
  })
  return mesh
}
function particles(p: NonNullable<Entity['particles']>) {
  const geometry = new T.BufferGeometry()
  const pos = new T.BufferAttribute(new Float32Array(p.count * 3), 3)
  const phase = new T.BufferAttribute(new Float32Array(p.count), 1)
  // As sementes preservam a distribuição dos projetos antigos. Cada emissor
  // envia os atributos uma vez. Só a fase e o tamanho mudam por quadro.
  for (let i = 0; i < p.count; i++) {
    phase.setX(i, seed(i * 6 + 1))
    pos.setXYZ(
      i,
      (seed(i * 3) - 0.5) * p.spread,
      (seed(i * 3 + 1) - 0.5) * p.spread,
      (seed(i * 3 + 2) - 0.5) * p.spread,
    )
  }
  geometry.setAttribute('position', pos)
  geometry.setAttribute('phase', phase)
  const points = new T.Points(
    geometry,
    new T.PointsMaterial({
      vertexColors: true,
      size: p.size,
      transparent: true,
      opacity: 0.87,
      depthWrite: false,
      blending: T.AdditiveBlending,
    }),
  )
  points.frustumCulled = false
  const emitterPhase = { value: 0 }
  // Mantém a projeção, neblina, atenuação e conversão de cor do PointsMaterial.
  points.material.onBeforeCompile = (shader) => {
    Object.assign(shader.uniforms, {
      emitterPhase,
      lifetime: { value: p.lifetime },
      velocity: { value: new T.Vector3(...p.velocity) },
      gravity: { value: p.gravity },
      startColor: { value: new T.Color(p.color) },
      endColor: { value: new T.Color(p.end) },
    })
    shader.vertexShader =
      vertexHlsl(particleSource) +
      'attribute float phase;\n' +
      shader.vertexShader
        .replace('#include <color_vertex>', '')
        .replace('#include <begin_vertex>', 'vec3 transformed = particleVertex(position, phase, vColor);')
  }
  const update = (time: number, camera: T.Camera) => {
    emitterPhase.value = (time / p.lifetime) % 1
    if (camera instanceof T.OrthographicCamera)
      points.material.size = Math.min(
        64,
        (Math.abs(p.size) * 560 * camera.zoom) / Math.abs(camera.top - camera.bottom),
      )
    else points.material.size = p.size
  }
  return { points, update }
}
interface Item {
  root: T.Group
  key: string
  asset?: Asset
  detailAssets?: Array<[string, Asset | undefined]>
  mesh?: T.Mesh<T.BufferGeometry, T.MeshBasicMaterial | T.MeshStandardMaterial>
  modelRoot?: T.Object3D
  uv?: { tile: [number, number]; offset: [number, number]; wrap: boolean }
  light?: T.Light
  shadeLocal?: ReturnType<typeof spriteProgram>
  lightKind?: NonNullable<Entity['light']>['type']
  useRotation?: boolean
  unlit?: boolean
  alphaMode?: NonNullable<Entity['mesh']>['alphaMode']
  animate?: (time: number, camera: T.Camera) => void
  sampleModel?: (time: number) => void
  syncModel?: (mesh: NonNullable<Entity['mesh']>) => void
  source?: LiveEntity
}
export function orient(node: T.Object3D, e: Entity) {
  node.position.fromArray(e.position)
  node.rotation.set(e.rotation[0] * rad, e.rotation[1] * rad, e.rotation[2] * rad, 'YXZ')
  node.scale.fromArray(e.scale)
  node.visible = e.active
}
export function solarAxis(source: T.Object3D, direction: T.Vector3) {
  direction.set(0, 0, 1)
  for (let node: T.Object3D | null = source; node; node = node.parent) direction.applyQuaternion(node.quaternion)
  return direction.normalize()
}
export function cameraFor(e: Entity | undefined, aspect: number, previous?: T.Camera) {
  const c = e?.camera
  let camera: T.OrthographicCamera | T.PerspectiveCamera
  if (c?.projection === 'orthographic') {
    const h = c.size * 0.5
    const o = previous instanceof T.OrthographicCamera ? previous : new T.OrthographicCamera()
    o.left = -h * aspect
    o.right = h * aspect
    o.top = h
    o.bottom = -h
    camera = o
  } else {
    const p = previous instanceof T.PerspectiveCamera ? previous : new T.PerspectiveCamera()
    p.aspect = aspect
    p.fov = c?.fov ?? 50
    camera = p
  }
  camera.near = c?.nearClip ?? 0.01
  camera.far = Math.max(c?.farClip ?? 5000, camera.near + Math.max(0.001, camera.near * 1e-6))
  camera.userData.renderMask = c?.cullingMask ?? 65535
  camera.userData.volumeMask = c?.postProcessing === false ? 0 : (c?.volumeMask ?? 65535)
  camera.userData.volumeAnchor = c?.volumeAnchor ?? ''
  camera.userData.renderShadows = c?.renderShadows !== false
  camera.userData.pipelineData = c?.pipelineData
  camera.userData.ldr32 = c?.pipelineData === 'urp' && c.colorGradingMode === 'ldr' && c.colorGradingLutSize === 32
  camera.userData.fxaa = c?.fxaa === true && c.postProcessing !== false
  camera.userData.backgroundColor = c?.backgroundColor
  camera.updateProjectionMatrix()
  if (e) {
    orient(camera, e)
    camera.scale.set(1, 1, 1)
  } else camera.position.z = 15
  return camera
}
export function free(node: T.Object3D) {
  node.traverse((o) => {
    if (o instanceof T.Mesh || o instanceof T.Points || o instanceof T.Line) {
      o.geometry.dispose()
      o.customDepthMaterial?.dispose()
      o.customDistanceMaterial?.dispose()
      for (const m of Array.isArray(o.material) ? o.material : [o.material]) {
        for (const v of new Set(Object.values(m)))
          if (v instanceof T.Texture && !v.userData.shared) {
            v.dispose()
            if (typeof ImageBitmap !== 'undefined' && v.image instanceof ImageBitmap) v.image.close()
          }
        m.dispose()
      }
      if (o instanceof T.InstancedMesh) o.dispose()
    }
    if (o instanceof T.Light) o.dispose()
  })
  node.removeFromParent()
}
function signature(e: Entity) {
  const m = e.mesh,
    l = e.light
  return JSON.stringify([
    m?.shape,
    m?.asset,
    m?.normalMap,
    m?.metalRoughMap,
    m?.occlusionMap,
    m?.emissionMap,
    m?.unlit,
    m?.alphaMode,
    m?.graph,
    m?.text,
    m?.frames,
    m?.sheet,
    m?.clip,
    m?.shape === 'terrain' ? m.color : '',
    l?.type,
    l?.aimFromRotation,
    e.particles,
    e.tiles,
    e.terrain,
  ])
}
export type Quality = 'auto' | 'performance' | 'full'
export class Stage {
  quality: Quality = 'auto'
  private software = false
  scene = new T.Scene()
  renderer: T.WebGLRenderer
  root = new T.Group()
  private hasLod = false
  private preview = new ScenePreview()
  items = new Map<string, Item>()
  textures = new Map<string, { data: string; texture: T.Texture }>()
  camera: T.Camera = new T.PerspectiveCamera()
  ambient = new T.HemisphereLight(0xffffff, 0xd2bcda)
  pending = new Set<Promise<void>>()
  private assetMap = new Map<string, Asset>()
  private sources?: Asset[]
  private settings?: Scene
  showSky = true
  sceneLighting = true
  private readonly spriteLights: Item[] = []
  private readonly litSprites: Item[] = []
  private readonly spriteBase = new T.Color()
  private readonly spriteTint = new T.Color()
  private readonly spriteBands = new Map<number, SpriteBand>()
  private readonly spriteLayerIds = new Set<number>()
  private backdrop?: ReturnType<typeof skyMesh>
  private sunLamp?: T.DirectionalLight
  private directionalShadows?: T.DirectionalLight[]
  private sunShadow?: SunShadow
  private readonly lightAxis = new T.Vector3()
  private localShadows?: LocalShadows
  private colorPass?: ColorPass
  private linearBlend = false
  private screens?: ReturnType<typeof screenProgram>
  private overlayCameras: T.Camera[] = []
  private attached = false
  private onError: (s: string) => void
  private onReady: () => void
  constructor(canvas: HTMLCanvasElement, error: (s: string) => void, ready = () => {}) {
    this.onError = error
    this.onReady = ready
    this.renderer = new T.WebGLRenderer({
      canvas,
      antialias: true,
      alpha: false,
      preserveDrawingBuffer: true,
      powerPreference: 'high-performance',
    })
    const gl = this.renderer.getContext()
    const info = gl.getExtension('WEBGL_debug_renderer_info')
    if (info)
      this.software = /SwiftShader|llvmpipe|software|WARP|Microsoft Basic Render/i.test(
        String(gl.getParameter(info.UNMASKED_RENDERER_WEBGL)),
      )
    this.renderer.setPixelRatio(this.software ? 1 : Math.min(devicePixelRatio || 1, 2))
    this.renderer.shadowMap.type = T.PCFSoftShadowMap
    this.scene.add(this.root, this.ambient)
  }
  resize(w: number, h: number) {
    if (w < 1 || h < 1) return
    const size = this.renderer.getSize(new T.Vector2())
    const native = Math.min(devicePixelRatio || 1, 2)
    const budget =
      this.quality === 'performance'
        ? 640 * 360
        : this.quality === 'auto' && this.software
          ? 800 * 450
          : Infinity
    const ratio = Math.min(native, Math.sqrt(budget / (w * h)))
    if (ratio !== this.renderer.getPixelRatio()) this.renderer.setPixelRatio(ratio)
    if (size.x !== w || size.y !== h) this.renderer.setSize(w, h, false)
  }
  wait(work: Promise<void>) {
    this.pending.add(work)
    work
      .catch((e) => this.onError(String(e)))
      .finally(() => {
        this.pending.delete(work)
        this.onReady()
      })
  }
  private texture(a: Asset) {
    let found = this.textures.get(a.id)
    if (found?.data === a.data) return found.texture
    found?.texture.dispose()
    const tex = new T.Texture()
    tex.colorSpace = T.SRGBColorSpace
    tex.userData.shared = true
    this.wait(
      new Promise<void>((resolve, reject) => {
        const img = new Image()
        img.onload = () => {
          tex.image = img
          tex.needsUpdate = true
          resolve()
        }
        img.onerror = () => reject(Error('Imagem inválida — ' + a.name))
        img.src = a.data
      }),
    )
    this.textures.set(a.id, { data: a.data, texture: tex })
    return tex
  }
  private instanceTexture(source: T.Texture) {
    const map = source.clone()
    map.userData.shared = false
    // Clones compartilham o Source. O carregamento pode terminar após o clone.
    if (!map.image)
      this.wait(
        Promise.allSettled([...this.pending]).then(() => {
          map.needsUpdate = true
        }),
      )
    return map
  }
  private updateTexture(item: Item, m: NonNullable<Entity['mesh']>) {
    const uv = item.uv
    if (!uv || !item.mesh || m.shape === 'text') return
    const mat = item.mesh.material
    mat.alphaTest = !m.alphaMode && mat.map ? Math.max(0.02, m.alphaCut ?? 0) : (m.alphaCut ?? 0)
    if (m.shape === 'sprite' && m.sheet) return
    const x = m.tile,
      y = m.tileY ?? x
    const u = m.offsetUV?.[0] ?? 0,
      v = m.offsetUV?.[1] ?? 0
    const wrap = m.frames > 1 || x !== 1 || m.tileY !== undefined || !!m.offsetUV
    if (uv.tile[0] === x && uv.tile[1] === y && uv.offset[0] === u && uv.offset[1] === v && uv.wrap === wrap)
      return
    // Os uniformes do grafo também referenciam estes dois pares.
    uv.tile[0] = x
    uv.tile[1] = y
    uv.offset[0] = u
    uv.offset[1] = v
    uv.wrap = wrap
    if (mat.map?.userData.shared && wrap) mat.map = this.instanceTexture(mat.map)
    const sync = (map: T.Texture | null, repeat = true) => {
      if (!map || map.userData.shared) return
      const mode = repeat ? T.RepeatWrapping : T.ClampToEdgeWrapping
      if (map.wrapS !== mode || map.wrapT !== mode) {
        map.wrapS = map.wrapT = mode
        map.needsUpdate = true
      }
      map.repeat.set(x / m.frames, y)
      map.offset.set(u, 1 - y - v)
    }
    sync(mat.map, wrap)
    if (mat instanceof T.MeshStandardMaterial)
      for (const map of [mat.normalMap, mat.metalnessMap, mat.aoMap, mat.emissiveMap]) sync(map)
  }
  private build(e: Entity, key: string) {
    const root = new T.Group()
    root.userData.entity = e.id
    root.name = e.name
    const m = e.mesh,
      asset = this.assetMap.get(m?.asset ?? '')
    const item: Item = {
      root, key, asset, lightKind: e.light?.type, useRotation: e.light?.aimFromRotation,
      unlit: m?.unlit, alphaMode: m?.alphaMode,
    }
    if (m?.shape === 'model' && asset?.kind === 'model') {
      const loader = new GLTFLoader(
        new T.LoadingManager().setURLModifier((url) => {
          if (!url.startsWith('blob:') && !url.startsWith('data:'))
            throw Error('O modelo deve conter todos os arquivos no GLB.')
          return url
        }),
      )
      const bin = Uint8Array.from(atob(asset.data.split(',')[1]), (c) => c.charCodeAt(0))
      this.wait(
        loader.parseAsync(bin.buffer, '').then((gltf) => {
          if (this.items.get(e.id) !== item) {
            free(gltf.scene)
            return
          }
          item.modelRoot = gltf.scene
          root.add(gltf.scene)
          const parts: T.Mesh[] = []
          let hasBlend = false
          const originalSides = new Map<T.Material, T.Side>()
          const originalWrites = new Map<T.Material, { depth: boolean; color: boolean }>()
          gltf.scene.traverse((o) => {
            if (o instanceof T.Mesh) {
              for (const mat of Array.isArray(o.material) ? o.material : [o.material]) {
                applySurface(mat)
                hasBlend ||= mat.transparent && mat.colorWrite
                originalSides.set(mat, mat.side)
                originalWrites.set(mat, { depth: mat.depthWrite, color: mat.colorWrite })
              }
              parts.push(o)
            }
          })
          // O GLB pode terminar de carregar após uma alteração do script.
          // Mantenha o modelo e o relógio de animação ao alternar sombras.
          let cast: boolean | undefined, receive: boolean | undefined
          let shadowMode: typeof m.shadowMode
          let cull: CullFace
          item.syncModel = (current) => {
            gltf.scene.visible = rendererVisible(current)
            if (hasBlend && root.visible && gltf.scene.visible && !(current.cast && current.shadowMode === 'only'))
              this.linearBlend = true
            if (cull !== current.cullFace) {
              cull = current.cullFace
              for (const [mat, side] of originalSides) syncFaces(mat, cull, side)
            }
            if (cast === current.cast && receive === (current.receive ?? true) && shadowMode === current.shadowMode) return
            cast = current.cast
            receive = current.receive ?? true
            shadowMode = current.shadowMode
            for (const [mat, writes] of originalWrites) {
              const visible = !cast || shadowMode !== 'only'
              mat.colorWrite = visible && writes.color
              mat.depthWrite = visible && writes.depth
              mat.shadowSide = shadowMode === 'twoSided' ? T.DoubleSide : null
            }
            for (const part of parts) {
              syncCaster(part, cast)
              part.receiveShadow = receive
            }
          }
          item.syncModel(item.source?.mesh ?? m)
          const clip =
            gltf.animations.find((_, i) => '#' + i === m.clip) ??
            gltf.animations.find((c) => c.name === m.clip) ??
            gltf.animations[0]
          if (clip) {
            const mixer = new T.AnimationMixer(gltf.scene)
            const actions = new Map<number, T.AnimationAction>()
            const initial = gltf.animations.indexOf(clip)
            const sample = (index: number, time: number, weight: number) => {
              const source = gltf.animations[index]
              if (!source) return
              let action = actions.get(index)
              if (!action) {
                action = mixer.clipAction(source).play()
                actions.set(index, action)
              }
              action.enabled = true
              action.setEffectiveWeight(weight)
              action.time = source.duration > 0 ? T.MathUtils.euclideanModulo(time, source.duration) : 0
            }
            item.sampleModel = (time) => {
              const motion = item.source?.modelMotion
              for (const action of actions.values()) action.enabled = false
              const amount =
                motion && motion.duration > 0
                  ? T.MathUtils.clamp((time - motion.start) / motion.duration, 0, 1)
                  : 1
              if (motion && amount < 1) sample(motion.previous, time - motion.previousOrigin, 1 - amount)
              sample(motion?.index ?? initial, time - (motion?.origin ?? 0), amount)
              mixer.update(0)
            }
          }
        }),
      )
    } else if (m) {
      const material =
        m.unlit || m.shape === 'text' || m.shape === 'sprite'
          ? new T.MeshBasicMaterial()
          : new T.MeshStandardMaterial({ flatShading: ['crystal', 'terrain', 'cone'].includes(m.shape) })
      applySurface(material)
      item.uv = {
        tile: [m.tile, m.tileY ?? m.tile],
        offset: [m.offsetUV?.[0] ?? 0, m.offsetUV?.[1] ?? 0],
        wrap: m.frames > 1 || m.tile !== 1 || m.tileY !== undefined || !!m.offsetUV,
      }
      if (m.graph) applyGraph(material, m.graph, item.uv.tile, item.uv.offset)
      if (m.alphaMode) material.alphaTest = m.alphaCut ?? 0
      if (m.alphaMode === 'additive') material.blending = T.AdditiveBlending
      // O formato usa a origem superior esquerda. No Three.js, V cresce para cima.
      const offsetY = 1 - (m.tileY ?? m.tile) - (m.offsetUV?.[1] ?? 0)
      material.vertexColors = m.shape === 'terrain'
      if (material instanceof T.MeshStandardMaterial) {
        const maps = new Map<string, T.Texture>()
        const detail = (id: string | undefined, srgb = false) => {
          if (!id) return null
          const key = id + (srgb ? '#s' : '#d')
          if (maps.has(key)) return maps.get(key)!
          const image = this.assetMap.get(id)
          ;(item.detailAssets ??= []).push([id, image])
          if (image?.kind !== 'image') return null
          const map = this.instanceTexture(this.texture(image))
          map.colorSpace = srgb ? T.SRGBColorSpace : T.NoColorSpace
          map.wrapS = map.wrapT = T.RepeatWrapping
          map.repeat.set(m.tile / m.frames, m.tileY ?? m.tile)
          map.offset.set(m.offsetUV?.[0] ?? 0, offsetY)
          map.needsUpdate = true
          maps.set(key, map)
          return map
        }
        material.normalMap = detail(m.normalMap)
        material.metalnessMap = material.roughnessMap = detail(m.metalRoughMap)
        material.aoMap = detail(m.occlusionMap)
        material.emissiveMap = detail(m.emissionMap, true)
      }
      if (asset?.kind === 'image') {
        const src = this.texture(asset)
        const sheet = m.shape === 'sprite' ? m.sheet : undefined
        if (sheet || item.uv.wrap) {
          const map = this.instanceTexture(src)
          if (sheet) {
            // A amostragem por vizinho mais próximo impede vazamento das células adjacentes.
            map.minFilter = map.magFilter = T.NearestFilter
            map.generateMipmaps = false
            map.repeat.set(1 / sheet.columns, 1 / sheet.rows)
          } else {
            map.wrapS = map.wrapT = T.RepeatWrapping
            map.repeat.set(m.tile / m.frames, m.tileY ?? m.tile)
            map.offset.set(m.offsetUV?.[0] ?? 0, offsetY)
          }
          map.needsUpdate = true
          material.map = map
        } else material.map = src
        if (!m.alphaMode) material.alphaTest = Math.max(0.02, m.alphaCut ?? 0)
      }
      if (m.shape === 'text') {
        material.map = textTexture(m.text)
        material.alphaTest = 0.06
      }
      item.mesh = new T.Mesh(geometry(e), material)
      item.mesh.receiveShadow = m.receive ?? true
      root.add(item.mesh)
    }
    if (e.light && e.light.type !== 'global2d' && e.light.type !== 'spot2d') {
      const l = e.light
      const light =
        l.type === 'sun'
          ? new T.DirectionalLight()
          : l.type === 'ambient'
            ? new T.AmbientLight()
            : l.type === 'spot'
              ? new T.SpotLight()
              : new T.PointLight()
      if (light instanceof T.DirectionalLight) {
        if (l.aimFromRotation) light.position.set(0, 0, 0)
        Object.assign(light.shadow.camera, {
          top: 14,
          bottom: -14,
          left: -14,
          right: 14,
          near: 0.01,
          far: 120,
        })
        light.shadow.camera.updateProjectionMatrix()
        light.shadow.mapSize.set(1024, 1024)
        light.shadow.normalBias = 0.025
        light.shadow.bias = -0.0004
      }
      if (light instanceof T.SpotLight) {
        // O emissor coincide com o Transform. O padrão do Three começa uma unidade acima.
        light.position.set(0, 0, 0)
      }
      item.light = light
      root.add(light)
    }
    if (e.tiles) root.add(tiles(e.tiles))
    if (e.particles) {
      const fx = particles(e.particles)
      root.add(fx.points)
      item.animate = fx.update
    }
    return item
  }
  sync(s: Scene, p: Project, motion?: MotionView) {
    s = this.preview.compose(s, p)
    this.linearBlend = false
    this.localShadows?.reset()
    if (this.directionalShadows) this.directionalShadows.length = 0
    this.renderer.shadowMap.enabled = p.shadows
    if (this.sources !== p.assets) {
      this.sources = p.assets
      this.assetMap = new Map(p.assets.map((a) => [a.id, a]))
      for (const [key, value] of this.textures)
        if (value.data !== this.assetMap.get(key)?.data) {
          value.texture.dispose()
          this.textures.delete(key)
        }
    }
    if (this.settings !== s) {
      this.scene.background = new T.Color(s.background)
      this.ambient.color.set(s.ambient)
      this.ambient.groundColor.set(s.ambientGround ?? '#d2bcda')
      this.ambient.intensity = s.power
      this.settings = s
    }
    // Scripts podem alterar a névoa sem trocar a identidade da cena.
    if (!s.fog) this.scene.fog = null
    else {
      let fog = this.scene.fog
      if (s.fogMode === 'linear') {
        if (!(fog instanceof T.Fog)) fog = new T.Fog(0)
        fog.near = s.fogStart ?? 0
        fog.far = Math.max(fog.near + 0.1, s.fogEnd ?? 300)
      } else {
        if (!(fog instanceof T.FogExp2)) fog = new T.FogExp2(0)
        fog.density = s.fog
      }
      fog.color.set(s.fogColor ?? s.background)
      this.scene.fog = fog
    }
    const skybox = s.sky === 'skybox'
    if ((skybox || s.sky === 'lagoon') && !this.backdrop) {
      this.backdrop = skyMesh()
      this.scene.add(this.backdrop)
    }
    if (this.backdrop) {
      this.backdrop.visible = skybox || s.sky === 'lagoon'
      const u = this.backdrop.material.uniforms
      u.skybox.value = skybox
      const panorama = skybox ? this.assetMap.get(s.skyImage ?? '') : undefined
      const source = panorama?.kind === 'image' ? this.texture(panorama) : null
      if (source?.source !== u.skyMap.value?.source) {
        u.skyMap.value?.dispose()
        u.skyMap.value = source ? this.instanceTexture(source) : null
        if (u.skyMap.value) u.skyMap.value.wrapS = T.RepeatWrapping
      }
      u.turnSky.value = (s.skyRotation ?? 0) / 360
      u.tintSky.value.set(s.skyTint ?? '#ffffff')
      u.skyParams.value.set(2 ** (s.skyExposure ?? 0), 2 * Math.sin((s.sunSize ?? 2.5) * Math.PI / 720),
        s.skyClouds ?? 0.48, s.skyHaze ?? 0.35)
    }
    const ids = new Set<string>()
    this.spriteLights.length = this.litSprites.length = 0
    // Cada quadro só precisa de entradas para as camadas com sprites visíveis.
    this.spriteLayerIds.clear()
    this.hasLod = false
    let change = false
    for (const original of s.entities) {
      const e = renderEntity(original)
      if (e.lodGroup) this.hasLod = true
      ids.add(e.id)
      let item = this.items.get(e.id)
      const mapsChanged = item?.detailAssets?.some(([id, asset]) => this.assetMap.get(id) !== asset)
      if (
        !item ||
        mapsChanged ||
        item.source !== e ||
        item.unlit !== e.mesh?.unlit ||
        item.alphaMode !== e.mesh?.alphaMode ||
        item.lightKind !== e.light?.type ||
        item.useRotation !== e.light?.aimFromRotation ||
        item.asset !== this.assetMap.get(e.mesh?.asset ?? '')
      ) {
        const key = signature(e),
          asset = this.assetMap.get(e.mesh?.asset ?? '')
        if (!item || mapsChanged || item.key !== key || item.asset?.data !== asset?.data) {
          if (item) {
            this.detachChildren(item.root)
            free(item.root)
          }
          item = this.build(e, key)
          this.items.set(e.id, item)
          change = true
        }
        item.source = e
        item.asset = asset
        item.root.name = e.name
      }
      // Scripts também reatribuem o pai no próprio objeto que o Stage já mantém.
      if (!change && item.root.parent !== (this.items.get(e.parent)?.root ?? this.root)) change = true
      orient(item.root, e)
      const sample = motion?.samples.get(e.id)
      if (sample && motion) {
        const pose = sampleBody(sample, motion.alpha)
        item.root.position.fromArray(pose.position)
        item.root.quaternion.fromArray(pose.rotation)
      }
      const m = e.mesh,
        mesh = item.mesh
      if (e.light?.type === 'global2d' || e.light?.type === 'spot2d') this.spriteLights.push(item)
      if (m?.shape === 'sprite' && m.spriteLit && mesh) {
        this.litSprites.push(item)
        const id = m.spriteLayer ?? 0
        this.spriteLayerIds.add(id)
        if (!this.spriteBands.has(id)) this.spriteBands.set(id, new SpriteBand())
      } else item.shadeLocal?.()
      if (m) item.syncModel?.(m)
      if (m && mesh) {
        mesh.visible = rendererVisible(m)
        this.updateTexture(item, m)
        if (m.shape === 'sprite') {
          const flip = m.spriteFlip ?? 0,
            size = m.spriteSize ?? [1, 1]
          mesh.scale.set(size[0] * (flip & 1 ? -1 : 1), size[1] * (flip & 2 ? -1 : 1), 1)
        }
        const mat = mesh.material
        const flat =
          s.mode === '2D' ||
          m.shape === 'plane' ||
          m.shape === 'circle' ||
          m.shape === 'sprite' ||
          m.shape === 'text'
        syncFaces(mat, m.cullFace, flat ? T.DoubleSide : T.FrontSide)
        mat.color.set(m.shape === 'terrain' ? '#ffffff' : m.color)
        mat.opacity = m.opacity
        const transparent = m.alphaMode
          ? m.alphaMode === 'blend' || m.alphaMode === 'additive'
          : m.opacity < 1 || !!mat.map
        if (mat.transparent !== transparent) {
          mat.transparent = transparent
          mat.needsUpdate = true
        }
        // O passe de sombra usa seu próprio material de profundidade. O objeto
        // continua ativo para esse passe sem cobrir a imagem colorida.
        mat.colorWrite = !m.cast || m.shadowMode !== 'only'
        if (transparent && m.alphaMode && mesh.visible && mat.colorWrite && item.root.visible)
          this.linearBlend = true
        mat.depthWrite = mat.colorWrite && (m.alphaMode ? !transparent : m.opacity >= 1)
        mat.shadowSide = m.shadowMode === 'twoSided' ? T.DoubleSide : null
        syncCaster(mesh, m.cast)
        mesh.receiveShadow = m.receive ?? true
        if (mat instanceof T.MeshStandardMaterial) {
          mat.metalness = m.metalness
          mat.aoMapIntensity = m.occlusionStrength ?? 1
          mat.normalScale.setScalar(m.normalScale ?? 1)
          if (m.normalYUp === false) mat.normalScale.y *= -1
          mat.roughness = m.roughness
          mat.emissive.set(m.emission)
          mat.emissiveIntensity = m.emissionIntensity ?? 1
        }
      }
      const l = e.light,
        o = item.light
      if (l && o) {
        o.color.set(l.color)
        o.intensity = l.enabled === false ? 0 : l.power
        const strength = T.MathUtils.clamp(l.shadowStrength ?? 1, 0, 1)
        if (o.shadow) {
          o.shadow.intensity = strength
          o.shadow.radius = l.hardShadows ? 0 : 1
        }
        if (o instanceof T.DirectionalLight) {
          o.castShadow = l.shadows && strength > 0
          if (o.castShadow) (this.directionalShadows ??= []).push(o)
        }
        if (o instanceof T.PointLight || o instanceof T.SpotLight) {
          o.distance = Math.max(0, l.range)
          if (l.shadows && strength > 0) (this.localShadows ??= new LocalShadows()).lights.push(o)
        }
        if (o instanceof T.SpotLight) {
          o.angle = ((l.spotAngle ?? 120) * Math.PI) / 360
          o.penumbra = l.penumbra ?? 0
        }
      }
    }
    if (ids.size !== this.items.size)
      for (const [key, item] of this.items)
        if (!ids.has(key)) {
          this.detachChildren(item.root)
          free(item.root)
          this.items.delete(key)
          change = true
        }
    if (change || !this.attached) {
      // Duas passagens permitem que filhos precedam o pai no arquivo.
      for (const item of this.items.values()) item.root.removeFromParent()
      for (const e of s.entities)
        (this.items.get(e.parent)?.root ?? this.root).add(this.items.get(e.id)!.root)
      this.attached = true
    }
    for (const id of this.spriteBands.keys()) if (!this.spriteLayerIds.has(id)) this.spriteBands.delete(id)
    const base = activeBaseCamera(s)
    this.screens = screenProgram(base?.camera, p.materials)
    const aspect = p.width / p.height
    this.camera = this.lens(base, aspect, this.camera)
    if (!base && s.entities.some((e) => e.camera)) {
      this.camera.userData.renderMask = 0
      this.camera.userData.volumeMask = 0
    }
    let count = 0
    if (base?.camera?.cameraStack?.length) {
      const seen = new Set<string>()
      for (const id of base.camera.cameraStack) {
        if (count === 8) break
        const item = this.items.get(id)
        const e = item?.source
        if (!item || !e || e.camera?.renderType !== 'overlay' || e.camera.enabled === false || seen.has(id))
          continue
        let visible = true
        for (let o: T.Object3D | null = item.root; o; o = o.parent) visible &&= o.visible
        if (!visible) continue
        seen.add(id)
        const layer = this.lens(e, aspect, this.overlayCameras[count])
        layer.userData.clearDepth = e.camera.clearDepth !== false
        this.overlayCameras[count++] = layer
      }
    }
    this.overlayCameras.length = count
  }
  private lens(e: Entity | undefined, aspect: number, previous?: T.Camera) {
    const camera = cameraFor(e, aspect, previous)
    if (e?.parent) {
      const root = this.items.get(e.id)!.root
      root.getWorldPosition(camera.position)
      // A escala dos pais desloca a câmera, mas decompor a matriz com cisalhamento distorce a mira.
      camera.quaternion.copy(root.quaternion)
      for (let parent = root.parent; parent; parent = parent.parent)
        camera.quaternion.premultiply(parent.quaternion)
      camera.quaternion.normalize()
    }
    return camera
  }
  private detachChildren(root: T.Group) {
    for (const child of [...root.children]) if (child.userData.entity) child.removeFromParent()
  }
  // A vista Cena pode ocultar pais ou suspender a iluminação depois de sync().
  // Acumule uma vez por quadro, em RGB linear, antes das máscaras de câmera.
  private shadeSprites() {
    if (!this.litSprites.length) return
    const all = this.spriteBase.setRGB(0, 0, 0)
    const bands = this.spriteBands
    for (const band of bands.values()) band.clear()
    if (this.sceneLighting) {
      lights: for (const item of this.spriteLights) {
        const light = item.source!.light!
        if (light.enabled === false || !light.power) continue
        for (let node: T.Object3D | null = item.root; node; node = node.parent)
          if (!node.visible) continue lights
        const tint = this.spriteTint.set(light.color).multiplyScalar(light.power)
        const local = light.type === 'spot2d'
        if (!light.spriteLayers && local)
          for (const band of bands.values()) band.addLocal(light, item.root, tint)
        else if (!light.spriteLayers) all.add(tint)
        else {
          this.spriteLayerIds.clear()
          for (const id of light.spriteLayers) {
            if (this.spriteLayerIds.has(id)) continue
            this.spriteLayerIds.add(id)
            const band = bands.get(id)
            if (local) band?.addLocal(light, item.root, tint)
            else band?.global.add(tint)
          }
        }
      }
    }
    for (const item of this.litSprites) {
      const m = item.source!.mesh!
      const color = item.mesh!.material.color.set(m.color)
      if (!this.sceneLighting) {
        item.shadeLocal?.()
        continue
      }
      const tint = this.spriteTint.copy(all)
      const band = bands.get(m.spriteLayer ?? 0)
      if (band) tint.add(band.global)
      if (band?.count) {
        item.shadeLocal ??= spriteProgram(item.mesh!.material)
        item.shadeLocal(band, tint)
      } else {
        item.shadeLocal?.()
        color.multiply(tint)
      }
    }
  }
  draw(time: number, camera = this.camera) {
    const profile = camera.userData.pipelineData ?? this.camera.userData.pipelineData
    surfaceFrame(this.renderer).sgLightProfile.value = profile === 'urp' ? 1 : profile === 'hdrp' ? 2 : 0
    this.shadeSprites()
    for (const item of this.items.values()) {
      if (item.light instanceof T.PointLight || item.light instanceof T.SpotLight) {
        // O Three reordena luzes por sombra. A curva e o raio acompanham a própria fonte.
        // Recalcule por câmera para restaurar o expoente 2 ao sair do perfil HDRP.
        const light = item.source?.light
        const radius = profile === 'hdrp' && light && 'sourceRadius' in light ? light.sourceRadius : undefined
        const meters = typeof radius === 'number' && Number.isFinite(radius) ? T.MathUtils.clamp(radius, 0, 1000) : 0.025
        const code = meters === 0.025 ? 2 : 3 + 1000 * meters
        item.light.decay = item.light instanceof T.SpotLight && light?.quadraticSpot ? -code : code
      }
      if (item.light instanceof T.SpotLight || (item.light instanceof T.DirectionalLight && item.useRotation)) {
        // O alvo independente herda só as rotações. A posição da fonte
        // continua acompanhando as translações e escalas da hierarquia.
        const target = item.light.target
        item.root.getWorldPosition(target.position).sub(solarAxis(item.root, this.lightAxis))
        target.updateMatrixWorld()
      }
      item.sampleModel?.(time)
      if (item.mesh?.material.userData.graphTime) item.mesh.material.userData.graphTime.value = time
      item.animate?.(time, camera)
      const map = item.mesh?.material.map,
        m = item.source?.mesh
      if (map && m?.shape === 'sprite' && m.sheet) {
        const index = spriteFrame(m.sheet, m.fps, time)
        if (map.userData.frame !== index) {
          const uv = spriteUV(m.sheet, index)
          map.offset.set(uv.x, uv.y)
          map.userData.frame = index
        }
      } else if (m && m.frames > 1) {
        const x = (Math.floor(time * m.fps) % m.frames) / m.frames + (m.offsetUV?.[0] ?? 0)
        if (map) map.offset.x = x
        const mat = item.mesh?.material
        if (mat instanceof T.MeshStandardMaterial) {
          for (const extra of [mat.normalMap, mat.metalnessMap, mat.aoMap, mat.emissiveMap])
            if (extra) extra.offset.x = x
        }
      }
    }
    if (this.backdrop) this.backdrop.material.uniforms.ortho.value = camera instanceof T.OrthographicCamera
    const volumes = this.settings?.volumes
    const anchor = this.items.get(camera.userData.volumeAnchor)?.root ?? camera
    const program = camera === this.camera ? this.screens : undefined
    // No canvas sRGB, o navegador mistura as cores que já foram codificadas.
    // Com mistura explícita ou sprites iluminados, componha a pilha em luz linear
    // e converta uma vez na saída, assim como no caminho HDR do Direct3D.
    const linearSprites = this.sceneLighting && this.litSprites.some((item) =>
      item.root.visible && item.mesh?.visible && item.mesh.material.transparent,
    )
    const linearBlend = (this.linearBlend || linearSprites) && this.renderer.extensions.has('EXT_color_buffer_float')
    const grading =
      volumes?.length || camera.userData.fxaa || program || linearBlend
        ? blendVolumes(
            volumes ?? [],
            anchor.getWorldPosition(new T.Vector3()),
            camera.userData.volumeMask,
            (id) => {
              const item = this.items.get(id)
              if (!item) return
              const root = item.root
              root.updateWorldMatrix(true, false)
              let active = true
              for (let node: T.Object3D | null = root; node; node = node.parent) active &&= node.visible
              return { world: root.matrixWorld, layer: item.source?.renderLayer ?? 0, active }
            },
            camera.userData.fxaa,
            !!program || linearBlend,
          )
        : null
    // O céu e a correção de cor pertencem à Base. O destino de cor e Z
    // permanece vinculado até o fim da pilha, inclusive com bloom ou FXAA.
    const compose = () => {
      try {
        this.drawLayer(time, camera, false)
        if (camera === this.camera) for (const layer of this.overlayCameras) this.drawLayer(time, layer, true)
      } finally {
        this.localShadows?.endFrame()
      }
    }
    if (grading) {
      const base = camera.userData.pipelineData === undefined ? this.camera : camera
      if (base.userData.ldr32) grading.grainSettings.w = 32
      this.colorPass ??= new ColorPass(this.renderer)
      const keepSamples = this.linearBlend && linearBlend && !camera.userData.fxaa && this.quality !== 'performance'
      this.colorPass.render(compose, grading, time, program, keepSamples)
    } else {
      // Quando o último material com mistura sai da cena, solte o alvo HDR.
      // Volumes locais ainda podem ser reativados pelo movimento da câmera.
      if (this.colorPass && !volumes?.length && !this.screens && !this.camera.userData.fxaa) {
        this.colorPass.dispose()
        this.colorPass = undefined
      }
      compose()
    }
  }
  // A direção da luz vem da rotação mundial. A escala dos pais e a posição
  // do ícone no editor não podem deslocar nem o disco solar nem as sombras.
  private syncSun(hidden: T.Object3D[]) {
    if (this.sunLamp) this.sunLamp.visible = false
    const s = this.settings
    if (!s || (s.sky !== 'skybox' && !s.sun)) return
    const u = this.backdrop?.material.uniforms
    u?.sunLight.value.set(0, 0, 0, 0)
    u?.toSun.value.set(0, 0, 0)
    let source: T.DirectionalLight | undefined
    let preferred = false
    let rotated = false
    for (const e of s.entities) {
      const item = this.items.get(e.id)
      const light = item?.light
      if (!(light instanceof T.DirectionalLight) || !light.visible) continue
      hidden.push(light)
      light.visible = false
      if (preferred || e.light?.enabled === false || (source && e.id !== s.sun && light.intensity <= source.intensity)) continue
      let parent = light.parent
      while (parent && parent.visible) parent = parent.parent
      if (parent) continue
      preferred = e.id === s.sun
      rotated = !!e.light?.aimFromRotation
      source = light
    }
    if (!source) return
    if (!this.sunLamp) {
      const lamp = this.sunLamp = new T.DirectionalLight()
      Object.assign(lamp.shadow.camera, { top: 14, bottom: -14, left: -14, right: 14, near: 0.01, far: 120 })
      lamp.shadow.camera.updateProjectionMatrix()
      lamp.shadow.mapSize.set(1024, 1024)
      lamp.shadow.normalBias = 0.025
      lamp.shadow.bias = -0.0004
      this.scene.add(lamp)
    }
    const lamp = this.sunLamp
    lamp.visible = this.sceneLighting && source.intensity > 0 && source.color.getHex() !== 0
    lamp.intensity = source.intensity
    lamp.color.copy(source.color)
    lamp.castShadow = source.castShadow
    lamp.shadow.intensity = source.shadow.intensity
    lamp.shadow.radius = source.shadow.radius
    const direction = lamp.position.set(0, 0, 1)
    if (s.sky === 'skybox' || preferred || rotated) {
      solarAxis(source.parent!, direction)
    } else {
      source.parent!.getWorldPosition(direction)
      if (!direction.lengthSq()) direction.set(0, 1, 0)
    }
    direction.normalize()
    u?.toSun.value.copy(direction)
    u?.sunLight.value.set(lamp.color.r, lamp.color.g, lamp.color.b, lamp.intensity)
    direction.multiplyScalar(35)
  }
  private fitSunShadow(camera: T.Camera) {
    const lamp = this.sunLamp
    const primary = lamp?.visible && lamp.castShadow
    if (!primary && !this.directionalShadows?.some((light) => light.visible)) return
    const fit = this.sunShadow ??= new SunShadow()
    fit.begin(camera)
    receivers: for (const item of this.items.values()) {
      const m = item.source?.mesh
      if (!m || !(item.mesh ?? item.modelRoot)?.visible || m.unlit || m.receive === false ||
          (m.cast && m.shadowMode === 'only') || m.shape === 'text' || m.shape === 'sprite') continue
      for (let node: T.Object3D | null = item.root; node; node = node.parent) if (!node.visible) continue receivers
      fit.receiver(item.root)
    }
    if (primary) fit.fit(lamp)
    if (this.directionalShadows)
      for (const light of this.directionalShadows) if (light.visible) fit.fit(light)
  }
  private drawLayer(time: number, camera: T.Camera, overlay: boolean) {
    if (this.scene.fog) {
      const { r, g, b } = this.scene.fog.color
      const near = camera instanceof T.OrthographicCamera || camera instanceof T.PerspectiveCamera ? camera.near : 0
      const state = surfaceFrame(this.renderer)
      state.sgFog.value.set(r, g, b, near)
      state.sgExponential.value = this.settings?.fogMode === 'exp'
    }
    const shadows = this.renderer.shadowMap.enabled
    let mutedSun: T.DirectionalLight | undefined
    let mutedDirections: T.DirectionalLight[] | undefined
    const autoClear = this.renderer.autoClear
    const background = this.scene.background
    const sky = this.backdrop?.visible
    // Esconde apenas os componentes gráficos deste nó. Uma filha pode estar
    // em outra camada mesmo quando o pai é invisível para esta câmera.
    const hidden: T.Object3D[] = []
    if (this.hasLod) hideDetails(this.items, camera, hidden)
    const mask = camera.userData.renderMask ?? 65535
    if (mask !== 65535)
      for (const item of this.items.values()) {
        if (mask & (1 << (item.source?.renderLayer ?? 0))) continue
        for (const child of item.root.children)
          if (!child.userData.entity && child.visible) {
            child.visible = false
            hidden.push(child)
          }
      }
    try {
      this.syncSun(hidden)
      if (this.backdrop) {
        const u = this.backdrop.material.uniforms
        u.imageSky.value = !!u.skyMap.value?.image
        if (!this.showSky) this.backdrop.visible = false
      }
      if (camera.userData.renderShadows === false) this.renderer.shadowMap.enabled = false
      // Desativar só o mapa deixa o Three reutilizar a variante do material
      // que amostra o quadro anterior. Retire também o sol da lista de sombras.
      if (!this.renderer.shadowMap.enabled) {
        if (this.sunLamp?.visible && this.sunLamp.castShadow) {
          mutedSun = this.sunLamp
          mutedSun.castShadow = false
        }
        mutedDirections = this.directionalShadows
        if (mutedDirections) for (const light of mutedDirections) light.castShadow = false
      } else this.fitSunShadow(camera)
      const economical = this.quality === 'performance' || (this.quality === 'auto' && this.software)
      this.localShadows?.select(
        camera,
        this.sceneLighting && this.renderer.shadowMap.enabled,
        economical ? 256 : this.quality === 'full' ? 1024 : 512,
        this.renderer.capabilities.maxTextureSize,
      )
      if (overlay) {
        this.renderer.autoClear = false
        this.scene.background = null
        if (this.backdrop) this.backdrop.visible = false
        if (camera.userData.clearDepth) this.renderer.clearDepth()
        for (const item of this.items.values()) item.animate?.(time, camera)
      } else if (camera.userData.backgroundColor)
        this.scene.background = new T.Color(camera.userData.backgroundColor)
      this.renderer.render(this.scene, camera)
    } finally {
      this.renderer.autoClear = autoClear
      if (this.backdrop && sky !== undefined) this.backdrop.visible = sky
      this.renderer.shadowMap.enabled = shadows
      if (mutedSun) mutedSun.castShadow = true
      if (mutedDirections) for (const light of mutedDirections) light.castShadow = true
      this.scene.background = background
      for (const child of hidden) child.visible = true
    }
  }
  pick(x: number, y: number, camera: T.Camera, editor = false) {
    const hidden: T.Object3D[] = []
    if (this.hasLod) hideDetails(this.items, camera, hidden)
    try {
      return this.pickVisible(x, y, camera, editor)
    } finally {
      for (const child of hidden) child.visible = true
    }
  }
  private pickVisible(x: number, y: number, camera: T.Camera, editor: boolean) {
    const ray = new T.Raycaster()
    ray.setFromCamera(new T.Vector2(x, y), camera)
    const hits = ray.intersectObject(this.root, true)
    for (const h of hits) {
      if (!(h.object instanceof T.Mesh)) continue
      let id = '',
        visible = true
      for (let o: T.Object3D | null = h.object; o; o = o.parent) {
        if (!id && o.userData.entity) id = o.userData.entity
        if (!o.visible) visible = false
      }
      const e = this.items.get(id)?.source
      if (
        e &&
        visible &&
        (camera.userData.renderMask ?? 65535) & (1 << (e.renderLayer ?? 0)) &&
        !(editor && e.locked)
      )
        return e
    }
  }
  thumbnail() {
    const canvas = document.createElement('canvas')
    canvas.width = 576
    canvas.height = 324
    canvas.getContext('2d')!.drawImage(this.renderer.domElement, 0, 0, 576, 324)
    return canvas.toDataURL('image/webp', 0.88)
  }
  dispose() {
    this.localShadows?.dispose()
    free(this.root)
    this.sunLamp?.dispose()
    this.backdrop?.material.uniforms.skyMap.value?.dispose()
    this.backdrop?.geometry.dispose()
    this.backdrop?.material.dispose()
    this.colorPass?.dispose()
    this.items.clear()
    for (const { texture } of this.textures.values()) texture.dispose()
    this.textures.clear()
    this.renderer.dispose()
    this.renderer.forceContextLoss()
  }
}
