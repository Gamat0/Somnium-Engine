// SPDX-License-Identifier: MIT
// Processo local, sem navegador ou acesso ao renderizador. Uma linha por requisição
// e por resposta. A comunicação acontece somente pelos pipes do processo pai.
import { readFileSync, existsSync } from 'node:fs'
import { once } from 'node:events'
import { createInterface } from 'node:readline'
import { World, enabled } from '../engine/world'
import { renderEntity } from '../engine/material-runtime'
import type { Party } from '../engine/multiplayer'
import type { LogicTrace } from '../engine/logic'
import { kernelBackend } from '../engine/kernel'
import { validate, problems, project as emptyProject } from '../engine/model'
import type { Project, Scene, LiveEntity } from '../engine/model'
import { syntax } from '../engine/check'
import { bindings, classesOf, diagnosticText } from '../engine/managed'
import type { BuiltScripts, Compilation } from '../engine/managed'
import type { Call, ManagedApi, Inputs } from '../engine/managed-api'
import { interfaceText } from '../engine/locale'
import { pack } from '../engine/export'

const base = (file: string) => new URL(file, import.meta.url)
const compiler = existsSync(base('compiler.bin'))
let world: World | undefined
let vm: ManagedApi | undefined
let previous: Scene | undefined
const poses = new Map<string, unknown[]>()
type Body = NonNullable<LiveEntity['collider']>
const bodyState = new WeakMap<Body, {
  type: Body['type']
  sensor: boolean
  friction?: number
  staticFriction?: number
  frictionCombine?: string
  joint?: string
}>()
let previousHud = ''
let events: unknown[] = []
let probe: string | undefined
let trackAngularVelocity = false
let logicTrace: LogicTrace[] = []
const event = (value: unknown) => {
  if (events.length < 500) events.push(value)
}

// Leitura dos módulos do próprio pacote. Os componentes C# são carregados só
// no interpretador .NET para WebAssembly, nunca como DLL nativa do editor.
async function managed() {
  if (!vm) {
    await import(base('dotnet.mjs').href)
    const net = (
      globalThis as unknown as {
        somniumNet: (runtime: string, compiler: string, call: Call) => Promise<ManagedApi>
      }
    ).somniumNet
    vm = await net(
      readFileSync(base('runtime.bin'), 'base64'),
      compiler ? readFileSync(base('compiler.bin'), 'base64') : '',
      (...args) => world!.managedCall(...args),
    )
  }
  return vm
}

function checked(input: unknown) {
  const project = validate(input)
  const errors = problems(project).concat(syntax(project))
  if (errors.length) throw Error(errors.join('\n'))
  return project
}

async function compilation(project: Project) {
  if (!project.scripts.length) return undefined
  if (!compiler) throw Error('Os scripts pré-compilados estão ausentes no pacote.')
  const result: Compilation = JSON.parse((await managed()).Compile(JSON.stringify(project.scripts)))
  if (!result.ok) throw Error(result.diagnostics.map(diagnosticText).join('\n'))
  const missing = bindings(project, result)
  if (missing.length) throw Error(missing.join('\n'))
  return result
}
async function compile(project: Project) {
  const result = await compilation(project)
  if (!result) return { assembly: '', classes: {}, interacts: [], types: [], diagnostics: [] }
  return { ...classesOf(result, project), types: result.types, nativeMethods: result.nativeMethods, diagnostics: result.diagnostics }
}

interface Start {
  party?: Party
  project: Project
  scene?: string
  language?: string
  scripts?: BuiltScripts
  saves?: Record<string, number>
  playerPrefs?: string | null
  logicProbe?: string
  trackAngularVelocity?: boolean
}

