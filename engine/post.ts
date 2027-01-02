// SPDX-License-Identifier: MIT
import * as T from 'three'
import type { Entity, Material, Volume } from './model'
import { webGraph, type MaterialGraph } from './graph'
import { pixelHlsl } from './hlsl'
import source from '../shaders/d3d12/Scene.hlsl'

// Os mesmos cálculos HLSL atendem aos dois alvos. Só as funções de amostragem
// e os pontos de entrada mudam na saída HTML.
function snippet(name: string) {
  const text = source.split('// SOMNIUM_' + name + '_BEGIN')[1]?.split('// SOMNIUM_' + name + '_END')[0]
  if (!text) throw Error('Trecho de shader ausente ' + name)
  return pixelHlsl(text)
}
export function skyMesh() {
  const sky = new T.Mesh(
    new T.PlaneGeometry(2, 2),
    new T.ShaderMaterial({
      uniforms: {
        ortho: { value: false }, skybox: { value: false },
        toSun: { value: new T.Vector3(0, 1, 0) }, sunLight: { value: new T.Vector4(0, 0, 0, 0) },
        skyParams: { value: new T.Vector4() }, tintSky: { value: new T.Color() },
        skyMap: { value: null as T.Texture | null }, imageSky: { value: false }, turnSky: { value: 0 },
      },
      depthTest: false,
      depthWrite: false,
      toneMapped: false,
      vertexShader: `
      varying vec3 vSky;
      uniform bool ortho, skybox;
      void main(){
        vec2 xy=position.xy/vec2(projectionMatrix[0][0],projectionMatrix[1][1]);
        if(ortho) xy=skybox?xy*(0.577350269*projectionMatrix[1][1]):vec2(0.0);
        vSky=(vec4(xy,-1.0,0.0)*viewMatrix).xyz;
        gl_Position=vec4(position.xy,1.0,1.0);
      }`,
      fragmentShader: `
      varying vec3 vSky;
      #ifndef saturate
      #define saturate(a) clamp(a,0.0,1.0)
      #endif
      uniform bool skybox, imageSky;
      uniform vec3 toSun, tintSky;
      uniform vec4 sunLight, skyParams;
      uniform sampler2D skyMap;
      uniform float turnSky;
      ${snippet('SKY')}
      void main(){
        vec3 ray=normalize(vSky);
        vec3 value;
        if(skybox){
          vec3 pan=vec3(0.0);
          if(imageSky){
            vec2 uv=skyCoordinates(ray,turnSky);
            pan=textureLod(skyMap,vec2(uv.x,1.0-uv.y),0.0).rgb;
          }
          value=skyboxColor(ray,toSun,sunLight,skyParams,tintSky,pan,imageSky);
        }else value=lagoonColor(ray);
        gl_FragColor=vec4(value,1.0);
        #include <colorspace_fragment>
      }`,
    }),
  )
  sky.frustumCulled = false
  sky.renderOrder = -100000
  return sky
}
type VolumeOwner = { world: T.Matrix4; layer: number; active: boolean }
const toQuaternion = ([x, y, z]: number[] = [0, 0, 0]) => {
  const r = Math.PI / 180
  return new T.Quaternion().setFromEuler(new T.Euler(x * r, y * r, z * r, 'YXZ'))
}
// A transformação do dono é comum a todas as formas do volume.
function volumeDistance(p: Volume, eye: T.Vector3, owner?: VolumeOwner) {
  const ratio = new T.Vector3(1, 1, 1)
  let radiusScale = 1
  let transform:
    | {
        origin: T.Vector3
        inverse: T.Quaternion
        pose: T.Quaternion
        translation: T.Vector3
        turn: T.Quaternion
      }
    | undefined
  if (owner) {
    const pose = new T.Quaternion(),
      translation = new T.Vector3(),
      scale = new T.Vector3()
    owner.world.decompose(translation, pose, scale)
    if (!Number.isFinite(pose.lengthSq())) return Infinity
    const authored = new T.Vector3(...(p.ownerScale ?? [1, 1, 1]))
    for (const k of ['x', 'y', 'z'] as const) {
      authored[k] = Math.max(Math.abs(authored[k]), 1e-6)
      scale[k] = Math.abs(scale[k])
    }
    ratio.copy(scale).divide(authored)
    const inverse = toQuaternion(p.ownerRotation).invert()
    transform = {
      origin: new T.Vector3(...(p.ownerOrigin ?? [0, 0, 0])),
      inverse,
      pose,
      translation,
      turn: new T.Quaternion().multiplyQuaternions(pose, inverse),
    }
    radiusScale = Math.max(scale.x, scale.y, scale.z) / Math.max(authored.x, authored.y, authored.z)
  }
  const delta = new T.Vector3()
  function distance(shape: NonNullable<Volume['additionalShapes']>[number]) {
    delta.fromArray(shape.center)
    if (transform) {
      const { origin, inverse, pose, translation } = transform
      delta.sub(origin).applyQuaternion(inverse).multiply(ratio).applyQuaternion(pose).add(translation)
    }
    delta.sub(eye)
    if (!shape.boxSize) return delta.length() - (shape.radius ?? 0) * radiusScale
    const box = toQuaternion(shape.boxRotation)
    if (transform) box.premultiply(transform.turn)
    delta.applyQuaternion(box.invert())
    return Math.hypot(
      Math.max(0, Math.abs(delta.x) - shape.boxSize[0] * ratio.x * 0.5),
      Math.max(0, Math.abs(delta.y) - shape.boxSize[1] * ratio.y * 0.5),
      Math.max(0, Math.abs(delta.z) - shape.boxSize[2] * ratio.z * 0.5),
    )
  }
  let d = distance(p)
  if (p.additionalShapes) {
    for (const shape of p.additionalShapes) {
      if (d <= 0) break
      d = Math.min(d, distance(shape))
    }
  }
  return d
}
export function blendVolumes(
  volumes: Volume[],
  eye: T.Vector3,
  mask = 65535,
  find?: (id: string) => VolumeOwner | undefined,
  fxaa = false,
  force = false,
) {
  const grade = new T.Vector4(0, 0, 0, 0),
    lens = new T.Vector4(0, 0, 0, 0)
  const film = new T.Vector4(1, 1, 1, 0),
    glare = new T.Vector4(0, 1, 1, 0)
  const next = new T.Vector4()
  const edgeColor = new T.Vector4(0, 0, 0, 0.44)
  const balance = new T.Vector4(0, 0, 0, 0)
  const mixRed = new T.Vector4(1, 0, 0, 0)
  const mixGreen = new T.Vector4(0, 1, 0, 0)
  const mixBlue = new T.Vector4(0, 0, 1, 0)
  const splitShadows = new T.Vector4(0, 0, 0, 0)
  const splitHighlights = new T.Vector4(0, 0, 0, 0)
  const radial = new T.Vector4(0.5, 0.5, 1, 1)
  const bloomTint = new T.Vector4(1, 1, 1, 1)
  const grainSettings = new T.Vector4(0, 0, 0, 0)
  const neutral = new T.Vector4(1, 1, 1, 0)
  const liftGrade = neutral.clone(),
    gammaGrade = neutral.clone(),
    gainGrade = neutral.clone()
  function tone(hex = '#808080', w = 0) {
    const shift = (c: number) => (c - 128) / (c > 128 ? 127 : 128)
    const rgb = parseInt(hex.slice(1), 16)
    return next.set(shift(rgb >> 16), shift((rgb >> 8) & 255), shift(rgb & 255), w)
  }
  for (const p of volumes) {
    if (!p.enabled || p.weight <= 0 || p.overrides?.length === 0 || mask === 0) continue
    const owner = p.owner && find ? find(p.owner) : undefined
    if (p.owner && find && !owner?.active) continue
    if (!(mask & (1 << (owner?.layer ?? p.layer ?? 0)))) continue
    let t = p.weight
    if (p.local) {
      const d = volumeDistance(p, eye, owner)
      if (d > 0) {
        if (d >= p.falloff) continue
        const f = d / p.falloff
        t *= 1 - f * f * (p.quadraticFalloff ? 1 : 3 - 2 * f)
      }
    }
    type Channel = NonNullable<Volume['overrides']>[number]
    const use = (key: Channel) => !p.overrides || p.overrides.includes(key)
    const value = (
      key: Exclude<Channel, 'tint' | 'vignetteColor' | 'splitShadows' | 'splitHighlights' | 'bloomTint'>,
      current: number,
      fallback = 0,
    ) => (use(key) ? (p[key] ?? fallback) : current)
    grade.lerp(
      next.set(
        value('exposure', grade.x),
        value('contrast', grade.y),
        value('saturation', grade.z),
        value('temperature', grade.w),
      ),
      t,
    )
    lens.lerp(
      next.set(
        value('vignette', lens.x),
        value('distortion', lens.y),
        value('fringe', lens.z),
        value('grain', lens.w),
      ),
      t,
    )
    // As texturas WebGL começam na parte de baixo. O documento mede Y a partir do topo.
    radial.lerp(
      next.set(
        value('lensX', radial.x, 0.5),
        use('lensY') ? 1 - (p.lensY ?? 0.5) : radial.y,
        value('lensAxisX', radial.z, 1),
        value('lensAxisY', radial.w, 1),
      ),
      t,
    )
    const glow = use('bloomTint')
      ? new T.Color(p.bloomTint ?? '#ffffff')
      : new T.Color(bloomTint.x, bloomTint.y, bloomTint.z)
    bloomTint.lerp(next.set(glow.r, glow.g, glow.b, value('lensScale', bloomTint.w, 1)), t)
    grainSettings.x += t * (value('grainResponse', grainSettings.x) - grainSettings.x)
    // Um perfil anterior às rodas de cor não apaga os canais das camadas inferiores.
    liftGrade.lerp(
      next.set(
        value('liftR', liftGrade.x, liftGrade.x),
        value('liftG', liftGrade.y, liftGrade.y),
        value('liftB', liftGrade.z, liftGrade.z),
        value('liftW', liftGrade.w, liftGrade.w),
      ),
      t,
    )
    gammaGrade.lerp(
      next.set(
        value('gammaR', gammaGrade.x, gammaGrade.x),
        value('gammaG', gammaGrade.y, gammaGrade.y),
        value('gammaB', gammaGrade.z, gammaGrade.z),
        value('gammaW', gammaGrade.w, gammaGrade.w),
      ),
      t,
    )
    gainGrade.lerp(
      next.set(
        value('gainR', gainGrade.x, gainGrade.x),
        value('gainG', gainGrade.y, gainGrade.y),
        value('gainB', gainGrade.z, gainGrade.z),
        value('gainW', gainGrade.w, gainGrade.w),
      ),
      t,
    )
    const color = use('tint') ? new T.Color(p.tint) : new T.Color(film.x, film.y, film.z)
    film.lerp(next.set(color.r, color.g, color.b, value('filmic', film.w)), t)
    glare.lerp(next.set(value('bloom', glare.x), value('threshold', glare.y), value('spread', glare.z), 1), t)
    const edge = use('vignetteColor')
      ? new T.Color(p.vignetteColor ?? '#000000')
      : new T.Color(edgeColor.x, edgeColor.y, edgeColor.z)
    const softness = use('vignetteSmoothness') ? (p.vignetteSmoothness ?? 0.44) : edgeColor.w
    edgeColor.lerp(next.set(edge.r, edge.g, edge.b, Math.max(0.01, softness)), t)
    // WebGL recebe as coordenadas de tela de baixo para cima.
    const dx = use('vignetteX') ? (p.vignetteX ?? 0.5) - 0.5 : balance.z
    const dy = use('vignetteY') ? 0.5 - (p.vignetteY ?? 0.5) : balance.w
    balance.lerp(next.set(value('whiteTint', balance.x), value('hue', balance.y), dx, dy), t)
    mixRed.lerp(
      next.set(value('mixRR', mixRed.x, 1), value('mixRG', mixRed.y), value('mixRB', mixRed.z), 0),
      t,
    )
    mixGreen.lerp(
      next.set(value('mixGR', mixGreen.x), value('mixGG', mixGreen.y, 1), value('mixGB', mixGreen.z), 0),
      t,
    )
    mixBlue.lerp(
      next.set(value('mixBR', mixBlue.x), value('mixBG', mixBlue.y), value('mixBB', mixBlue.z, 1), 0),
      t,
    )
    const bias = value('splitBalance', splitShadows.w)
    if (use('splitShadows')) splitShadows.lerp(tone(p.splitShadows, bias), t)
    else splitShadows.w += (bias - splitShadows.w) * t
    if (use('splitHighlights')) splitHighlights.lerp(tone(p.splitHighlights), t)
    glare.w = 1
  }
  if (!liftGrade.equals(neutral) || !gammaGrade.equals(neutral) || !gainGrade.equals(neutral))
    grainSettings.y = 1
  if (fxaa) glare.w = 2
  if (!glare.w && !force) return null
  if (
    mixRed.x !== 1 ||
    mixGreen.y !== 1 ||
    mixBlue.z !== 1 ||
    mixRed.y ||
    mixRed.z ||
    mixGreen.x ||
    mixGreen.z ||
    mixBlue.x ||
    mixBlue.y
  )
    mixRed.w = 1
  if (splitShadows.x || splitShadows.y || splitShadows.z || splitHighlights.lengthSq()) splitHighlights.w = 1
  return {
    grade,
    lens,
    film,
    glare,
    edgeColor,
    balance,
    mixRed,
    mixGreen,
    mixBlue,
    splitShadows,
    splitHighlights,
    radial,
    bloomTint,
    grainSettings,
    liftGrade,
    gammaGrade,
    gainGrade,
  }
}

