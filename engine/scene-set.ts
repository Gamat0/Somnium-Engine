// SPDX-License-Identifier: MIT
import { attachVolumes, clone, instantiate, vec } from './model'
import type { Entity, Project, Scene, Vec, Volume } from './model'

function offsetRoot(e: Entity, offset: Vec) {
  if (e.parent) return
  for (let k = 0; k < 3; k++) e.position[k] += offset[k]
  const joint = e.collider?.joint
  if (joint && !joint.target) for (let k = 0; k < 3; k++) joint.anchor[k] += offset[k]
  const clips = [e.animator, ...(e.stateMachine?.states.map((s) => s.clip) ?? [])]
  for (const clip of clips)
    for (const key of clip?.keys ?? []) {
      const axis = ['x', 'y', 'z'].indexOf(key.track)
      if (axis !== -1) key.value += offset[axis]
    }
}

// O conjunto mantém a cena base viva. Nenhum objeto de autoria é modificado.
// O lote é instanciado inteiro antes de qualquer callback para que as referências
// internas e os scripts já encontrem os demais objetos durante a inicialização.
export class SceneSet {
  private owners = new Map<string, string>()
  private loaded = new Set<string>()
  private queued = new Map<string, { part: Scene; offset: Vec }>()
  private releasing = new Set<string>()
  private reserved = 0
  private reservedVolumes = 0
  private volumeScenes = new WeakMap<Volume, string>()
  constructor(
    private project: Project,
    private base: Scene,
    private entities: Map<string, Entity>,
  ) {
    this.loaded.add(base.id)
  }
  get size() {
    return this.loaded.size
  }
  get capacity() {
    return 8192 - this.entities.size - this.reserved
  }
  get volumeCapacity() {
    return 16 - (this.base.volumes?.length ?? 0) - this.reservedVolumes
  }
  get pending() {
    return this.queued.size > 0 || this.releasing.size > 0
  }
  resolve(key: string) {
    return this.project.scenes.find((s) => s.id === key) ?? this.project.scenes.find((s) => s.name === key)
  }
  at(index: number) {
    return [...this.loaded][index] ?? ''
  }
  origin(id: string) {
    return this.owners.get(id) ?? this.base.id
  }
  refresh() {
    // Uma mudança de pai ou de componentes nativos exige reenviar a hierarquia.
    return (this.base = { ...this.base })
  }
  has(key: string) {
    return this.loaded.has(this.resolve(key)?.id ?? '')
  }
  queue(key: string, offset: Vec = vec()) {
    const part = this.resolve(key)
    if (
      !part ||
      part.mode !== this.base.mode ||
      this.loaded.has(part.id) ||
      this.queued.has(part.id) ||
      this.loaded.size + this.queued.size >= 33 ||
      part.entities.length > this.capacity ||
      (part.volumes?.length ?? 0) > this.volumeCapacity ||
      offset.some((x) => !Number.isFinite(x) || Math.abs(x) > 1e6)
    )
      return false
    let scripts = 0
    const count = (items: Entity[]) => {
      for (const e of items) if (e.active && e.script) ++scripts
    }
    count(this.base.entities)
    count(part.entities)
    for (const { part: next } of this.queued.values()) count(next.entities)
    if (scripts > 128) return false
    this.queued.set(part.id, { part, offset: [...offset] })
    this.reserved += part.entities.length
    this.reservedVolumes += part.volumes?.length ?? 0
    return true
  }
  unload(key: string) {
    const part = this.resolve(key)
    if (!part || part.id === this.base.id || !this.loaded.has(part.id) || this.releasing.has(part.id))
      return false
    this.releasing.add(part.id)
    return true
  }
  inherit(source: string, batch: Entity[]) {
    const origin = this.owners.get(source)
    if (!origin) return true
    if (!this.loaded.has(origin)) return false
    for (const e of batch) this.owners.set(e.id, origin)
    return true
  }
  forget(id: string) {
    this.owners.delete(id)
  }
  commit(discard: Set<string>) {
    if (this.releasing.size) {
      for (const [id, owner] of this.owners) if (this.releasing.has(owner)) discard.add(id)
      const current = this.base.volumes
      if (current?.length) {
        const kept = current.filter((v) => {
          const origin = this.volumeScenes.get(v) ?? (v.owner && this.owners.get(v.owner))
          return !origin || !this.releasing.has(origin)
        })
        if (kept.length !== current.length) this.base.volumes = kept
      }
      for (const id of this.releasing) this.loaded.delete(id)
      this.releasing.clear()
    }
    const added: Entity[] = []
    const volumes: Volume[] = []
    for (const { part, offset } of this.queued.values()) {
      const batch = instantiate(part.entities, false)
      this.loaded.add(part.id)
      if (part.volumes?.length) {
        const ids = new Map(part.entities.map((e, i) => [e.id, batch[i].id]))
        for (const profile of part.volumes) {
          const layer = clone(profile)
          // O nó vinculado já recebe o deslocamento da raiz. Mantenha a
          // referência de autoria para a transformação relativa do volume.
          if (layer.owner) {
            const id = ids.get(layer.owner)
            if (!id) continue
            layer.owner = id
          } else {
            for (let k = 0; k < 3; ++k) layer.center[k] += offset[k]
            for (const shape of layer.additionalShapes ?? [])
              for (let k = 0; k < 3; ++k) shape.center[k] += offset[k]
          }
          this.volumeScenes.set(layer, part.id)
          volumes.push(layer)
        }
      }
      for (const e of batch) {
        offsetRoot(e, offset)
        this.entities.set(e.id, e)
        this.base.entities.push(e)
        this.owners.set(e.id, part.id)
        added.push(e)
      }
    }
    attachVolumes(this.base, volumes)
    this.reserved = 0
    this.reservedVolumes = 0
    this.queued.clear()
    return added
  }
}

// Reutiliza as instâncias da prévia quando só a seleção, a câmera do editor ou
// um objeto da cena principal mudou. O documento é imutável durante a edição.
export class ScenePreview {
  private links?: Scene['additive']
  private sources?: (Scene | undefined)[]
  private linked: Entity[] = []
  private linkedVolumes: Volume[] = []
  private baseVolumeCount = 0
  private principal?: string
  compose(s: Scene, p: Project): Scene {
    if (!s.additive?.length) {
      this.links = this.sources = this.principal = undefined
      this.linked = []
      this.linkedVolumes = []
      return s
    }
    const sources = s.additive.map((link) => p.scenes.find((source) => source.id === link.scene))
    if (
      this.principal !== s.id ||
      this.links !== s.additive ||
      this.baseVolumeCount !== (s.volumes?.length ?? 0) ||
      sources.some((part, i) => this.sources?.[i] !== part)
    ) {
      const preview = { ...s, entities: [...s.entities] }
      const layers = new SceneSet(p, preview, new Map(s.entities.map((e) => [e.id, e])))
      for (const link of s.additive) layers.queue(link.scene, link.offset)
      this.linked = layers.commit(new Set())
      const originals = new Set(s.volumes)
      this.linkedVolumes = preview.volumes?.filter((v) => !originals.has(v)) ?? []
      this.baseVolumeCount = s.volumes?.length ?? 0
      for (const e of this.linked) e.locked = true
      this.sources = sources
      this.links = s.additive
      this.principal = s.id
    }
    const result = { ...s, additive: undefined, entities: [...s.entities, ...this.linked] }
    attachVolumes(result, this.linkedVolumes)
    return result
  }
}
