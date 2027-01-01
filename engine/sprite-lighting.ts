// SPDX-License-Identifier: MIT
import { Color, Vector3 } from 'three'
import type { Material, Object3D } from 'three'
import type { Entity } from './model'

const maximum = 8
const position = new Vector3(), axis = new Vector3()
const halfAngle = Math.PI / 360
type Light = NonNullable<Entity['light']>

export class SpriteBand {
  readonly global = new Color(0)
  count = 0
  readonly radii = new Float32Array(4 * maximum)
  readonly cones = new Float32Array(4 * maximum)
  readonly colors = new Float32Array(4 * maximum)

  clear() {
    this.global.setRGB(0, 0, 0)
    this.count = 0
  }
  addLocal(lamp: Light, node: Object3D, energy: Color) {
    if (this.count >= maximum || !(lamp.range > 0) || (lamp.outerAngle2D ?? 360) <= 0 ||
        !(energy.r || energy.g || energy.b)) return
    const i = this.count++ * 4
    node.getWorldPosition(position)
    axis.set(0, 1, 0)
    for (let o: Object3D | null = node; o; o = o.parent) axis.applyQuaternion(o.quaternion)
    const length = Math.hypot(axis.x, axis.y)
    const outer = lamp.outerAngle2D ?? 360
    this.radii[i] = position.x
    this.radii[i + 1] = position.y
    this.radii[i + 2] = Math.min(lamp.range, lamp.innerRadius ?? 0)
    this.radii[i + 3] = lamp.range
    this.cones[i] = length > 1e-5 ? axis.x / length : 0
    this.cones[i + 1] = length > 1e-5 ? axis.y / length : 1
    this.cones[i + 2] = Math.min(lamp.innerAngle2D ?? 360, outer) * halfAngle
    this.cones[i + 3] = outer * halfAngle
    energy.toArray(this.colors, i)
    this.colors[i + 3] = 2 ** (1 - 2 * (lamp.falloff2D ?? 0.5))
  }
}

const varying = 'varying vec2 snWorldXY;\n'
const lighting = `
uniform int snLocalCount;
uniform vec3 snAmbient2D;
uniform vec4 snRadii[${maximum}], snCones[${maximum}], snEnergy[${maximum}];
vec3 snLight2D(vec2 pos) {
  vec3 total = snAmbient2D;
  for (int i=0; i<${maximum}; i++) {
    if (i>=snLocalCount) break;
    vec4 r=snRadii[i], cone=snCones[i], energy=snEnergy[i];
    vec2 delta=pos-r.xy;
    float d2=dot(delta,delta);
    if (d2>=r.w*r.w) continue;
    float weight=1.0;
    if (d2>r.z*r.z) weight=pow(clamp((r.w-sqrt(d2))/(r.w-r.z),0.0,1.0),energy.w);
    if (cone.w<3.14159265 && d2>0.0) {
      float angle=atan(abs(cone.x*delta.y-cone.y*delta.x), dot(cone.xy,delta));
      if (angle>cone.w) continue;
      if (angle>cone.z) weight*=clamp((cone.w-angle)/(cone.w-cone.z),0.0,1.0);
    }
    total+=weight*energy.rgb;
  }
  return total;
}
`

// Só os materiais que já usaram luz local recebem esta variante. A troca de
// camada muda os dados dos uniformes sem recompilar ou compartilhar a cor.
export function spriteProgram(material: Material) {
  const count = { value: 0 }, ambient = { value: new Color(0) }
  const empty = new Float32Array(4 * maximum)
  const radii = { value: empty }, cones = { value: empty }, colors = { value: empty }
  const key = material.customProgramCacheKey()
  const compile = material.onBeforeCompile
  material.customProgramCacheKey = () => 'somnium-spot2d:' + key
  material.onBeforeCompile = function (shader, renderer) {
    compile.call(this, shader, renderer)
    Object.assign(shader.uniforms, {
      snLocalCount: count, snAmbient2D: ambient, snRadii: radii, snCones: cones, snEnergy: colors,
    })
    shader.vertexShader = varying + shader.vertexShader.replace('#include <begin_vertex>',
      '#include <begin_vertex>\nsnWorldXY=(modelMatrix*vec4(position,1.0)).xy;')
    shader.fragmentShader = varying + lighting + shader.fragmentShader.replace('#include <alphatest_fragment>',
      '#include <alphatest_fragment>\nif(snLocalCount>0) diffuseColor.rgb*=snLight2D(snWorldXY);')
  }
  material.needsUpdate = true
  return (band?: SpriteBand, base?: Color) => {
    count.value = band?.count ?? 0
    if (!band || !base) return
    ambient.value.copy(base)
    radii.value = band.radii
    cones.value = band.cones
    colors.value = band.colors
  }
}