type ScreenProgram = { code: string; strengths: T.Vector4 }
type ScreenExpression = MaterialGraph & { source: string }
const expressions = new WeakMap<MaterialGraph, ScreenExpression>()
// O editor pode trocar conexões e valores no mesmo objeto. Mover um nó não altera o shader.
function matchesGraph(previous: ScreenExpression, graph: MaterialGraph) {
  if (previous.output !== graph.output || previous.nodes.length !== graph.nodes.length) return false
  return graph.nodes.every((node, i) => {
    const old = previous.nodes[i]
    return (
      node.id === old.id &&
      node.op === old.op &&
      node.a === old.a &&
      node.b === old.b &&
      node.value === old.value &&
      node.color === old.color
    )
  })
}
export function screenProgram(lens: Entity['camera'], library?: Material[]): ScreenProgram | undefined {
  if (!lens?.screenPasses?.length || lens.postProcessing === false || !library) return
  const strengths = new T.Vector4(0, 0, 0, 0)
  let code = ''
  for (const [i, pass] of lens.screenPasses.entries()) {
    if (i >= 4) break
    if (pass.enabled === false || pass.intensity === 0) continue
    const graph = library.find((m) => m.id === pass.material)?.graph
    if (!graph) continue
    let expression = expressions.get(graph)
    if (!expression || !matchesGraph(expression, graph)) {
      expression = {
        output: graph.output,
        nodes: graph.nodes.map((n) => ({ ...n })),
        source: webGraph(graph),
      }
      expressions.set(graph, expression)
    }
    const source = expression.source
    strengths.setComponent(i, T.MathUtils.clamp(pass.intensity ?? 1, 0, 1))
    code += `{
      vec4 diffuseColor = gl_FragColor;
      vec2 sgUV = vec2(vScreen.x, 1.0-vScreen.y);
      vec3 sgPosition = vec3(sgUV*2.0-1.0,0.0);
      vec3 sgNormal = vec3(0.0,0.0,1.0);
      float sgTime = timeSeconds;
      ${source}
      gl_FragColor.rgb = mix(gl_FragColor.rgb,diffuseColor.rgb,screenStrength.${'xyzw'[i]});
    }\n`
  }
  return code ? { code, strengths } : undefined
}

