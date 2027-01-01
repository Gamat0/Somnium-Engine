// SPDX-License-Identifier: MIT
import { checkCameraStacks, clone, id, instantiate } from '../engine/model'
import { removeFromStacks } from './camera-stack'
import { logicActions, relinkAction } from '../engine/logic-references'
import type { CSharpComponent, Entity, Prefab, Project, Rule, Scene } from '../engine/model'
import { lookup } from '../engine/managed'

// Os planos são preparados fora do rascunho do histórico. A confirmação
// escreve todas as cenas de uma vez, depois de validar a última instância.
export interface PrefabPlan {
  scenes: Scene[]
  prefabs?: Prefab[]
  file: Prefab
  instances: number
  affectedScenes: number
  added: number
  removed: number
  external: number
  legacy: boolean
}
const emptyPlan = (p: Project, file: Prefab): PrefabPlan => ({
  scenes: p.scenes,
  file,
  instances: 1,
  affectedScenes: 1,
  added: 0,
  removed: 0,
  external: 0,
  legacy: false,
})
const byId = (items: Entity[]) => new Map(items.map((o) => [o.id, o]))
function childrenOf(items: Entity[]) {
  const groups = new Map<string, Entity[]>()
  for (const o of items) {
    if (!groups.has(o.parent)) groups.set(o.parent, [])
    groups.get(o.parent)!.push(o)
  }
  return groups
}
function branch(root: Entity, children: Map<string, Entity[]>) {
  const items: Entity[] = []
  function visit(o: Entity, depth: number) {
    if (depth > 64) throw Error('A hierarquia ultrapassa o limite de 64 níveis.')
    if (depth && o.prefab)
      throw Error(
        '“' +
          o.name +
          '” também é uma instância. Desvincule esse filho ou mova-o para fora de “' +
          root.name +
          '” antes de continuar.',
      )
    items.push(o)
    for (const child of children.get(o.id) ?? []) visit(child, depth + 1)
  }
  visit(root, 0)
  return items
}
function readModel(file: Prefab) {
  const root = file.entities[0]
  if (!root || root.parent || branch(root, childrenOf(file.entities)).length !== file.entities.length)
    throw Error('O prefab precisa ter uma única raiz com todos os seus filhos.')
}
export function instanceOf(scene: Scene, o?: Entity) {
  if (!o || o.prefab || !o.parent) return o?.prefab ? o : undefined
  const objects = byId(scene.entities)
  let key = o.parent
  for (let depth = 0; key && depth < 64; depth++) {
    const parent = objects.get(key)
    if (parent?.prefab) return parent
    key = parent?.parent ?? ''
  }
}
export function instanceList(p: Project, file: string) {
  return p.scenes.flatMap((scene) =>
    scene.entities.filter((o) => o.prefab === file).map((root) => ({ scene, root })),
  )
}

// O ID do modelo é estável mesmo que os filhos mudem de nome, pai ou ordem.
// Nos arquivos anteriores aos vínculos, só há nomes e ordem entre irmãos.
function match(file: Prefab, nodes: Entity[], plan: PrefabPlan) {
  const root = nodes[0],
    source = file.entities[0]
  const result = new Map<string, Entity>([[source.id, root]])
  if (nodes.some((o) => o.prefabLink?.root === root.id)) {
    for (const child of nodes.slice(1)) {
      const link = child.prefabLink
      if (link?.root !== root.id) continue
      if (result.has(link.source))
        throw Error(
          'Dois filhos usam o mesmo vínculo de prefab em “' +
            root.name +
            '”. Crie uma variante independente para separar os vínculos.',
        )
      result.set(link.source, child)
    }
  } else if (nodes.length > 1 && file.entities.length > 1) {
    plan.legacy = true
    const model = childrenOf(file.entities),
      live = childrenOf(nodes)
    function pair(a: Entity, b: Entity) {
      const choices = new Map<string, Entity[]>()
      for (const child of live.get(b.id) ?? []) {
        if (!choices.has(child.name)) choices.set(child.name, [])
        choices.get(child.name)!.push(child)
      }
      for (const child of model.get(a.id) ?? []) {
        const found = choices.get(child.name)?.shift()
        if (found) {
          result.set(child.id, found)
          pair(child, found)
        }
      }
    }
    pair(source, root)
  }
  return result
}

