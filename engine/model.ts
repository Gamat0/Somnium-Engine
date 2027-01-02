// SPDX-License-Identifier: MIT
// Definição do formato legível .somnium. O mesmo esquema verifica a importação e o build.
import { z } from 'zod'
import { materialCombinations } from './body-access'
import { materialErrors, resolveMaterials } from './materials'
import { graphSchema } from './graph'
import { directorSchema } from './director-schema'
import { stateMachineSchema } from './state-machine-schema'
import { logicSchema } from './logic-schema'
import { logicActions, relinkAction } from './logic-references'
import { checkTable, initialTable } from './locale'
import { behaviors, parameters, API_VERSION } from '../extensions'
import { checkInputActions } from './input-actions'
import { inputAxisSchema } from './input-axes'

export const VERSION = '0.19.0'
export const FORMAT = 1
export const id = () => crypto.randomUUID()
export const clone = <T>(v: T): T => structuredClone(v)
export const vec = (x = 0, y = 0, z = 0): Vec => [x, y, z]
export type Vec = [number, number, number]
const scalar = z.number().min(-1e6).max(1e6)
const unit = z.number().min(0).max(1)
const v3 = z.tuple([scalar, scalar, scalar])
const moment = z.number().min(0).max(1e12)
const key = z.string().regex(/^[0-9a-zA-Z_-]{1,80}$/)
const col = z.string().regex(/^#[0-9a-fA-F]{6}$/)
const small = z.string().max(256)
const name = small.trim().min(1)
export const shapes = [
  'box',
  'sphere',
  'cylinder',
  'cone',
  'torus',
  'capsule',
  'crystal',
  'plane',
  'circle',
  'sprite',
  'model',
  'terrain',
  'text',
] as const
export type Shape = (typeof shapes)[number]
export const events = ['start', 'enter', 'exit', 'interact', 'click', 'key', 'timer', 'score'] as const
export const actions = [
  'message',
  'add',
  'win',
  'lose',
  'destroy',
  'enable',
  'disable',
  'toggle',
  'sound',
  'scene',
  'move',
  'velocity',
  'spawn',
  'restart',
  'color',
  'animate',
  'set',
  'damage',
] as const
export const tracks = ['x', 'y', 'z', 'rx', 'ry', 'rz', 'sx', 'sy', 'sz', 'opacity', 'intensity'] as const
export type Track = (typeof tracks)[number]
export const ruleSchema = z.object({
  when: z.enum(events),
  test: small,
  action: z.enum(actions),
  target: small,
  value: small,
  once: z.boolean(),
})
export type Rule = z.infer<typeof ruleSchema>
const surface = {
  color: col,
  emission: col,
  emissionIntensity: z.number().min(0).max(65504).optional(),
  roughness: unit,
  metalness: unit,
  opacity: unit,
  alphaMode: z.enum(['opaque', 'blend', 'additive']).optional(),
  cullFace: z.enum(['front', 'back', 'none']).optional(),
  asset: small,
  unlit: z.boolean(),
  tile: z.number().min(0.01).max(256),
  tileY: z.number().min(0.01).max(256).optional(),
  offsetUV: z.tuple([scalar, scalar]).optional(),
  relief: z.number().min(0).max(4).optional(),
  normalMap: small.optional(),
  normalScale: z.number().min(0).max(4).optional(),
  normalYUp: z.boolean().optional(),
  metalRoughMap: small.optional(),
  occlusionMap: small.optional(),
  occlusionStrength: unit.optional(),
  emissionMap: small.optional(),
  occlusion: unit.optional(),
  alphaCut: unit.optional(),
  receive: z.boolean().optional(),
  graph: graphSchema.optional(),
}
export const materialSchema = z.object({ id: key, name, ...surface })
export type Material = z.infer<typeof materialSchema>
const spriteSheet = z
  .object({
    columns: z.int().min(1).max(512),
    rows: z.int().min(1).max(512),
    start: z.int().min(0),
    end: z.int().min(0),
    fixed: z.int().min(0).optional(),
    loop: z.boolean(),
    pingpong: z.boolean(),
  })
  .refine(
    (s) => s.start <= s.end && Math.max(s.end, s.fixed ?? 0) < s.columns * s.rows,
    'Quadro fora da folha de sprites.',
  )
export type SpriteSheet = z.infer<typeof spriteSheet>
const combine = z.enum(materialCombinations).optional()
const triangleMesh = z.object({
  vertices: z.array(v3).min(3).max(65536),
  indices: z.array(z.int().min(0).max(65535)).min(3).max(393216),
}).refine(
  (mesh) => mesh.indices.length % 3 === 0 && mesh.indices.every((i) => i < mesh.vertices.length),
  'Cada triângulo precisa de três índices de vértices válidos.',
)
// Raio físico em metros para luzes locais no perfil HDRP. A ausência continua
// distinguível de um raio zero escolhido explicitamente.
export const defaultSourceRadius = 0.025
export const maxSourceRadius = 1000
export const componentSchemas = {
  mesh: z.object({
    shape: z.enum(shapes),
    ...surface,
    material: key.optional(),
    enabled: z.boolean().optional(),
    forceRenderingOff: z.boolean().optional(),
    cast: z.boolean(),
    shadowMode: z.enum(['normal', 'twoSided', 'only']).optional(),
    text: small,
    frames: z.int().min(1).max(512),
    fps: z.number().min(0).max(120),
    clip: small,
    sheet: spriteSheet.optional(),
    spriteSize: z.tuple([z.number().positive().max(1e6), z.number().positive().max(1e6)]).optional(),
    spriteFlip: z.int().min(0).max(3).optional(),
    spriteLit: z.boolean().optional(),
    spriteLayer: z.int32().optional(),
  }),
  collider: z.object({
    shape: z.enum(['box', 'sphere', 'capsule']).default('box'),
    triangleMesh: triangleMesh.optional(),
    capsuleAxis: z.enum(['x', 'y', 'z']).optional(),
    type: z.enum(['static', 'dynamic', 'kinematic']),
    size: v3,
    offset: v3,
    mass: z.number().min(0.001).max(100000),
    simulated: z.boolean().optional(),
    useAutoMass: z.boolean().optional(),
    density: z.number().min(0).max(1e6).optional(),
    gravity: scalar,
    bounce: unit,
    continuous: z.boolean().optional(),
    speculative: z.boolean().optional(),
    // Zero ou ausente conserva o apoio simétrico dos projetos Somnium.
    solverIterations: z.int().min(0).max(32).optional(),
    solverVelocityIterations: z.int().min(1).max(32).optional(),
    bounceCombine: combine,
    frictionCombine: combine,
    friction: z.number().min(0).max(4).optional(),
    staticFriction: z.number().min(0).max(4).optional(),
    drag: z.number().min(0).max(1000).optional(),
    locks: z.int().min(0).max(7).optional(),
    // A pose usa graus, a velocidade angular mundial usa rad/s (Z em 2D).
    angularVelocity: v3.optional(),
    angularDamping: z.number().min(0).max(1000).optional(),
    maxAngularVelocity: z.number().min(0).max(1e6).optional(),
    maxLinearVelocity: z.number().min(0).max(1e16).optional(),
    rotationLocks: z.int().min(0).max(7).optional(),
    centerOfMass: v3.optional(),
    inertiaTensor: z.tuple([moment, moment, moment]).optional(),
    inertiaTensorRotation: v3.optional(),
    interpolation: z.enum(['none', 'interpolate', 'extrapolate']).optional(),
    joint: z
      .object({
        kind: z.enum(['fixed', 'distance', 'rope', 'spring', 'hinge']),
        target: small,
        anchor: v3,
        distance: z.number().min(0).max(100000),
        stiffness: z.number().min(0).max(100000),
        damper: z.number().min(0).max(100000),
        connected: z.boolean(),
        pivot: v3.optional(),
        autoAnchor: z.boolean().optional(),
        useConnectedAnchor: z.boolean().optional(),
        axis: v3.optional(),
        limits: z.boolean().optional(),
        minAngle: z.number().min(-180).max(180).optional(),
        maxAngle: z.number().min(-180).max(180).optional(),
        motor: z.boolean().optional(),
        freeSpin: z.boolean().optional(),
        motorSpeed: scalar.optional(),
        motorTorque: z.number().min(0).max(1e9).optional(),
        spring: z.boolean().optional(),
        springStrength: z.number().min(0).max(1e9).optional(),
        springDamper: z.number().min(0).max(1e9).optional(),
        springTarget: z.number().min(-180).max(180).optional(),
        useAcceleration: z.boolean().optional(),
      })
      .optional(),
    sensor: z.boolean(),
    layer: z.int().min(1).max(65535),
    mask: z.int().min(0).max(65535),
    velocity: v3,
  }),
  controller: z.object({
    mode: z.enum(['top', 'platform', 'walk', 'fly', 'first']),
    speed: scalar,
    jump: scalar,
    health: scalar,
    face: z.boolean(),
    eye: scalar.default(0.52),
    sensitivity: z.number().min(0.01).max(5).default(0.22),
  }),
  camera: z.object({
    enabled: z.boolean().optional(),
    renderType: z.enum(['base', 'overlay']).optional(),
    clearDepth: z.boolean().optional(),
    cameraStack: z.array(key).max(8).optional(),
    screenPasses: z
      .array(
        z.object({
          material: key,
          enabled: z.boolean().optional(),
          intensity: unit.optional(),
        }),
      )
      .max(4)
      .optional(),
    cullingMask: z.int().min(0).max(65535).optional(),
    nearClip: z.number().min(0.001).max(999999).optional(),
    farClip: z.number().min(0.01).max(1000000).optional(),
    volumeMask: z.int().min(0).max(65535).optional(),
    volumeAnchor: small.optional(),
    postProcessing: z.boolean().optional(),
    fxaa: z.boolean().optional(),
    renderShadows: z.boolean().optional(),
    pipelineData: z.enum(['urp', 'hdrp']).optional(),
    colorGradingMode: z.enum(['ldr', 'hdr']).optional(),
    colorGradingLutSize: z.number().int().min(16).max(65).optional(),
    backgroundColor: col.optional(),
    projection: z.enum(['orthographic', 'perspective']),
    size: z.number().min(0.1).max(10000),
    fov: z.number().min(5).max(165),
    follow: small,
    offset: v3,
    smoothing: z.number().min(0).max(100),
  }),
  light: z.object({
    type: z.enum(['point', 'sun', 'spot', 'ambient', 'global2d', 'spot2d']),
    // IDs de ordenação da origem. Não são índices da máscara de câmera.
    spriteLayers: z.array(z.int32()).max(256).optional(),
    innerRadius: z.number().min(0).max(1e6).optional(),
    outerAngle2D: z.number().min(0).max(360).optional(),
    innerAngle2D: z.number().min(0).max(360).optional(),
    falloff2D: unit.optional(),
    enabled: z.boolean().optional(),
    aimFromRotation: z.boolean().optional(),
    sourceRadius: z.number().finite().min(0).max(maxSourceRadius).optional(),
    spotAngle: z.number().min(1).max(178).optional(),
    penumbra: unit.optional(),
    quadraticSpot: z.boolean().optional(),
    shadowStrength: unit.optional(),
    hardShadows: z.boolean().optional(),
    color: col,
    power: z.number().min(0).max(1e5),
    range: scalar,
    shadows: z.boolean(),
  }),
  sound: z.object({
    asset: small,
    volume: unit,
    loop: z.boolean(),
    autoplay: z.boolean(),
    spatial: z.boolean(),
    tone: z.enum(['chime', 'tap', 'error', 'jump', 'none']),
  }),
  behavior: z.object({ id: key, values: z.record(key, scalar) }),
  script: z.object({ code: z.string().max(80000) }),
  rules: z.array(ruleSchema).max(200),
  animator: z.object({
    duration: z.number().min(0.01).max(3600),
    loop: z.boolean(),
    auto: z.boolean(),
    pingpong: z.boolean(),
    keys: z
      .array(
        z.object({
          time: scalar,
          track: z.enum(tracks),
          value: scalar,
          ease: z.enum(['linear', 'smooth', 'step']),
        }),
      )
      .max(10000),
  }),
  particles: z.object({
    color: col,
    end: col,
    count: z.int().min(1).max(2000),
    size: scalar,
    lifetime: z.number().min(0.05).max(100),
    spread: scalar,
    velocity: v3,
    gravity: scalar,
  }),
  agent: z.object({
    target: small,
    speed: scalar,
    range: scalar,
    stop: scalar,
    grid: z.number().min(0.1).max(50),
  }),
  ui: z.object({
    type: z.enum(['label', 'button', 'bar', 'image']),
    text: small,
    x: scalar,
    y: scalar,
    width: scalar,
    height: scalar,
    color: col,
    background: col,
    opacity: unit,
    size: scalar,
    asset: small,
    align: z.enum(['left', 'center', 'right']),
  }),
  tiles: z.object({
    cell: z.number().min(0.01).max(100),
    solid: z.boolean(),
    data: z.record(z.string().regex(/^-?\d{1,5},-?\d{1,5}$/), col),
  }),
  terrain: z.object({
    seed: scalar,
    height: scalar,
    detail: z.int().min(2).max(128),
    color: col,
    solid: z.boolean().optional(),
    group: key.optional(),
    generator: z.object({
      preset: z.enum(['hills', 'mountains', 'dunes', 'island', 'flat']),
      frequency: z.number().min(0.125).max(32),
      octaves: z.int().min(1).max(8),
      persistence: unit,
      lacunarity: z.number().min(1).max(4),
      offsetX: z.number().min(-4096).max(4096),
      offsetZ: z.number().min(-4096).max(4096),
      erosion: z.int().min(0).max(24),
      terraces: z.int().min(0).max(64).refine((n) => n !== 1),
    }).optional(),
    layers: z.array(col).length(4).optional(),
    paint: z.string().min(48).max(88752).optional(),
    holes: z.array(z.int().min(0).max(16383)).max(16384).optional(),
    heights: z
      .array(scalar)
      .min(9)
      .max(16641)
      .refine((a) => Number.isInteger(Math.sqrt(a.length)))
      .optional(),
  }).superRefine((t, ctx) => {
    if (t.holes && (t.holes.some((i) => i >= t.detail ** 2) || new Set(t.holes).size !== t.holes.length))
      ctx.addIssue({ code: 'custom', message: 'Células de recorte inválidas ou repetidas.', path: ['holes'] })
    if (t.paint !== undefined) {
      const bytes = (t.detail + 1) ** 2 * 4
      const pad = (3 - (bytes % 3)) % 3
      if (!t.layers || t.paint.length !== Math.ceil(bytes / 3) * 4 ||
          !t.paint.endsWith('='.repeat(pad)) || !/^[a-zA-Z0-9+/]+$/.test(t.paint.slice(0, t.paint.length - pad)))
        ctx.addIssue({ code: 'custom', message: 'Pesos de pintura incompatíveis com a resolução.', path: ['paint'] })
    }
  }),
}
export type Component = keyof typeof componentSchemas
const csharpSource = z.object({
  id: key,
  name: z.string().regex(/^[\p{L}_][\p{L}\p{N}_]{0,79}\.cs$/u),
  code: z.string().max(250000),
})
// Os tipos numéricos de campos C# têm faixas próprias. Não são coordenadas de cena.
export const maxScriptText = 65_536
const csharpValue = z.union([z.number(), z.string().max(maxScriptText), z.boolean(), z.array(scalar).min(2).max(4)])
const eventBinding = z
  .object({
    target: z.union([key, z.literal('')]),
    component: z.string().regex(/^(?:[0-9a-zA-Z_-]{1,80}|\$[A-Za-z]{1,64})?$/),
    method: small,
    state: z.enum(['Off', 'EditorAndRuntime', 'RuntimeOnly']),
    mode: z.enum(['dynamic', 'void', 'int', 'float', 'string', 'bool', 'GameObject']),
    argument: z.union([z.number(), z.string().max(2048), z.boolean()]).optional(),
  })
  .refine(({ mode, argument }) => {
    if (argument === undefined) return true
    switch (mode) {
      case 'int':
        return typeof argument === 'number' && Number.isInteger(argument) && argument >= -2147483648 && argument <= 2147483647
      case 'float':
        return typeof argument === 'number' && Number.isFinite(Math.fround(argument))
      case 'string':
        return typeof argument === 'string'
      case 'bool':
        return typeof argument === 'boolean'
      case 'GameObject':
        return argument === '' || key.safeParse(argument).success
      default:
        return false
    }
  }, 'Argumento incompatível com o método do evento.')
export type EventBinding = z.infer<typeof eventBinding>
const csharpComponent = z.object({
  id: key,
  script: key,
  enabled: z.boolean(),
  values: z.record(small, csharpValue),
  events: z.record(small, z.array(eventBinding).max(256)).optional(),
})
export type CSharpSource = z.infer<typeof csharpSource>
export type CSharpComponent = z.infer<typeof csharpComponent>
export type CSharpValue = z.infer<typeof csharpValue>
export const lodSchema = z.object({
  size: z.number().min(0.001).max(100000),
  heights: z
    .array(z.number().min(0).max(1))
    .min(1)
    .max(6)
    .refine(
      (xs) => xs.every((x, i) => i === 0 || x < xs[i - 1]),
      'Os limites dos níveis devem estar em ordem decrescente.',
    ),
})
const entitySchema = z
  .object({
    prefabLink: z.object({ root: key, source: key }).optional(),
    renderLayer: z.int().min(0).max(15).optional(),
    lodGroup: lodSchema.optional(),
    lodIndex: z.int().min(0).max(5).optional(),
    components: z.array(csharpComponent).max(64).optional(),
    stateMachine: stateMachineSchema(componentSchemas.animator).optional(),
    logic: logicSchema(events, actions).optional(),
    id: key,
    name,
    tag: small,
    parent: small,
    active: z.boolean(),
    locked: z.boolean(),
    position: v3,
    rotation: v3,
    scale: v3,
    prefab: small,
  })
  .extend(z.object(componentSchemas).partial().shape)
// Relógios de reprodução pertencem à sessão. O schema nunca grava uma
// transição intermediária no arquivo do projeto ou no prefab.
export interface ModelMotion {
  index: number
  origin: number
  previous: number
  previousOrigin: number
  start: number
  duration: number
}
export type Entity = z.infer<typeof entitySchema>
// Um valor nulo no quadro restaura um campo opcional ausente no material.
export type SurfaceField =
  | 'metalness'
  | 'roughness'
  | 'normalScale'
  | 'occlusionStrength'
  | 'emission'
  | 'emissionIntensity'
  | 'alphaCut'
  | 'tile'
  | 'tileY'
  | 'offsetUV'
export type RendererField = 'enabled' | 'forceRenderingOff' | 'cast' | 'receive' | 'shadowMode'
export type MaterialChanges = { [K in SurfaceField | RendererField]?: NonNullable<Entity['mesh']>[K] | null }
export type LiveEntity = Entity & { modelMotion?: ModelMotion; materialChanges?: MaterialChanges }
const signedUnit = z.number().min(-1).max(1)
const wheelColor = z.number().min(0).max(2).optional()
const volumeChannel = z.enum([
  'exposure',
  'contrast',
  'saturation',
  'temperature',
  'tint',
  'filmic',
  'vignette',
  'vignetteColor',
  'vignetteSmoothness',
  'vignetteX',
  'vignetteY',
  'whiteTint',
  'hue',
  'distortion',
  'lensX',
  'lensY',
  'lensAxisX',
  'lensAxisY',
  'lensScale',
  'bloomTint',
  'grainResponse',
  'fringe',
  'grain',
  'bloom',
  'threshold',
  'spread',
  'mixRR',
  'mixRG',
  'mixRB',
  'mixGR',
  'mixGG',
  'mixGB',
  'mixBR',
  'mixBG',
  'mixBB',
  'splitShadows',
  'splitHighlights',
  'splitBalance',
  'liftR',
  'liftG',
  'liftB',
  'liftW',
  'gammaR',
  'gammaG',
  'gammaB',
  'gammaW',
  'gainR',
  'gainG',
  'gainB',
  'gainW',
])
const volumeShape = {
  center: v3,
  boxSize: v3.refine((axes) => axes.every((a) => a >= 0.01 && a <= 100000)).optional(),
  boxRotation: v3.optional(),
}
const volumeRadius = z.number().min(0.01).max(100000)
const additionalShape = z
  .object({ ...volumeShape, radius: volumeRadius.optional() })
  .refine((shape) => shape.boxSize !== undefined || shape.radius !== undefined)
const volumeSchema = z.object({
  name,
  enabled: z.boolean(),
  weight: unit,
  local: z.boolean(),
  ...volumeShape,
  additionalShapes: z.array(additionalShape).optional(),
  overrides: z
    .array(volumeChannel)
    .max(volumeChannel.options.length)
    .refine((entries) => new Set(entries).size === entries.length)
    .optional(),
  owner: small.optional(),
  ownerOrigin: v3.optional(),
  ownerRotation: v3.optional(),
  ownerScale: v3.optional(),
  priority: z.number().finite().optional(),
  effects: z.array(z.string().min(1).max(48)).max(32).optional(),
  layer: z.int().min(0).max(15).optional(),
  mixRR: z.number().min(-2).max(2).optional(),
  mixRG: z.number().min(-2).max(2).optional(),
  mixRB: z.number().min(-2).max(2).optional(),
  mixGR: z.number().min(-2).max(2).optional(),
  mixGG: z.number().min(-2).max(2).optional(),
  mixGB: z.number().min(-2).max(2).optional(),
  mixBR: z.number().min(-2).max(2).optional(),
  mixBG: z.number().min(-2).max(2).optional(),
  mixBB: z.number().min(-2).max(2).optional(),
  splitShadows: col.optional(),
  splitHighlights: col.optional(),
  splitBalance: signedUnit.optional(),
  liftR: wheelColor,
  liftG: wheelColor,
  liftB: wheelColor,
  liftW: signedUnit.optional(),
  gammaR: wheelColor,
  gammaG: wheelColor,
  gammaB: wheelColor,
  gammaW: signedUnit.optional(),
  gainR: wheelColor,
  gainG: wheelColor,
  gainB: wheelColor,
  gainW: signedUnit.optional(),
  quadraticFalloff: z.boolean().optional(),
  radius: volumeRadius,
  falloff: z.number().min(0).max(100000),
  exposure: z.number().min(-6).max(6),
  contrast: signedUnit,
  saturation: signedUnit,
  temperature: signedUnit,
  vignette: unit,
  vignetteColor: col.optional(),
  vignetteSmoothness: unit.optional(),
  vignetteX: unit.optional(),
  vignetteY: unit.optional(),
  whiteTint: signedUnit.optional(),
  hue: signedUnit.optional(),
  distortion: signedUnit,
  lensX: unit.optional(),
  lensY: unit.optional(),
  lensAxisX: unit.optional(),
  lensAxisY: unit.optional(),
  lensScale: z.number().min(0.01).max(5).optional(),
  bloomTint: col.optional(),
  grainResponse: unit.optional(),
  fringe: unit,
  grain: unit,
  tint: col,
  filmic: unit,
  bloom: z.number().min(0).max(4),
  threshold: z.number().min(0).max(8),
  spread: z.number().min(0.25).max(4),
})
export type Volume = z.infer<typeof volumeSchema>
const sceneSchema = z.object({
  id: key,
  name,
  director: directorSchema(componentSchemas.animator).optional(),
  additive: z
    .array(z.object({ scene: key, offset: v3 }))
    .max(32)
    .optional(),
  mode: z.enum(['2D', '3D']),
  background: col,
  sky: z.enum(['clear', 'lagoon', 'skybox']).optional(),
  sun: small.optional(),
  sunSize: z.number().min(0).max(20).optional(),
  skyExposure: z.number().min(-4).max(4).optional(),
  skyClouds: unit.optional(),
  skyHaze: unit.optional(),
  skyTint: col.optional(),
  skyImage: small.optional(),
  skyRotation: z.number().min(-360).max(360).optional(),
  volumes: z.array(volumeSchema).max(16).optional(),
  editorView: z
    .object({
      position: v3,
      rotation: v3,
      camera: componentSchemas.camera,
      fitAspect: z.number().min(0.1).max(10).optional(),
      focusDepth: z.number().min(0.0001).max(1e8).optional(),
    })
    .optional(),
  ambient: col,
  ambientGround: col.optional(),
  power: z.number().min(0).max(100),
  fog: z.number().min(0).max(1),
  fogColor: col.optional(),
  fogDensity: unit.optional(),
  fogEnabled: z.boolean().optional(),
  fogMode: z.enum(['linear', 'exp', 'exp2']).optional(),
  fogStart: z.number().min(0).max(1e6).optional(),
  fogEnd: z.number().min(0).max(1e6).optional(),
  gravity: scalar,
  gravityX: scalar.optional(),
  gravityZ: scalar.optional(),
  maxTranslationSpeed2D: z.number().min(0.0001).max(3.4028234663852886e38).optional(),
  deferredMoves2D: z.literal(true).optional(),
  initialTriggers3D: z.literal(true).optional(),
  camera: small,
  entities: z.array(entitySchema).max(8192),
})
export type Scene = z.infer<typeof sceneSchema>
const assetSchema = z.object({
  id: key,
  name,
  kind: z.enum(['image', 'audio', 'model']),
  data: z
    .string()
    .max(45000000)
    .regex(
      /^data:(?:image\/(?:jpeg|png|webp|gif)|audio\/(?:mpeg|ogg|wav|webm|mp4)|model\/gltf-binary);base64,[A-Za-z0-9+/]+=*$/,
    ),
})
export type Asset = z.infer<typeof assetSchema>
const prefabSchema = z.object({ id: key, name, entities: z.array(entitySchema).min(1).max(4096) })
export type Prefab = z.infer<typeof prefabSchema>
const inputs = z.object({
  left: small,
  right: small,
  up: small,
  down: small,
  jump: small,
  use: small,
  fire: small,
})
export type Action = keyof z.infer<typeof inputs>
const translations = z.object({
  locales: z.array(z.string().min(2).max(64)).min(1).max(32),
  rows: z.array(z.object({ key, values: z.array(z.string().max(2048)).min(1).max(32) })).max(4096),
})
const projectSchema = z.object({
  materials: z.array(materialSchema).max(1000).default([]),
  layerNames: z.array(z.string().trim().min(1).max(48)).length(16).optional(),
  translations: translations.default(initialTable),
  scripts: z.array(csharpSource).max(512).default([]),
  editorTools: z.array(csharpSource).max(128).optional(),
  unityImports: z
    .array(
      z.object({
        fingerprint: z.string().regex(/^[a-f0-9]{64}$/),
        scenes: z.array(key).max(128),
        prefabs: z.array(key).max(128),
        materials: z.array(key).max(128),
        scripts: z.array(key).max(128),
        assets: z.array(key).max(128),
      }),
    )
    .max(64)
    .optional(),
  format: z.literal(FORMAT),
  id: key,
  name,
  updated: z.number(),
  template: small,
  scenes: z.array(sceneSchema).min(1).max(200),
  start: key,
  assets: z.array(assetSchema).max(2000),
  prefabs: z.array(prefabSchema).max(500),
  input: inputs,
  fpsMouse: z.boolean().optional(),
  inputAxes: z.array(inputAxisSchema).max(256).optional(),
  inputActions: z
    .array(z.object({ name: z.string().min(1).max(48), bindings: small }))
    .max(64)
    .optional(),
  volume: unit,
  shadows: z.boolean(),
  width: z.int().min(160).max(7680),
  height: z.int().min(90).max(4320),
  goal: small,
  cover: z
    .string()
    .max(500000)
    .regex(/^(?:data:image\/(?:jpeg|webp|png);base64,[a-zA-Z0-9+/]+=*)?$/),
  author: small,
  version: small,
})
export type Project = z.infer<typeof projectSchema>
export type Mode = Scene['mode']

// No Player a marca da cena substitui o histórico de importações do projeto.
export function importedTriggers3D(project: Project, scene: Scene) {
  if (scene.mode !== '3D') return false
  return scene.initialTriggers3D || project.unityImports?.some((batch) => batch.scenes.includes(scene.id)) === true
}

export function importedMotion2D(project: Project, scene: Scene) {
  if (scene.mode !== '2D') return false
  return scene.deferredMoves2D || project.unityImports?.some((batch) => batch.scenes.includes(scene.id)) === true
}

export function entity(name: string, props: Partial<Entity> = {}): Entity {
  return {
    id: id(),
    name,
    tag: '',
    active: true,
    locked: false,
    parent: '',
    position: vec(),
    rotation: vec(),
    scale: vec(1, 1, 1),
    prefab: '',
    ...props,
  }
}
export function defaults() {
  return {
    mesh: {
      shape: 'box',
      color: '#62b6ee',
      emission: '#000000',
      roughness: 0.75,
      metalness: 0.05,
      opacity: 1,
      asset: '',
      unlit: false,
      cast: true,
      tile: 1,
      text: 'Somnium',
      frames: 1,
      fps: 8,
      clip: '',
    },
    collider: {
      shape: 'box',
      type: 'static',
      size: vec(1, 1, 1),
      offset: vec(),
      mass: 1,
      gravity: 0,
      bounce: 0,
      continuous: false,
      sensor: false,
      layer: 1,
      mask: 65535,
      velocity: vec(),
    },
    controller: { mode: 'top', speed: 5, jump: 8, health: 3, face: false, eye: 0.52, sensitivity: 0.22 },
    camera: {
      projection: 'orthographic',
      size: 10,
      fov: 48,
      follow: '',
      offset: vec(0, 0, 20),
      smoothing: 7,
    },
    light: { type: 'point', color: '#fff2ce', power: 20, range: 9, shadows: false },
    sound: { asset: '', volume: 0.5, loop: false, autoplay: false, spatial: false, tone: 'chime' },
    behavior: { id: 'spin', values: parameters('spin') },
    script: {
      code: '-- Executado uma vez por passo de simulação\nfunction update(dt)\n  rotate(0, 0, 45 * dt)\nend',
    },
    rules: [{ when: 'interact', test: '', action: 'message', value: 'Olá, mundo!', target: '', once: false }],
    animator: { duration: 2, loop: true, auto: true, pingpong: false, keys: [] },
    particles: {
      color: '#ffe6ae',
      end: '#fa8e8e',
      count: 32,
      size: 0.08,
      lifetime: 2,
      spread: 1,
      velocity: vec(0, 1, 0),
      gravity: 0,
    },
    agent: { target: '', speed: 2, range: 20, stop: 1, grid: 0.5 },
    ui: {
      type: 'label',
      text: 'Pontos  {score}',
      x: 12,
      y: 8,
      width: 20,
      height: 7,
      color: '#ffffff',
      background: '#111527',
      opacity: 0.75,
      size: 24,
      asset: '',
      align: 'center',
    },
    tiles: { cell: 1, solid: false, data: {} },
    terrain: { seed: 4, height: 1, detail: 48, color: '#dbcbb3' },
  } satisfies Required<Pick<Entity, Component>>
}
export function part<K extends Component>(
  kind: K,
  props: Partial<NonNullable<Entity[K]>> = {},
): NonNullable<Entity[K]> {
  return Object.assign(defaults()[kind], props) as unknown as NonNullable<Entity[K]>
}
export function object(
  name: string,
  shape: Shape,
  position: Vec,
  scale: Vec,
  color: string,
  props: Partial<Entity> = {},
) {
  return entity(name, { position, scale, mesh: part('mesh', { shape, color }), ...props })
}
export function scene(name: string, mode: Mode): Scene {
  const camera = entity(
    'Câmera principal',
    mode === '2D'
      ? { position: vec(0, 0, 20), camera: part('camera') }
      : {
          position: vec(0, 7, 12),
          rotation: vec(-30, 0, 0),
          camera: part('camera', { projection: 'perspective', offset: vec(0, 7, 12) }),
        },
  )
  const entities = [camera]
  if (mode === '3D')
    entities.push(
      entity('Sol', {
        position: vec(6, 12, 6),
        light: part('light', { type: 'sun', power: 2, shadows: true }),
      }),
    )
  return {
    id: id(),
    name,
    mode,
    background: mode === '2D' ? '#11274b' : '#94adc9',
    ambient: '#e7edff',
    power: mode === '2D' ? 2.8 : 1.6,
    fog: 0,
    gravity: -22,
    ...(mode === '2D' ? { maxTranslationSpeed2D: 100 } : {}),
    camera: camera.id,
    entities,
  }
}
// Somente as cenas 3D em branco começam com Skybox. Cenas antigas e modelos
// com iluminação própria mantêm o enquadramento e o fundo originais.
export function blankScene(name: string, mode: Mode): Scene {
  const s = scene(name, mode)
  s.gravity = -9.81
  Object.assign(s.entities[0].camera!, { fov: 60, nearClip: 0.3, farClip: 1000 })
  if (mode === '3D') {
    const [camera, sun] = s.entities
    s.sky = 'skybox'
    camera.position = vec(0, 2, 11)
    camera.rotation = vec(-9, 0, 0)
    camera.camera!.offset = [...camera.position]
    sun.position = vec(0, 2.5, 0)
    sun.rotation = vec(-10, -159, 0)
    sun.light!.aimFromRotation = true
    sun.light!.color = '#fff1dc'
  }
  return s
}
export function project(name: string, mode: Mode, template = 'empty'): Project {
  const main = template === 'space' ? blankScene('Principal', mode) : scene('Principal', mode)
  return {
    format: FORMAT,
    id: id(),
    name,
    updated: Date.now(),
    template,
    translations: initialTable(),
    materials: [],
    scripts: [],
    scenes: [main],
    start: main.id,
    assets: [],
    prefabs: [],
    volume: 0.75,
    shadows: true,
    width: 1280,
    height: 720,
    goal: '',
    cover: '',
    author: '',
    version: '1.0.0',
    input: {
      left: 'KeyA,ArrowLeft',
      right: 'KeyD,ArrowRight',
      up: 'KeyW,ArrowUp',
      down: 'KeyS,ArrowDown',
      jump: 'Space',
      use: 'KeyE,Enter',
      fire: 'Mouse0,KeyF',
    },
  }
}
export function subtree(entities: Entity[], root: string) {
  const all = new Set([root])
  let n = 0
  while (n !== all.size) {
    n = all.size
    for (const e of entities) if (all.has(e.parent)) all.add(e.id)
  }
  return entities.filter((e) => all.has(e.id)).sort((a, b) => Number(b.id === root) - Number(a.id === root))
}
export function instantiate(source: Entity[], external = true) {
  const map = new Map(source.map((e) => [e.id, id()]))
  // Um ID de componente só é único no objeto que o contém.
  const scripts = new Map(source.map((e) => [e.id, new Map(e.components?.map((c) => [c.id, id()]))]))
  const ref = (k: string) => map.get(k) ?? (external ? k : '')
  return clone(source).map((e) => {
    const components = scripts.get(e.id)!
    e.id = ref(e.id)
    e.parent = ref(e.parent)
    if (e.prefabLink) {
      const root = map.get(e.prefabLink.root)
      if (root) e.prefabLink.root = root
      else delete e.prefabLink
    }
    for (const c of e.components ?? []) {
      c.id = components.get(c.id)!
      for (const calls of Object.values(c.events ?? {})) {
        for (const call of calls) {
          call.component = scripts.get(call.target)?.get(call.component) ?? call.component
          call.target = ref(call.target)
          if (call.mode === 'GameObject' && typeof call.argument === 'string') call.argument = ref(call.argument)
        }
      }
      for (const [name, value] of Object.entries(c.values)) {
        if (typeof value === 'string' && map.has(value)) c.values[name] = map.get(value)!
      }
    }
    if (e.camera) {
      e.camera.follow = ref(e.camera.follow)
      if (e.camera.volumeAnchor) e.camera.volumeAnchor = ref(e.camera.volumeAnchor)
      if (e.camera.cameraStack) e.camera.cameraStack = e.camera.cameraStack.map(ref).filter(Boolean)
    }
    if (e.agent) e.agent.target = ref(e.agent.target)
    if (e.collider?.joint?.target) {
      const next = ref(e.collider.joint.target)
      if (next) e.collider.joint.target = next
      else delete e.collider.joint
    }
    for (const r of e.rules ?? [])
      if (r.target !== '$player' && r.action !== 'scene' && r.action !== 'spawn') r.target = ref(r.target)
    for (const block of logicActions(e))
      if (block.target !== '$player' && block.action !== 'scene' && block.action !== 'spawn')
        relinkAction(block, ref(block.target))
    return e
  })
}
// Um volume vinculado pertence ao ramo do objeto. O centro de autoria é
// conservado para o renderizador aplicar apenas o deslocamento da cópia.
export function copyVolumes(
  volumes: readonly Volume[] | undefined,
  source: readonly Entity[],
  batch: readonly Entity[],
) {
  if (!volumes?.length) return []
  const ids = new Map(source.map((e, i) => [e.id, batch[i].id]))
  const result: Volume[] = []
  for (const volume of volumes) {
    const owner = volume.owner && ids.get(volume.owner)
    if (owner) result.push({ ...clone(volume), owner })
  }
  return result
}
export function attachVolumes(scene: Scene, items: Volume[]) {
  if (!items.length) return
  scene.volumes = [...(scene.volumes ?? []), ...items].sort((a, b) => (a.priority ?? 0) - (b.priority ?? 0))
}
// A cena editada pode também participar de uma ou mais composições como camada.
export function maxSceneVolumes(p: Project, current: Scene) {
  const counts = new Map(p.scenes.map((s) => [s.id, s.volumes?.length ?? 0]))
  let limit = 16
  for (const s of p.scenes) {
    if (!s.additive?.length) continue
    const ids = [s.id, ...s.additive.map((link) => link.scene)]
    if (!ids.includes(current.id)) continue
    const others = ids.reduce((n, key) => n + (key === current.id ? 0 : (counts.get(key) ?? 0)), 0)
    limit = Math.min(limit, 16 - others)
  }
  return Math.max(0, limit)
}
export const isBaseCamera = (e?: Entity): boolean => !!e?.camera && e.camera.renderType !== 'overlay'

// A seleção de autoria permanece intacta enquanto uma base substituta está ativa.
export function activeBaseCamera(s: Pick<Scene, 'entities' | 'camera'>): Entity | undefined {
  let objects: Map<string, Entity> | undefined
  function available(e: Entity) {
    if (!isBaseCamera(e) || !e.active || e.camera?.enabled === false) return false
    if (!e.parent) return true
    objects ??= new Map(s.entities.map((o) => [o.id, o]))
    let parent = e.parent
    for (let depth = 0; parent; depth++) {
      const node = objects.get(parent)
      if (depth >= 64 || !node?.active) return false
      parent = node.parent
    }
    return true
  }
  const primary = s.entities.find((e) => e.id === s.camera)
  return primary && available(primary) ? primary : s.entities.find(available)
}
export function checkCameraStacks(entities: Entity[], main = '') {
  const cameras = new Map(entities.filter((e) => e.camera).map((e) => [e.id, e]))
  if (cameras.get(main)?.camera?.renderType === 'overlay')
    throw Error('A câmera principal precisa ser do tipo Base.')
  for (const e of cameras.values()) {
    const stack = e.camera?.cameraStack
    if (!stack?.length) continue
    if (!isBaseCamera(e)) throw Error('A câmera de sobreposição “' + e.name + '” não pode ter uma pilha.')
    if (stack.length > 8 || new Set(stack).size !== stack.length)
      throw Error('Use até oito câmeras distintas na pilha de “' + e.name + '”.')
    for (const id of stack)
      if (cameras.get(id)?.camera?.renderType !== 'overlay')
        throw Error('A pilha de “' + e.name + '” aceita apenas câmeras de sobreposição da mesma cena.')
  }
}
export function validate(source: unknown): Project {
  const result = projectSchema.safeParse(source)
  if (!result.success) {
    const issue = result.error.issues[0]
    throw Error(
      'Projeto inválido em ' +
        (issue.path.join('.') || 'raiz') +
        '. Verifique o formato e a versão do arquivo.',
    )
  }
  const p = result.data
  checkTable(p.translations)
  checkInputActions(p.inputActions)
  function unique(arr: { id: string }[]) {
    const list = new Set(arr.map((e) => e.id))
    if (list.size !== arr.length) throw Error('Identificadores duplicados.')
    return list
  }
  if (!unique(p.scenes).has(p.start)) throw Error('Cena inicial ausente.')
  const byScene = new Map(p.scenes.map((s) => [s.id, s]))
  for (const base of p.scenes) {
    if (!base.additive?.length) continue
    const seen = new Set([base.id])
    let count = base.entities.length
    let volumeCount = base.volumes?.length ?? 0
    let lua = base.entities.filter((e) => e.script && e.active).length
    for (const item of base.additive) {
      const part = byScene.get(item.scene)
      if (!part || seen.has(part.id) || part.mode !== base.mode)
        throw Error(
          'Composição de cenas inválida em ' +
            base.name +
            '. Verifique o modo, a origem e os vínculos repetidos.',
        )
      seen.add(part.id)
      count += part.entities.length
      volumeCount += part.volumes?.length ?? 0
      lua += part.entities.filter((e) => e.script && e.active).length
    }
    if (volumeCount > 16) throw Error('A composição de ' + base.name + ' ultrapassa 16 volumes.')
    if (count > 8192 || lua > 128)
      throw Error('A composição de ' + base.name + ' ultrapassa 8.192 objetos ou 128 scripts Lua.')
  }
  unique(p.assets)
  unique(p.prefabs)
  unique(p.scripts)
  if (p.editorTools) {
    unique(p.editorTools)
    if (new Set(p.editorTools.map((s) => s.name.toLowerCase())).size !== p.editorTools.length)
      throw Error('Nomes duplicados nas ferramentas de editor.')
  }
  unique(p.materials)
  resolveMaterials(p)
  if (new Set(p.scripts.map((a) => a.name.toLowerCase())).size !== p.scripts.length)
    throw Error('Nomes de arquivos C# duplicados.')
  for (const s of [...p.scenes, ...p.prefabs]) {
    const ids = unique(s.entities)
    checkCameraStacks(s.entities, 'camera' in s && typeof s.camera === 'string' ? s.camera : undefined)
    const parents = new Map(s.entities.map((e) => [e.id, e.parent]))
    for (const e of s.entities) {
      if (e.components) unique(e.components)
      if (e.parent && !ids.has(e.parent)) throw Error('Pai ausente em ' + e.name)
      let d = 0
      for (let k = e.parent; k; k = parents.get(k) ?? '')
        if (++d > 64 || k === e.id) throw Error('Hierarquia circular ou profunda em ' + e.name)
      if (e.tiles && Object.keys(e.tiles.data).length > 32768) throw Error('Mapa muito grande em ' + e.name)
    }
  }
  return p
}
export function problems(p: Project) {
  const errors = materialErrors(p)
  for (const s of p.scenes) {
    for (const v of s.volumes ?? [])
      if (v.owner && !s.entities.some((e) => e.id === v.owner))
        errors.push(s.name + ' · Objeto do volume ausente em ' + v.name)
  }
  for (const s of [...p.scenes, ...p.prefabs]) {
    try {
      checkCameraStacks(s.entities, 'camera' in s && typeof s.camera === 'string' ? s.camera : undefined)
    } catch (error) {
      errors.push(s.name + ' · ' + (error instanceof Error ? error.message : String(error)))
    }
    const base =
      'camera' in s && typeof s.camera === 'string'
        ? activeBaseCamera({ entities: s.entities, camera: s.camera })
        : undefined
    if ('camera' in s && typeof s.camera === 'string') {
      if (!base) errors.push(s.name + ' precisa de uma câmera ativa.')
      if ('skyImage' in s && s.skyImage && !p.assets.some(a => a.id === s.skyImage && a.kind === 'image'))
        errors.push(s.name + ' precisa de uma imagem válida para o panorama do Skybox.')
      if (s.entities.filter((e) => e.script && e.active).length > 128)
        errors.push(s.name + ' ultrapassa o limite de 128 scripts simultâneos.')
    }
    for (const e of s.entities) {
      const fail = (why: string) => errors.push(s.name + ' / ' + e.name + ' — ' + why)
      for (const c of e.components ?? [])
        if (!p.scripts.some((f) => f.id === c.script)) fail('Componente C# sem o arquivo correspondente')
      if (e.behavior && behaviors.get(e.behavior.id)?.api !== API_VERSION)
        fail('Extensão indisponível — ' + e.behavior.id)
      if ('mode' in s && s.mode === '2D' && ['walk', 'fly', 'first'].includes(e.controller?.mode ?? ''))
        fail('Use um controle 2D nesta cena')
      if ('mode' in s && s.mode === '3D' && ['top', 'platform'].includes(e.controller?.mode ?? ''))
        fail('Use um controle 3D nesta cena')
      if (e.controller?.mode === 'first' && 'camera' in s && base?.parent)
        fail('A câmera em primeira pessoa precisa estar na raiz')
      for (const [asset, kind] of [
        [e.mesh?.asset, e.mesh?.shape === 'model' ? 'model' : 'image'],
        [e.mesh?.normalMap, 'image'],
        [e.mesh?.metalRoughMap, 'image'],
        [e.mesh?.occlusionMap, 'image'],
        [e.mesh?.emissionMap, 'image'],
        [e.sound?.asset, 'audio'],
        [e.ui?.asset, 'image'],
      ] as const) {
        if (!asset) continue
        const resource = p.assets.find((a) => a.id === asset)
        if (!resource) fail('Recurso ausente')
        else if (resource.kind !== kind) fail('Tipo de recurso incompatível — ' + resource.name)
      }
      if (e.mesh?.shape === 'model' && !e.mesh.asset) fail('Escolha um modelo GLB')
      if (e.parent && (e.collider || e.controller || e.agent || e.tiles?.solid))
        fail('Corpos físicos precisam estar na raiz')
      if (e.collider?.triangleMesh && (('mode' in s && s.mode !== '3D') || e.collider.type !== 'static' || e.terrain?.solid))
        fail('A malha de colisão requer um corpo estático 3D sem terreno sólido')
      const joint = e.collider?.joint
      if (joint?.kind === 'hinge') {
        if (joint.limits && (joint.minAngle ?? -90) > (joint.maxAngle ?? 90))
          fail('O limite mínimo da dobradiça precisa ser menor ou igual ao máximo')
        if ((!('mode' in s) || s.mode === '3D') && joint.axis && Math.hypot(...joint.axis) < 1e-8)
          fail('Escolha um eixo não nulo para a dobradiça')
      }
      const connected = joint?.target
      if (connected && (connected === e.id || !s.entities.find((o) => o.id === connected)?.collider))
        fail('A junta precisa de outro corpo físico ou de uma âncora no mundo')
      if (e.tiles?.solid && e.rotation.some((v) => v % 360 !== 0))
        fail('Mapas sólidos precisam estar sem rotação')
      for (const k of [e.camera?.follow, e.camera?.volumeAnchor, e.agent?.target])
        if (k && !s.entities.some((o) => o.id === k)) fail('Alvo ausente')
      for (const r of [...(e.rules ?? []), ...logicActions(e)]) {
        if (r.action === 'scene' && !p.scenes.some((sc) => sc.id === r.target))
          fail('Escolha uma cena de destino')
        else if (r.action === 'spawn' && !p.prefabs.some((f) => f.id === r.target)) fail('Escolha um prefab')
        else if (
          !['scene', 'spawn'].includes(r.action) &&
          r.target &&
          r.target !== '$player' &&
          !s.entities.some((o) => o.id === r.target)
        )
          fail('Alvo da regra ausente')
      }
    }
  }
  return errors
}