// Use a grade LDR somente na câmera que informa a resolução e o perfil.
// O alvo de renderização pode ser HDR mesmo com uma grade de saída LDR.
const resolveGrade = /* glsl */ `
  vec3 floorToHalf(vec3 x) {
    // Em [0,1], mantenha os dez bits altos da fração. Abaixo de 2^-14
    // o espaçamento do formato de 16 bits fica constante em 2^-24.
    vec3 normal = uintBitsToFloat(floatBitsToUint(x) & uvec3(0xffffe000u));
    vec3 sub = floor(x * 16777216.0) / 16777216.0;
    return mix(sub, normal, greaterThanEqual(x, vec3(1.0 / 16384.0)));
  }
  vec3 ldrNode(vec3 coord) {
    return min(vec3(253.0), roundEven(floorToHalf(coord / 31.0) * 255.0)) / 255.0;
  }
  vec3 finishColor(vec2 uv) {
    if (glare.w <= 0.0) return sceneSample(uv);
    if (grainSettings.w == 32.0 && glare.w == 1.0 && glare.x == 0.0 &&
        all(equal(grade.yzw, vec3(0.0))) && all(equal(lens, vec4(0.0))) &&
        all(equal(film, vec4(1.0, 1.0, 1.0, 0.0))) && all(equal(balance.xy, vec2(0.0))) &&
        mixRed.w == 0.0 && splitHighlights.w == 0.0 && grainSettings.y == 0.0) {
      vec3 samplePoint = clamp(sceneSample(uv) * exp2(grade.x), 0.0, 1.0) * 31.0;
      vec3 low = min(vec3(30.0), floor(samplePoint));
      vec3 blend = samplePoint - low;
      blend.xy = roundEven(blend.xy * 256.0) / 256.0;
      return floorToHalf(mix(ldrNode(low), ldrNode(low + 1.0), blend));
    }
    return compositeColor(uv, timeSeconds);
  }
`