function scriptReferences(p: Project) {
  const classes = lookup(p)?.types
  const fields = new Map(classes?.map((t) => [t.id, new Map(t.fields.map((f) => [f.name, f.kind]))]))
  return (part: CSharpComponent, key: string) => {
    const kind = fields.get(part.script)?.get(key)
    // Sem metadados, tratamos como referência apenas o ID exato de um objeto,
    // como já faz a cópia de objetos do formato original.
    return !kind || kind === 'GameObject'
  }
}
const targetsObject = (r: Pick<Rule, 'action' | 'target'>) =>
  r.action !== 'scene' && r.action !== 'spawn' && r.target !== '$player'
type RefCheck = ReturnType<typeof scriptReferences>
interface Mapping {
  ids: Map<string, string>
  previous: Map<string, Entity>
  source: Map<string, Entity>
  outside?: (id: string) => boolean
  field: RefCheck
  plan?: PrefabPlan
}

function transfer(nodes: Entity[], { ids, previous, source, outside, field, plan }: Mapping) {
  function target(value: string, local?: string) {
    const mapped = ids.get(value)
    if (mapped) return mapped
    if (plan && value && source.has(value)) plan.external++
    if (local && outside?.(local)) {
      if (plan) plan.external++
      return local
    }
    return ''
  }
  const scripts = new Map<string, Map<string, string>>()
  const listeners: { part: CSharpComponent; prior?: CSharpComponent }[] = []
  const result = clone(nodes).map((obj, index) => {
    const replacements = new Map<string, string>()
    scripts.set(obj.id, replacements)
    obj.id = ids.get(obj.id)!
    obj.parent = ids.get(obj.parent) ?? ''
    obj.prefab = ''
    delete obj.prefabLink
    const old = previous.get(obj.id)
    if (!index && old) {
      obj.name = old.name
      obj.locked = old.locked
      obj.position = [...old.position]
      obj.parent = old.parent
      if (obj.ui && old.ui) {
        obj.ui.x = old.ui.x
        obj.ui.y = old.ui.y
      }
    }
    if (obj.camera) {
      obj.camera.follow = target(obj.camera.follow, old?.camera?.follow)
      if (obj.camera.volumeAnchor)
        obj.camera.volumeAnchor = target(obj.camera.volumeAnchor, old?.camera?.volumeAnchor)
      if (obj.camera.renderType !== 'overlay') {
        const stack = (obj.camera.cameraStack ?? []).map((key) => target(key)).filter(Boolean)
        old?.camera?.cameraStack?.forEach((id, i) => {
          if (outside?.(id)) stack.splice(i, 0, target('', id))
        })
        if (stack.length || obj.camera.cameraStack) obj.camera.cameraStack = stack
      }
    }
    if (obj.agent) obj.agent.target = target(obj.agent.target, old?.agent?.target)
    if (obj.collider?.joint?.target) {
      const next = target(obj.collider.joint.target, old?.collider?.joint?.target)
      if(next) obj.collider.joint.target=next
      else delete obj.collider.joint
    }
    obj.rules?.forEach((r, i) => {
      if (!targetsObject(r)) return
      const prior = old?.rules?.[i]
      r.target = target(
        r.target,
        prior && prior.action === r.action && prior.when === r.when ? prior.target : undefined,
      )
    })
    const priorNodes = new Map(logicActions(old).map(n => [n.id, n]))
    for (const node of logicActions(obj)) {
      if (!targetsObject(node)) continue
      const prior = priorNodes.get(node.id)
      relinkAction(node, target(node.target, prior?.action === node.action ? prior.target : undefined))
    }
    // Um objeto pode receber o mesmo script mais de uma vez.
    const existing = old?.components?.slice() ?? []
    for (const part of obj.components ?? []) {
      const i = existing.findIndex((c) => c.script === part.script)
      const prior = i < 0 ? undefined : existing.splice(i, 1)[0]
      const newId = prior?.id ?? id()
      replacements.set(part.id, newId)
      part.id = newId
      if (part.events) listeners.push({ part, prior })
      const names = new Set([...Object.keys(part.values), ...Object.keys(prior?.values ?? {})])
      for (const name of names) {
        if (!field(part, name)) continue
        const value = part.values[name],
          local = prior?.values[name]
        const fallback = typeof local === 'string' && outside?.(local) ? local : undefined
        if (typeof value === 'string' && (source.has(value) || (!value && fallback)))
          part.values[name] = target(value, fallback)
        else if (value === undefined && fallback) part.values[name] = target('', fallback)
      }
    }
    return obj
  })
  // Espere a tabela inteira para que o emissor possa vir antes do destino.
  for (const { part, prior } of listeners) {
    for (const [field, calls] of Object.entries(part.events!)) {
      calls.forEach((call, index) => {
        const old = prior?.events?.[field]?.[index]
        const local = old?.mode === call.mode && old.method === call.method ? old : undefined
        const original = call.target
        call.target = target(original, local?.target)
        const replacement = scripts.get(original)?.get(call.component)
        if (replacement) call.component = replacement
        else if (call.target && call.target !== original && call.target === local?.target) call.component = local.component
        else if (!call.target && original && !call.component.startsWith('$')) call.component = ''
        if (call.mode === 'GameObject')
          call.argument = target(typeof call.argument === 'string' ? call.argument : '',
            typeof local?.argument === 'string' ? local.argument : undefined)
      })
    }
  }
  return result
}