async function start(input: Start) {
  const project = checked(input.project)
  const scene = input.scene || project.start
  if (!project.scenes.some((s) => s.id === scene)) throw Error('Cena não encontrada.')
  const code = input.scripts ?? (await compile(project))
  if (project.scripts.length && !code.assembly) throw Error('Assembly C# ausente.')
  const saves = new Map(Object.entries(input.saves ?? {}))
  world?.dispose()
  previous = undefined
  previousHud = ''
  poses.clear()
  events = []
  probe = input.logicProbe
  trackAngularVelocity = input.trackAngularVelocity === true
  logicTrace = []
  world = new World(project, scene, {
    playerPrefs: input.playerPrefs ?? undefined,
    traceLogic: probe
      ? (owner, sample) => {
          if (owner.id === probe && logicTrace.length < 512) logicTrace.push(sample)
        }
      : undefined,
    language: input.language,
    log: (text, error, warning, source, stack) => event({ kind: 'log', text, error, warning, source, stack }),
    sound: (source) =>
      event({ kind: 'sound', id: source.id, position: [...source.position], sound: { ...source.sound } }),
    stopSound: (id, loopsOnly) => event({ kind: 'stop', id, loopsOnly }),
    read: (key) => saves.get(key) ?? 0,
    save: (key, value) => {
      if (!key || key.length > 80 || (!saves.has(key) && saves.size >= 256)) return false
      if (saves.get(key) !== value) {
        saves.set(key, value)
        event({ kind: 'save', key, value })
      }
      return true
    },
  })
  world.players.update(input.party)
  if (code.assembly) world.attachManaged(await managed(), code)
  return frame(world)
}

function advance(w: World, input: Inputs & { party?: Party }) {
  if (!Number.isInteger(input.steps) || input.steps < 0 || input.steps > 600)
    throw Error('Quantidade de passos inválida.')
  if (w.project.translations.locales.includes(input.language)) w.language = input.language
  w.input.receive(input)
  w.cursor.report(input.cursorLock)
  w.players.update(input.party)
  for (const id of input.clicks ?? []) {
    const target = id === '$aim' ? w.aim()?.entity.id : id
    if (target) w.click(target)
  }
  for (let i = 0; i < input.steps; ++i) w.step()
  return frame(w)
}

