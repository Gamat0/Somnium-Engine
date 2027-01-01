// SPDX-License-Identifier: MIT
import { attachVolumes, copyVolumes, entity, id, instantiate, isBaseCamera, part, subtree } from './model'
import type { Entity, Project, Scene } from './model'
import type { SceneSet } from './scene-set'
import { environment, layerName, lightSetting } from './render-compat'
import { addVolume, volumeCall } from './volume-api'
import { addHinge } from './hinge-api'

type Enabled = (e: Entity, map: Map<string, Entity>) => boolean
interface Context {
  project: Project
  scene: Scene
  scenes: SceneSet
  map: Map<string, Entity>
  classes: Record<string, string>
  pending: Set<string>
  enabled: Enabled
  changed: (structure: boolean, bindings?: boolean) => void
}

export function scriptBindings(
  batch: Entity[],
  map: Map<string, Entity>,
  classes: Record<string, string>,
  enabled: Enabled,
  source?: Entity[],
) {
  return batch.map((e, index) => ({
    id: e.id,
    original: source?.[index].id,
    active: enabled(e, map),
    components: (e.components ?? []).map((c) => ({ ...c, className: classes[c.script] })),
  }))
}

function addNative(e: Entity, type: string, scene: Scene) {
  switch (type) {
    case 'Volume':
      return addVolume(scene, e)
    case 'MeshRenderer':
    case 'SpriteRenderer':
      if (e.mesh) return false
      e.mesh = part('mesh', { shape: type === 'SpriteRenderer' ? 'sprite' : 'box' })
      break
    case 'AudioSource':
      if (e.sound) return false
      e.sound = part('sound')
      break
    case 'Light':
      if (e.light) return false
      e.light = part('light')
      break
    case 'UniversalAdditionalCameraData':
    case 'HDAdditionalCameraData':
      if (!e.camera || e.camera.pipelineData) return false
      e.camera.pipelineData = type === 'UniversalAdditionalCameraData' ? 'urp' : 'hdrp'
      e.camera.volumeMask ??= 1
      if (e.camera.pipelineData === 'urp') e.camera.postProcessing ??= false
      break
    case 'Camera':
      if (e.camera) return false
      e.camera = part('camera', { projection: scene.mode === '3D' ? 'perspective' : 'orthographic' })
      break
    case 'HingeJoint':
    case 'HingeJoint2D':
      return addHinge(e, type, scene.mode)
    case 'BoxCollider':
    case 'BoxCollider2D':
    case 'CircleCollider2D':
    case 'SphereCollider':
    case 'CapsuleCollider':
    case 'CapsuleCollider2D':
    case 'Rigidbody':
    case 'Rigidbody2D':
      if (e.parent || e.tiles?.solid || e.terrain?.solid || e.collider?.triangleMesh ||
          type.endsWith('2D') !== (scene.mode === '2D')) return false
      if (type.startsWith('Rigidbody')) {
        e.collider ??= part('collider')
        e.collider.type = 'dynamic'
        e.collider.gravity = 1
      } else {
        if (e.collider) return false
        e.collider = type.startsWith('CapsuleCollider')
          ? part('collider', { shape: 'capsule', size: [1, 2, 1] })
          : part('collider', {
              shape: type === 'SphereCollider' || type === 'CircleCollider2D' ? 'sphere' : 'box',
            })
      }
      break
    default:
      return false
  }
  return true
}