function markInstance(nodes: Entity[], file: Prefab) {
  nodes[0].prefab = file.id
  nodes.forEach((o, index) => {
    o.prefabLink = { root: nodes[0].id, source: file.entities[index].id }
  })
  return nodes
}
export function insertPrefab(p: Project, file: Prefab) {
  readModel(file)
  const nodes = transfer(file.entities, {
    ids: new Map(file.entities.map((o) => [o.id, id()])),
    previous: new Map(),
    source: byId(file.entities),
    field: scriptReferences(p),
  })
  return markInstance(nodes, file)
}

// A duplicação geral também remapeia strings cujo valor coincide com o ID
// de um objeto. Com a reflexão disponível, preservamos os campos de texto.
export function copyObjects(p: Project, items: Entity[], fromOtherScene?: string[]) {
  const batch = instantiate(items, !fromOtherScene)
  const field = scriptReferences(p)
  const outside = fromOtherScene ? new Set(fromOtherScene) : undefined
  if (outside) for (const o of items) outside.delete(o.id)
  const missing = new Set<string>()
  batch.forEach((obj, i) => {
    if (obj.prefab && !p.prefabs.some((f) => f.id === obj.prefab)) missing.add(obj.id)
    obj.components?.forEach((part, j) => {
      const values = items[i].components![j].values
      for (const [key, v] of Object.entries(values)) {
        if (typeof v !== 'string') continue
        if (!field(part, key)) part.values[key] = v
        else if (outside?.has(v)) part.values[key] = ''
      }
    })
  })
  return missing.size ? batch.map((o) => release(o, missing)) : batch
}

// Limpa os vínculos de filhos deslocados e os destinos C# de objetos
// removidos. Os alvos de outros componentes são tratados pela Hierarquia.
export function cleanLinks(p: Project, scene: Scene, removed: Set<string>) {
  removeFromStacks(scene, removed)
  const field = scriptReferences(p)
  for (const o of scene.entities) {
    if (o.prefabLink && removed.has(o.prefabLink.root)) delete o.prefabLink
    for (const part of o.components ?? [])
      for (const [key, v] of Object.entries(part.values))
        if (typeof v === 'string' && removed.has(v) && field(part, key)) part.values[key] = ''
  }
}