// Mantém referências estáveis do lado C#. Em uma cena contínua só atravessam
// o pipe poses alteradas, novos objetos, remoções e HUD quando o texto muda.
function frame(w: World) {
  const current = w.scene.entities
  const full = previous !== w.scene
  const entities = new Map(current.map((obj) => [obj.id, obj]))
  const changes = [],
    added = [],
    removed = [],
    hud = []
  if (full) poses.clear()
  else
    for (const id of poses.keys())
      if (!entities.has(id)) {
        poses.delete(id)
        removed.push(id)
      }
  const visible = full ? current.map(renderEntity) : undefined
  // O painel de física acompanha alterações dos scripts. Envie só parâmetros
  // que mudaram, sem serializar os triângulos da malha ou velocidades por quadro.
  let physics: unknown[] | undefined
  let angularVelocity: Record<string, number[]> | undefined
  for (let index = 0; index < current.length; index++) {
    const e = visible?.[index] ?? renderEntity(current[index])
    const body = e.collider
    if (body) {
      const prev = bodyState.get(body)
      const joint = body.joint && JSON.stringify(body.joint)
      if (!prev || prev.type !== body.type || prev.sensor !== body.sensor || prev.friction !== body.friction ||
          prev.staticFriction !== body.staticFriction || prev.frictionCombine !== body.frictionCombine || prev.joint !== joint) {
        const { type, sensor, friction, staticFriction, frictionCombine } = body
        bodyState.set(body, { type, sensor, friction, staticFriction, frictionCombine, joint })
        if (!full && poses.has(e.id)) {
          physics ??= []
          physics.push([e.id, type, sensor, friction, staticFriction, frictionCombine, body.joint])
        }
      }
    }
    const pose = [
      ...e.position,
      ...e.rotation,
      ...e.scale,
      e.active,
      e.mesh?.opacity,
      e.light?.power,
      e.name,
      e.tag,
      e.mesh?.color,
      e.ui?.text,
      e.camera?.projection,
      e.mesh?.spriteFlip,
      (e as LiveEntity).modelMotion,
      (e as LiveEntity).materialChanges,
    ]
    const last = poses.get(e.id)
    if (!full && !last) added.push(e)
    else if (last && pose.some((v, k) => v !== last[k])) changes.push([e.id, ...pose])
    // A cena completa e os objetos novos já incluem o colisor. Na prévia
    // compare os três componentes por valor, pois o núcleo reusa o vetor.
    // Guarde-os depois da comparação visual para não reenviar a pose inteira.
    if (trackAngularVelocity && e.collider && e.collider.type !== 'static') {
      const spin = e.collider.angularVelocity
      const x = spin?.[0] ?? 0,
        y = spin?.[1] ?? 0,
        z = spin?.[2] ?? 0
      const k = pose.length
      if (last && (last[k] !== x || last[k + 1] !== y || last[k + 2] !== z)) {
        angularVelocity ??= Object.create(null) as Record<string, number[]>
        angularVelocity[e.id] = [x, y, z]
      }
      pose.push(x, y, z)
    }
    poses.set(e.id, pose)
    if (e.ui && enabled(e, entities)) hud.push({ id: e.id, ...e.ui, text: w.label(e.ui.text) })
  }
  const hudJson = JSON.stringify(hud)
  const reply = {
    cursor: w.cursor.take(),
    playerPrefs: w.playerPrefs.take(),
    motion: w.interpolation.packet(),
    scene: visible ? { ...w.scene, entities: visible } : undefined,
    changes,
    physics,
    added,
    removed,
    state: {
      kernel: kernelBackend,
      contactCount: w.contactCount,
      sensorCount: w.sensorCount,
      angularVelocity,
      logic: probe
        ? {
            trace: logicTrace.splice(0),
            variables: Array.from(w.variables, ([name, value]) => ({ name, value })).slice(0, 256),
          }
        : undefined,
      score: w.score,
      health: w.health,
      time: w.time,
      frame: w.frame,
      status: w.status,
      result: w.result,
      message: w.message,
      prompt: w.message,
      goal: w.time <= 10 ? w.label(w.project.goal) : '',
      hiddenId: w.firstPerson?.id ?? '',
      language: w.language,
      listener: (w.player ?? w.camera)?.position ?? [0, 0, 0],
      paused: interfaceText(w.project, w.language, 'paused'),
      resume: interfaceText(w.project, w.language, 'resume'),
      restart: interfaceText(w.project, w.language, 'restart'),
    },
    hud: full || previousHud !== hudJson ? hud : undefined,
    events,
  }
  previous = w.scene
  previousHud = hudJson
  events = []
  return reply
}

type Request = {
  op:
    | 'validate'
    | 'compile'
    | 'portSources'
    | 'analyze'
    | 'pack'
    | 'start'
    | 'tick'
    | 'restart'
    | 'editor'
    | 'stop'
    | 'tools'
    | 'audit'
    | 'monitor'
  args?: { selection: string[]; values: Record<string, unknown>; catalog: unknown }
} & Start &
  Inputs & { command: string; data: unknown }