export function unityCall(op: string, key: string, text: string, x: number, context: Context): string {
  const { project, scene, scenes, map, classes, pending, enabled, changed } = context
  const obj = map.get(key)
  const visible = (e: Entity) => {
    if (pending.size)
      for (let p: Entity | undefined = e; p; p = map.get(p.parent)) if (pending.has(p.id)) return false
    return x !== 0 || enabled(e, map)
  }
  switch (op) {
    case 'volume':
    case 'setVolume':
      return volumeCall(scene, obj, text, x, op === 'setVolume', changed)
    case 'width':
      return String(project.width)
    case 'height':
      return String(project.height)
    case 'environment':
    case 'setEnvironment': {
      if (key === 'sun') {
        if (op === 'setEnvironment') {
          if (text && map.get(text)?.light?.type !== 'sun') return ''
          if (text !== (scene.sun ?? '')) {
            if (text) scene.sun = text
            else delete scene.sun
            changed(true, false)
          }
          return ''
        }
        let best: Entity | undefined
        for (const e of scene.entities) {
          const l = e.light
          if (l?.type !== 'sun' || l.enabled === false || !visible(e)) continue
          if (e.id === scene.sun) return e.id
          if (!best || l.power > (best.light?.power ?? 0)) best = e
        }
        return best?.id ?? ''
      }
      const prev = environment(scene, key, text, x, false)
      if (op === 'setEnvironment') {
        const ground = scene.ambientGround,
          fog = scene.fog
        const current = environment(scene, key, text, x, true)
        if (current !== prev || ground !== scene.ambientGround || fog !== scene.fog) changed(true, false)
      }
      return prev
    }
    case 'layerName':
      return layerName(project, x)
    case 'layerIndex':
      for (let i = 0; i < 16; ++i) if (layerName(project, i) === text) return String(i)
      return text === 'Default' ? '0' : '-1'
    case 'layer':
      return String(obj?.renderLayer ?? 0)
    case 'setLayer':
      if (obj && x >= 0 && x < 16 && Number.isInteger(x) && x !== (obj.renderLayer ?? 0)) {
        obj.renderLayer = x
        changed(true, false)
      }
      return ''
    case 'light':
    case 'setLight': {
      if (!obj?.light) return ''
      const prev = lightSetting(obj, text, x, false)
      if (op === 'setLight') {
        const aim = obj.light.aimFromRotation,
          penumbra = obj.light.penumbra
        const current = lightSetting(obj, text, x, true)
        if (current !== prev || aim !== obj.light.aimFromRotation || penumbra !== obj.light.penumbra)
          changed(true, false)
      }
      return prev
    }
    case 'cameras':
      return scene.entities
        .filter((e) => e.camera && e.camera.enabled !== false && visible(e))
        .map((e) => e.id)
        .join(',')
    case 'screenCount':
      return String(obj?.camera?.screenPasses?.length ?? 0)
    case 'screenName':
    case 'screenId':
    case 'screenEnabled':
    case 'screenWeight':
    case 'setScreenEnabled':
    case 'setScreenWeight':
    case 'moveScreenPass': {
      const list = obj?.camera?.screenPasses
      if (!list || !/^[0-3]$/.test(text) || pending.has(key)) return ''
      const index = Number(text)
      const pass = list[index]
      if (!pass) return ''
      switch (op) {
        case 'screenName':
          return project.materials.find((m) => m.id === pass.material)?.name ?? ''
        case 'screenId':
          return pass.material
        case 'screenEnabled':
          return pass.enabled === false ? '0' : '1'
        case 'screenWeight':
          return String(pass.intensity ?? 1)
        case 'setScreenEnabled':
          if ((pass.enabled !== false) === !!x) return '1'
          pass.enabled = !!x
          break
        case 'setScreenWeight':
          if (!Number.isFinite(x) || x < 0 || x > 1) return ''
          if ((pass.intensity ?? 1) === x) return '1'
          pass.intensity = x
          break
        case 'moveScreenPass':
          if (!Number.isInteger(x) || !list[x]) return ''
          if (x === index) return '1'
          list.splice(index, 1)
          list.splice(x, 0, pass)
          break
      }
      changed(true, false)
      return '1'
    }
    case 'cameraStack':
      return JSON.stringify(obj?.camera?.cameraStack ?? [])
    case 'setCameraStack': {
      if (!obj?.camera || !isBaseCamera(obj) || pending.has(key) || text.length > 16384) return ''
      let ids: unknown
      try {
        ids = JSON.parse(text)
      } catch {
        return ''
      }
      if (!Array.isArray(ids) || ids.length > 8 || new Set(ids).size !== ids.length) return ''
      for (const id of ids)
        if (typeof id !== 'string' || pending.has(id) || map.get(id)?.camera?.renderType !== 'overlay')
          return ''
      if (ids.length) obj.camera.cameraStack = ids
      else delete obj.camera.cameraStack
      changed(true, false)
      return '1'
    }
    case 'setRenderType': {
      const camera = obj?.camera
      if (!camera || pending.has(key) || (x !== 0 && x !== 1) || (x && scene.camera === key)) return ''
      const type = x ? 'overlay' : 'base'
      if ((camera.renderType ?? 'base') === type) return '1'
      camera.renderType = type
      if (x) delete camera.cameraStack
      else {
        for (const e of scene.entities) {
          const stack = e.camera?.cameraStack
          if (!stack?.includes(key)) continue
          stack.splice(stack.indexOf(key), 1)
          if (!stack.length) delete e.camera!.cameraStack
        }
      }
      changed(true, false)
      return '1'
    }
    case 'pipeline':
      return obj?.camera?.pipelineData ?? ''
    case 'volumeAnchor':
      return obj?.camera?.volumeAnchor ?? ''
    case 'setVolumeAnchor':
      if (
        obj?.camera &&
        (!text || (map.has(text) && !pending.has(text))) &&
        text !== (obj.camera.volumeAnchor ?? '')
      ) {
        obj.camera.volumeAnchor = text
        changed(true, false)
      }
      return ''
    case 'cameraColor':
      return obj?.camera?.backgroundColor ?? scene.background
    case 'setCameraColor':
      if (obj?.camera && /^#[0-9a-f]{6}$/i.test(text) && obj.camera.backgroundColor !== text) {
        obj.camera.backgroundColor = text
        changed(true, false)
      }
      return ''
    case 'lens':
    case 'setLens': {
      const lens = obj?.camera
      if (!lens) return ''
      const read = () => {
        if (text === 'enabled') return +(lens.enabled !== false)
        if (text === 'renderType') return +(lens.renderType === 'overlay')
        if (text === 'clearDepth') return +(lens.clearDepth !== false)
        if (text === 'near') return lens.nearClip ?? 0.01
        if (text === 'far') return Math.max(lens.farClip ?? 5000, (lens.nearClip ?? 0.01) + 0.001)
        if (text === 'volumeMask') return lens.volumeMask ?? 65535
        if (text === 'post') return +(lens.postProcessing !== false)
        if (text === 'fxaa') return +!!lens.fxaa
        if (text === 'shadows') return +(lens.renderShadows !== false)
        if (text === 'size') return lens.size
        if (text === 'fov') return lens.fov
        if (text === 'mask') return lens.cullingMask ?? 65535
        return +(lens.projection === 'orthographic')
      }
      const previous = read()
      if (op === 'setLens') {
        if (text === 'enabled') lens.enabled = !!x
        if (text === 'clearDepth') lens.clearDepth = !!x
        if (text === 'size') lens.size = Math.max(0.1, Math.min(10000, x))
        if (text === 'fov') lens.fov = Math.max(5, Math.min(165, x))
        if (text === 'mask') lens.cullingMask = x & 65535
        if (text === 'near') lens.nearClip = Math.max(0.001, Math.min((lens.farClip ?? 5000) - 0.001, x))
        if (text === 'far') lens.farClip = Math.max(0.01, (lens.nearClip ?? 0.01) + 0.001, Math.min(1e6, x))
        if (text === 'volumeMask') lens.volumeMask = x & 65535
        if (text === 'post') lens.postProcessing = !!x
        if (text === 'fxaa') lens.fxaa = !!x
        if (text === 'shadows') lens.renderShadows = !!x
        if (text === 'ortho') lens.projection = x ? 'orthographic' : 'perspective'
        if (read() !== previous) changed(true, false)
      }
      return String(read())
    }
    case 'objects':
      return scene.entities
        .filter(visible)
        .map((e) => e.id)
        .join(',')
    case 'find': {
      const path = text.split('/').reverse()
      return (
        scene.entities.find((e) => {
          if (e.name !== path[0] || !visible(e)) return false
          let p = e
          for (let i = 1; i < path.length; i++) {
            if (i === path.length - 1 && !path[i]) return !p.parent
            const next = map.get(p.parent)
            if (!next || next.name !== path[i]) return false
            p = next
          }
          return true
        })?.id ?? ''
      )
    }
    case 'camera': {
      const active = (e: Entity) => isBaseCamera(e) && e.camera?.enabled !== false && visible(e)
      return (
        scene.entities.find((e) => e.tag === 'MainCamera' && active(e))?.id ??
        scene.entities.find((e) => e.id === scene.camera && active(e))?.id ??
        ''
      )
    }
    case 'scene':
      return obj ? scenes.origin(obj.id) : ''
    case 'roots':
      return scene.entities
        .filter((e) => !e.parent && !pending.has(e.id) && scenes.origin(e.id) === key)
        .map((e) => e.id)
        .join(',')
    case 'count':
      return String(project.scenes.length)
    case 'at':
      return project.scenes[x]?.id ?? ''
    case 'index':
      return String(project.scenes.findIndex((s) => s.id === key))
    case 'new': {
      if (scenes.capacity <= 0) return ''
      const e = entity(text.slice(0, 256))
      if (!scenes.inherit(key, [e])) return ''
      map.set(e.id, e)
      scene.entities.push(e)
      return e.id
    }
  }
  if (!obj || pending.has(key)) return ''
  switch (op) {
    case 'parent': {
      if (
        text &&
        (!map.has(text) ||
          pending.has(text) ||
          scenes.origin(key) !== scenes.origin(text) ||
          obj.collider ||
          obj.controller ||
          obj.agent ||
          obj.tiles?.solid ||
          (key === scene.camera && scene.entities.some((e) => e.controller?.mode === 'first')))
      )
        return ''
      let depth = 0
      for (let p = map.get(text); p; p = map.get(p.parent)) {
        if (p === obj || pending.has(p.id) || ++depth > 64) return ''
      }
      if (depth)
        for (const child of subtree(scene.entities, key)) {
          let n = depth
          for (let p = child; p !== obj; p = map.get(p.parent)!) if (++n > 64) return ''
        }
      obj.parent = text
      changed(true)
      return '1'
    }
    case 'clone': {
      const source = subtree(scene.entities, key)
      if (source.length > scenes.capacity || source.some((e) => pending.has(e.id))) return ''
      const scripts = (items: Entity[]) => items.filter((e) => e.script && e.active).length
      if (scripts(source) + scripts(scene.entities) > 128) return ''
      const batch = instantiate(source)
      const volumes = copyVolumes(scene.volumes, source, batch)
      if (volumes.length > scenes.volumeCapacity || !scenes.inherit(key, batch)) return ''
      attachVolumes(scene, volumes)
      batch[0].parent = ''
      batch[0].name = source[0].name.slice(0, 249) + '(Clone)'
      for (const e of batch) {
        map.set(e.id, e)
        scene.entities.push(e)
      }
      changed(volumes.length > 0)
      return JSON.stringify(scriptBindings(batch, map, classes, enabled, source))
    }
    case 'attach': {
      if ((obj.components?.length ?? 0) >= 64) return ''
      const script = Object.keys(classes).find((k) => classes[k] === text) ?? id()
      classes[script] = text
      const item = { id: id(), script, enabled: true, values: {} }
      obj.components ??= []
      obj.components.push(item)
      changed(false)
      return item.id
    }
    case 'detach': {
      const index = obj.components?.findIndex((c) => c.id === text) ?? -1
      if (index < 0) return ''
      obj.components!.splice(index, 1)
      changed(false)
      return '1'
    }
    case 'native':
      if (text === 'Volume' && scenes.volumeCapacity < 1) return ''
      if (!addNative(obj, text, scene)) return ''
      changed(true)
      return '1'
  }
  return ''
}