function release(o: Entity, roots: Set<string>) {
  if (!roots.has(o.id) && (!o.prefabLink || !roots.has(o.prefabLink.root))) return o
  const clean = { ...o }
  if (roots.has(o.id)) clean.prefab = ''
  delete clean.prefabLink
  return clean
}
export function unlink(scene: Scene, roots: Set<string>) {
  return { ...scene, entities: scene.entities.map((o) => release(o, roots)) }
}

// Nova definição e variante armazenam cópias completas, sem dependência de
// outro prefab. Aplicar altera só a definição e os vínculos da instância ativa.
export function capturePrefab(p: Project, s: Scene, root: Entity, update = false) {
  const prior = update ? p.prefabs.find((f) => f.id === root.prefab) : undefined
  if (update && !prior) throw Error('O prefab de origem não foi encontrado.')
  if (prior) readModel(prior)
  if (!prior && p.prefabs.length >= 500) throw Error('O projeto já atingiu 500 prefabs.')
  const nodes = branch(root, childrenOf(s.entities))
  if (nodes.length > 4096) throw Error('Um prefab pode guardar no máximo 4.096 objetos.')
  const file: Prefab = { id: prior?.id ?? id(), name: prior?.name ?? root.name, entities: [] }
  const plan = emptyPlan(p, file)
  const model = byId(prior?.entities ?? [])
  const paired = prior ? match(prior, nodes, plan) : new Map<string, Entity>()
  const ids = new Map<string, string>()
  for (const [key, node] of paired) if (model.has(key)) ids.set(node.id, key)
  plan.added = nodes.length - ids.size - (prior ? 0 : 1)
  plan.removed = model.size - ids.size
  for (const o of nodes) if (!ids.has(o.id)) ids.set(o.id, id())
  file.entities = transfer(nodes, {
    ids,
    previous: model,
    source: byId(s.entities),
    field: scriptReferences(p),
    plan,
  })
  const linked = markInstance(
    nodes.map((o) => ({ ...o })),
    file,
  )
  const objects = byId(linked),
    roots = new Set([root.id])
  plan.prefabs = prior ? p.prefabs.map((f) => (f.id === prior.id ? file : f)) : [...p.prefabs, file]
  plan.scenes = p.scenes.map((scene) =>
    scene.id !== s.id
      ? scene
      : { ...s, entities: s.entities.map((o) => objects.get(o.id) ?? release(o, roots)) },
  )
  return plan
}