export class ColorPass {
  private scene = new T.Scene()
  private camera = new T.Camera()
  private target: T.WebGLRenderTarget
  private blendSamples?: number
  private blur: T.WebGLRenderTarget[]
  private texel = new T.Vector4()
  private uniforms = {
    sceneMap: { value: null as T.Texture | null },
    glowMap: { value: null as T.Texture | null },
    grade: { value: new T.Vector4() },
    film: { value: new T.Vector4() },
    glare: { value: new T.Vector4() },
    lens: { value: new T.Vector4() },
    edgeColor: { value: new T.Vector4() },
    balance: { value: new T.Vector4() },
    mixRed: { value: new T.Vector4() },
    mixGreen: { value: new T.Vector4() },
    mixBlue: { value: new T.Vector4() },
    splitShadows: { value: new T.Vector4() },
    splitHighlights: { value: new T.Vector4() },
    radial: { value: new T.Vector4() },
    bloomTint: { value: new T.Vector4() },
    grainSettings: { value: new T.Vector4() },
    liftGrade: { value: new T.Vector4(1, 1, 1, 0) },
    gammaGrade: { value: new T.Vector4(1, 1, 1, 0) },
    gainGrade: { value: new T.Vector4(1, 1, 1, 0) },
    screenTexel: { value: this.texel },
    timeSeconds: { value: 0 },
    screenStrength: { value: new T.Vector4() },
  }
  private mesh: T.Mesh<T.PlaneGeometry, T.ShaderMaterial>
  private materials: T.ShaderMaterial[]
  private readonly composite: string
  private variant = ''
  constructor(private renderer: T.WebGLRenderer) {
    const type = renderer.extensions.has('EXT_color_buffer_float') ? T.HalfFloatType : T.UnsignedByteType
    this.target = new T.WebGLRenderTarget(1, 1, { type, depthBuffer: true })
    this.blur = [0, 1].map(() => new T.WebGLRenderTarget(1, 1, { type, depthBuffer: false }))
    this.materials = [
      'extractGlow(vScreen)',
      'blurGlow(vScreen,vec2(screenTexel.z,0.0))',
      'blurGlow(vScreen,vec2(0.0,screenTexel.w))',
      'finishColor(vScreen)',
    ].map(
      (expression, i) =>
        new T.ShaderMaterial({
          uniforms: this.uniforms,
          depthTest: false,
          depthWrite: false,
          toneMapped: false,
          vertexShader: `varying vec2 vScreen;
      void main(){ vScreen=uv;gl_Position=vec4(position.xy,0.0,1.0); }`,
          fragmentShader: `
        varying vec2 vScreen;
        uniform sampler2D sceneMap,glowMap;
        uniform vec4 grade,lens,film,glare,edgeColor,balance,screenTexel;
        uniform vec4 mixRed,mixGreen,mixBlue,splitShadows,splitHighlights;
        uniform vec4 radial,bloomTint,grainSettings;
        uniform vec4 liftGrade,gammaGrade,gainGrade;
        uniform float timeSeconds;
        uniform vec4 screenStrength;
        vec3 sceneSample(vec2 p){return texture2D(sceneMap,p).rgb;}
        vec3 glowSample(vec2 p){return texture2D(glowMap,p).rgb;}
        ${snippet('GRADE')}
        ${i === 3 ? resolveGrade : ''}
        void main(){
          gl_FragColor=vec4(${expression},1.0);
          ${i === 3 ? '/*SOMNIUM_FULLSCREEN*/\n#include <colorspace_fragment>' : ''}
        }`,
        }),
    )
    this.composite = this.materials[3].fragmentShader
    this.mesh = new T.Mesh(new T.PlaneGeometry(2, 2), this.materials[0])
    this.mesh.frustumCulled = false
    this.scene.add(this.mesh)
  }
  // Quando a mistura sai do canvas, preserve MSAA onde tanto o HDR quanto
  // a profundidade aceitam a mesma contagem de amostras.
  private supportedSamples() {
    const gl = this.renderer.getContext() as WebGL2RenderingContext
    if (!gl.getContextAttributes()?.antialias) return 0
    const samples = (format: number) =>
      gl.getInternalformatParameter(gl.RENDERBUFFER, format, gl.SAMPLES) as Int32Array | null
    const rgb = samples(gl.RGBA16F)
    const depth = samples(gl.DEPTH_COMPONENT24)
    for (const n of [4, 2]) if (rgb?.includes(n) && depth?.includes(n)) return n
    return 0
  }
  render(
    compose: () => void,
    grade: NonNullable<ReturnType<typeof blendVolumes>>,
    time: number,
    program?: ScreenProgram,
    antialiasBlend = false,
  ) {
    const code = program?.code ?? ''
    if (this.variant !== code) {
      const material = this.materials[3]
      material.dispose()
      material.fragmentShader = this.composite.replace('/*SOMNIUM_FULLSCREEN*/', () => code)
      material.needsUpdate = true
      this.variant = code
    }
    if (program) this.uniforms.screenStrength.value.copy(program.strengths)
    const r = this.renderer,
      destination = r.getRenderTarget()
    const samples = antialiasBlend ? (this.blendSamples ??= this.supportedSamples()) : 0
    if (this.target.samples !== samples) {
      this.target.dispose()
      this.target.samples = samples
    }
    const { width: w, height: h } = r.domElement
    const bx = Math.max(1, Math.ceil(w / 4)),
      by = Math.max(1, Math.ceil(h / 4))
    this.target.setSize(w, h)
    this.texel.set(1 / w, 1 / h, 1 / bx, 1 / by)
    for (const key of [
      'grade',
      'lens',
      'film',
      'glare',
      'edgeColor',
      'balance',
      'mixRed',
      'mixGreen',
      'mixBlue',
      'splitShadows',
      'splitHighlights',
      'radial',
      'bloomTint',
      'grainSettings',
      'liftGrade',
      'gammaGrade',
      'gainGrade',
    ] as const)
      this.uniforms[key].value.copy(grade[key])
    this.uniforms.timeSeconds.value = time
    this.uniforms.glowMap.value = null
    const pass = (index: number, input: T.WebGLRenderTarget, target: T.WebGLRenderTarget | null) => {
      this.uniforms.sceneMap.value = input.texture
      this.mesh.material = this.materials[index]
      r.setRenderTarget(target)
      r.render(this.scene, this.camera)
    }
    try {
      r.setRenderTarget(this.target)
      compose()
      if (grade.glare.x > 0) {
        this.blur.forEach((t) => t.setSize(bx, by))
        pass(0, this.target, this.blur[0])
        pass(1, this.blur[0], this.blur[1])
        pass(2, this.blur[1], this.blur[0])
        this.uniforms.glowMap.value = this.blur[0].texture
      }
      pass(3, this.target, destination)
    } finally {
      r.setRenderTarget(destination)
    }
  }
  dispose() {
    this.target.dispose()
    this.blur.forEach((t) => t.dispose())
    this.materials.forEach((m) => m.dispose())
    this.mesh.geometry.dispose()
  }
}