async function run(request: Request) {
  switch (request.op) {
    case 'validate':
      return validate(request.project)
    case 'audit': {
      const p = validate(request.project)
      return { errors: problems(p).concat(syntax(p)) }
    }
    case 'tools': {
      if (!compiler) throw Error('Extensões não estão disponíveis no jogador.')
      const { editorTools } = validate({ ...emptyProject('Extensões', '3D'), editorTools: request.data })
      const api = await managed()
      const result: Compilation & { commands: { path: string }[] } = JSON.parse(
        api.CompileTools(JSON.stringify(editorTools ?? [])),
      )
      const { ok, commands, diagnostics, assembly } = result
      if (!request.command) return { ok, commands, diagnostics }
      if (!ok) throw Error(diagnostics.map(diagnosticText).join('\n'))
      if (!request.args || !commands.some((c) => c.path === request.command))
        throw Error('Comando de editor ausente.')
      const source = validate(request.project)
      const original = source.scenes.find((s) => s.id === request.scene)
      if (!original) throw Error('Cena de edição ausente.')
      const output = api.RunEditorCommand(
        assembly,
        JSON.stringify({ ...request.args, scene: original, path: request.command }),
      )
      if (output.length > 32 * 1024 * 1024) throw Error('A cena resultante ultrapassa 32 MiB.')
      const response: { scene: Scene; messages: string[]; selection: string[] } = JSON.parse(output)
      if (response.scene.id !== original.id || response.scene.mode !== original.mode)
        throw Error('Identificação da cena modificada.')
      const project = validate({
        ...source,
        scenes: source.scenes.map((s) => (s === original ? response.scene : s)),
      })
      const current = project.scenes.find((s) => s.id === original.id)!
      const byId = new Map(current.entities.map((e) => [e.id, e]))
      for (const obj of original.entities)
        if (obj.locked && JSON.stringify(byId.get(obj.id)) !== JSON.stringify(obj))
          throw Error('O objeto ' + obj.name + ' está bloqueado.')
      const previous = new Set(problems(source))
      const errors = problems(project).filter((e) => !previous.has(e))
      if (errors.length) throw Error(errors.join('\n'))
      return {
        scene: current,
        selection: response.selection.filter((id) => byId.has(id)),
        messages: response.messages,
      }
    }
    case 'compile':
      return compile(checked(request.project))
    case 'pack': {
      if (!compiler) throw Error('Ferramentas de exportação ausentes no Player.')
      const project = checked(request.project)
      return { data: pack(project, await compilation(project)) }
    }
    case 'monitor': {
      if (!compiler) throw Error('O monitor de scripts está disponível apenas no editor.')
      if (!world) throw Error('Inicie a simulação antes de abrir o monitor de scripts.')
      const scope = { scene: world.scene.id, frame: world.frame }
      if (!world.project.scripts.length) return { ...scope, rows: [], total: 0 }
      if (!vm?.MonitorScripts) throw Error('Atualize o módulo C# para inspecionar a simulação.')
      return { ...scope, ...JSON.parse(vm.MonitorScripts(JSON.stringify(request.data))) }
    }
    case 'portSources': {
      if (!compiler) throw Error('Conversão de fontes ausente no Player.')
      const { scripts } = validate({ ...emptyProject('Conversão', '3D'), scripts: request.data })
      const api = await managed()
      if (!api.PortSources) throw Error('Atualize o compilador C# da Somnium.')
      return JSON.parse(api.PortSources(JSON.stringify(scripts)))
    }
    case 'analyze': {
      // O Inspetor pode ser aberto mesmo com uma cena incompleta. Valide as fontes
      // pelo mesmo esquema da engine sem transferir texturas nem iniciar o jogo.
      if (!compiler) throw Error('Ferramentas de autoria ausentes no Player.')
      const { scripts } = validate({ ...emptyProject('Inspetor', '2D'), scripts: request.data })
      const { ok, types, nativeMethods, diagnostics }: Compilation = JSON.parse(
        (await managed()).Compile(JSON.stringify(scripts)),
      )
      return { ok, types, nativeMethods, diagnostics }
    }
    case 'editor':
      if (!compiler) throw Error('Ferramentas de autoria ausentes no Player.')
      return JSON.parse((await managed()).EditorTool(request.command, JSON.stringify(request.data)))
    case 'start':
      return start(request)
    case 'tick':
      if (!world) throw Error('Inicie a simulação antes do primeiro passo.')
      return advance(world, request)
    case 'restart':
      if (!world) throw Error('Inicie a simulação antes de reiniciar.')
      world.restart()
      return frame(world)
    case 'stop':
      world?.dispose()
      world = undefined
      return {}
    default:
      throw Error('Comando de simulação inválido.')
  }
}

// Mensagens de Console da VM não devem interferir com o protocolo de quadros.
console.log = console.info = console.debug = console.error
const input = createInterface({ input: process.stdin, crlfDelay: Infinity, terminal: false })
for await (const line of input) {
  let answer: string
  try {
    const result = await run(JSON.parse(line))
    answer = JSON.stringify(result)
  } catch (reason) {
    answer = JSON.stringify({ error: String(reason).slice(0, 12000) })
  }
  if (!process.stdout.write(answer + '\n')) await once(process.stdout, 'drain')
}
process.exit(0)