function checkReplacement(
  s: Scene,
  next: Scene,
  changed: Set<string>,
  removed: Map<string, Entity>,
  field: RefCheck,
) {
  const objects = byId(next.entities)
  if (objects.size > 8192) throw Error('A cena “' + s.name + '” ultrapassaria 8.192 objetos.')
  function check(key: string | undefined, owner: Entity) {
    const missing = key && removed.get(key)
    if (missing)
      throw Error(
        '“' +
          owner.name +
          '” em “' +
          s.name +
          '” usa o filho “' +
          missing.name +
          '”. Troque essa referência antes de removê-lo.',
      )
  }
  for (const o of next.entities) {
    if (changed.has(o.id)) {
      if (o.parent && (o.collider || o.agent || o.controller || o.tiles?.solid))
        throw Error(
          '“' + o.name + '” precisa estar na raiz de “' + s.name + '” para usar física ou navegação.',
        )
      if (o.controller && (s.mode === '2D') !== ['top', 'platform'].includes(o.controller.mode))
        throw Error(
          'O controle de “' + o.name + '” não é compatível com a cena ' + s.mode + ' “' + s.name + '”.',
        )
      let depth = 0
      for (let key = o.parent; key; key = objects.get(key)?.parent ?? '') {
        if (!objects.has(key) || ++depth > 64)
          throw Error('A posição de “' + o.name + '” criaria uma hierarquia inválida em “' + s.name + '”.')
      }
    }
    if (!removed.size) continue
    check(o.camera?.follow, o)
    check(o.camera?.volumeAnchor, o)
    for (const id of o.camera?.cameraStack ?? []) check(id, o)
    check(o.agent?.target, o)
    check(o.collider?.joint?.target, o)
    for (const r of o.rules ?? []) if (targetsObject(r)) check(r.target, o)
    for (const node of logicActions(o)) if (targetsObject(node)) check(node.target, o)
    for (const c of o.components ?? []) {
      for (const calls of Object.values(c.events ?? {}))
        for (const call of calls) {
          check(call.target, o)
          if (call.mode === 'GameObject' && typeof call.argument === 'string') check(call.argument, o)
        }
      for (const [key, value] of Object.entries(c.values)) {
        if (typeof value === 'string' && field(c, key)) check(value, o)
      }
    }
  }
  checkCameraStacks(next.entities, next.camera)
  function activeCamera(scene: Scene) {
    const all = byId(scene.entities)
    let camera = all.get(scene.camera)
    if (!camera?.camera || camera.camera.renderType === 'overlay' || camera.camera.enabled === false) return false
    while (camera) {
      if (!camera.active) return false
      camera = all.get(camera.parent)
    }
    return true
  }
  if (s.camera && activeCamera(s) && !activeCamera(next))
    throw Error(
      'A câmera principal de “' + s.name + '” seria desativada ou removida. Selecione outra câmera primeiro.',
    )
}

// Sem filtro, substitui todos os usos em todas as cenas. As verificações
// finais também cobrem referências cruzadas entre duas instâncias atualizadas.
export function restorePrefab(p: Project, file: Prefab, only?: { scene: string; root: string }) {
  readModel(file)
  const field = scriptReferences(p),
    source = byId(file.entities)
  const plan = emptyPlan(p, file)
  plan.instances = 0
  plan.affectedScenes = 0
  plan.scenes = p.scenes.map((s) => {
    if (only && only.scene !== s.id) return s
    const roots = s.entities.filter((o) => o.prefab === file.id && (!only || only.root === o.id))
    if (!roots.length) return s
    plan.instances += roots.length
    plan.affectedScenes++
    const children = childrenOf(s.entities),
      objects = byId(s.entities)
    const old = new Set<string>(),
      changed = new Set<string>(),
      removed = new Map<string, Entity>()
    const replacements = new Map<string, Entity[]>()
    const groups = roots.map((root) => branch(root, children))
    const total =
      s.entities.length + roots.length * file.entities.length - groups.reduce((n, list) => n + list.length, 0)
    if (total > 8192) throw Error('A cena “' + s.name + '” ultrapassaria 8.192 objetos.')
    for (const nodes of groups) {
      const root = nodes[0],
        former = byId(nodes)
      const pairs = match(file, nodes, plan)
      const ids = new Map(file.entities.map((o) => [o.id, pairs.get(o.id)?.id ?? id()]))
      const batch = transfer(file.entities, {
        ids,
        previous: former,
        source,
        outside: (key) => objects.has(key) && !former.has(key),
        field,
        plan,
      })
      replacements.set(root.id, markInstance(batch, file))
      for (const o of batch) {
        changed.add(o.id)
        if (!former.has(o.id)) plan.added++
      }
      for (const o of nodes) {
        old.add(o.id)
        if (!changed.has(o.id)) {
          removed.set(o.id, o)
          plan.removed++
        }
      }
    }
    const replacing = new Set(replacements.keys())
    const next = {
      ...s,
      entities: s.entities.flatMap(
        (o) => replacements.get(o.id) ?? (old.has(o.id) ? [] : [release(o, replacing)]),
      ),
    }
    checkReplacement(s, next, changed, removed, field)
    return next
  })
  if (!plan.instances) throw Error('Não há instâncias deste prefab.')
  return plan
}
