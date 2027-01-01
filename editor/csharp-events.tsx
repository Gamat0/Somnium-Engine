// SPDX-License-Identifier: MIT
import { useState, useSyncExternalStore } from 'react'
import {
  ArrowDown,
  ArrowUp,
  Box,
  ChevronDown,
  ChevronRight,
  Copy,
  EllipsisVertical,
  GripVertical,
  Minus,
  Plus,
  RotateCcw,
  TriangleAlert,
  Zap,
} from 'lucide-react'
import type { CSharpComponent, EventBinding, Scene } from '../engine/model'
import type { ScriptEvent, ScriptType } from '../engine/managed'
import { eventMethods } from '../engine/script-events'
import { hierarchyDrag } from './hierarchy-ops'
import type { Entry, useMenus } from './menu'
import { Icon } from './ui'
import './csharp-events.css'

type Props = {
  part: CSharpComponent
  fields?: ScriptEvent[]
  hiddenEvents?: string[]
  nativeMethods?: ScriptType['nativeMethods']
  scene: Scene
  metadata: (script: string) => ScriptType | undefined
  modify: (fn: (component: CSharpComponent) => void, group?: string) => void
  display: (name: string) => string
  trigger: ReturnType<typeof useMenus>['trigger']
}
type Mode = EventBinding['mode']
type Methods = ReturnType<typeof eventMethods>
type Options = Map<string, string>
const limit = 256
// A cópia permanece na sessão do editor, sem acesso à área de transferência do sistema.
type EventCopy = { scene: string; signature: string[]; rows: EventBinding[] }
let copied: EventCopy | undefined
const observers = new Set<() => void>()
function subscribe(notify: () => void) {
  observers.add(notify)
  return () => {
    observers.delete(notify)
  }
}
const snapshot = () => copied
const fixed = ['bool', 'float', 'int', 'string', 'GameObject'] as const
const empty = (target = '', state: EventBinding['state'] = 'RuntimeOnly'): EventBinding => ({
  target,
  component: '',
  method: '',
  mode: 'void',
  state,
})
const signature = (args: string[]) => '(' + args.join(', ') + ')'
const member = (name: string) => name.replace(/^set_/, '')
const same = (a: string[], b: string[]) => a.length === b.length && a.every((arg, i) => arg === b[i])
const valueOf = (mode: Mode) => {
  if (mode === 'int' || mode === 'float') return 0
  if (mode === 'string' || mode === 'GameObject') return ''
  if (mode === 'bool') return false
}

function methodMenu(
  methods: Methods,
  parameters: string[],
  row: EventBinding,
  change: (next: EventBinding) => void,
): Entry[] {
  const items: Entry[] = [
    { label: 'Sem função', checked: !row.method, action: () => change(empty(row.target, row.state)) },
  ]
  for (const group of methods) {
    const dynamic: Entry[] = [],
      preset: Entry[] = []
    const { component, label } = group
    const choice = (method: string, mode: Mode, caption: string) => ({
      label: caption,
      checked: component === row.component && row.method === method && row.mode === mode,
      action: () => {
        const binding = { ...empty(row.target, row.state), component, method, mode }
        const initial = valueOf(mode)
        if (initial !== undefined) binding.argument = row.mode === mode ? (row.argument ?? initial) : initial
        change(binding)
      },
    })
    for (const { name, parameters: args } of group.methods) {
      if (parameters.length && same(parameters, args)) dynamic.push(choice(name, 'dynamic', member(name)))
      const mode = args.length === 0 ? 'void' : args.length === 1 && fixed.find((kind) => kind === args[0])
      if (mode) preset.push(choice(name, mode, member(name) + ' ' + signature(args)))
    }
    if (!dynamic.length && !preset.length) continue
    if (items.length === 1) items.push('-')
    const children: Entry[] = []
    if (dynamic.length)
      children.push({ label: 'Dinâmico ' + signature(parameters), disabled: true }, ...dynamic)
    if (dynamic.length && preset.length) children.push('-')
    if (preset.length) children.push({ label: 'Parâmetros estáticos', disabled: true }, ...preset)
    items.push({ label, checked: row.component === component, children })
  }
  if (items.length === 1) items.push({ label: 'Sem funções compatíveis', disabled: true })
  return items
}

function objectNames(scene: Scene) {
  const count = new Map<string, number>()
  const names: Options = new Map()
  for (const { name } of scene.entities) count.set(name, (count.get(name) ?? 0) + 1)
  for (const { name, id } of scene.entities) names.set(id, count.get(name)! > 1 ? name + ' · ' + id : name)
  return names
}

function ObjectField({
  label,
  options,
  value,
  change,
}: {
  label: string
  options: Options
  value: string
  change: (target: string) => void
}) {
  const [over, highlight] = useState(false)
  const missing = !!value && !options.has(value)
  return (
    <div
      className={'cs-object-slot' + (over ? ' drag-over' : '') + (missing ? ' missing' : '')}
      onDragOver={(ev) => {
        if (!ev.dataTransfer.types.includes(hierarchyDrag)) return
        ev.preventDefault()
        ev.stopPropagation()
        ev.dataTransfer.dropEffect = 'copy'
        highlight(true)
      }}
      onDragLeave={() => highlight(false)}
      onDrop={(ev) => {
        highlight(false)
        const id = ev.dataTransfer.getData(hierarchyDrag)
        if (!options.has(id)) return
        ev.preventDefault()
        ev.stopPropagation()
        if (id !== value) change(id)
      }}
    >
      <Box size={12} />
      <select
        aria-label={label}
        title={(options.get(value) ?? value) || 'Selecione ou arraste um objeto da Hierarquia'}
        value={value}
        onChange={(ev) => change(ev.currentTarget.value)}
      >
        <option value="">Nenhum</option>
        {missing && (
          <option value={value} disabled>
            Ausente · {value}
          </option>
        )}
        {Array.from(options, ([id, name]) => (
          <option key={id} value={id}>
            {name}
          </option>
        ))}
      </select>
    </div>
  )
}

function Argument({
  row,
  options,
  label,
  change,
}: {
  row: EventBinding
  options: Options
  label: string
  change: (value: NonNullable<EventBinding['argument']>) => void
}) {
  const { argument, mode } = row
  const [text, setText] = useState<string>()
  if (!row.method || mode === 'void') return null
  if (mode === 'dynamic')
    return (
      <span className="cs-dynamic" title="O evento fornece os valores ao chamar a função.">
        <Zap size={12} />
        Dinâmico
      </span>
    )
  if (mode === 'GameObject')
    return <ObjectField label={label} options={options} value={String(argument ?? '')} change={change} />
  if (mode === 'bool')
    return (
      <label className="cs-event-check">
        <input
          type="checkbox"
          aria-label={label}
          checked={argument === true}
          onChange={(ev) => change(ev.currentTarget.checked)}
        />
        {argument === true ? 'Verdadeiro' : 'Falso'}
      </label>
    )
  if (mode === 'string')
    return (
      <input
        aria-label={label}
        placeholder="Texto"
        maxLength={2048}
        value={String(argument ?? '')}
        onChange={(ev) => change(ev.currentTarget.value)}
      />
    )
  const integer = mode === 'int'
  const min = integer ? -2147483648 : -3.4028234663852886e38
  const max = integer ? 2147483647 : 3.4028234663852886e38
  // Um argumento float pode ser menor que a precisão dos controles de posição.
  const write = (n: number) => change(integer ? Math.round(n) : n)
  return (
    <input
      type="number"
      aria-label={label}
      step={integer ? 1 : 'any'}
      min={min}
      max={max}
      value={text ?? String(argument ?? 0)}
      onChange={(ev) => {
        const n = ev.currentTarget.valueAsNumber
        setText(ev.currentTarget.value)
        if (n >= min && n <= max) write(n)
      }}
      onBlur={(ev) => {
        const n = ev.currentTarget.valueAsNumber
        if (text !== undefined && Number.isFinite(n)) write(Math.max(min, Math.min(n, max)))
        setText(undefined)
      }}
      onKeyDown={(ev) => {
        if (ev.key === 'Enter') ev.currentTarget.blur()
      }}
    />
  )
}

type ListProps = Omit<Props, 'fields'> & { field: ScriptEvent; source: string; options: Options }

function EventList({
  field,
  source,
  scene,
  options,
  part,
  modify,
  display,
  metadata,
  nativeMethods,
  trigger,
}: ListProps) {
  const [open, expand] = useState(true)
  const [drag, setDrag] = useState<number>()
  const [over, setOver] = useState<number>()
  const rows = part.events && Object.hasOwn(part.events, source) ? part.events[source] : []
  const title = display(field.name)
  const args = signature(field.parameters)
  const save = (next: EventBinding[], key = '') =>
    modify((c) => {
      // O nome antigo continua válido até a primeira edição efetiva deste evento.
      const events = { ...c.events, [field.name]: next }
      if (source !== field.name) delete events[source]
      if (!next.length) delete events[field.name]
      if (Object.keys(events).length) c.events = events
      else delete c.events
    }, key)
  const copy = useSyncExternalStore(subscribe, snapshot)
  const compatible = (entry: EventBinding) => {
    if (entry.mode === 'dynamic' && !same(copy!.signature, field.parameters)) return false
    if (entry.mode === 'GameObject' && entry.argument && !options.has(String(entry.argument))) return false
    const target = scene.entities.find((o) => o.id === entry.target)
    if (!entry.method) return !entry.target || !!target
    if (!target) return false
    const required = entry.mode === 'dynamic' ? field.parameters : entry.mode === 'void' ? [] : [entry.mode]
    return eventMethods(target, metadata, nativeMethods, scene)
      .find((g) => g.component === entry.component)
      ?.methods.some((method) => entry.method === method.name && same(method.parameters, required))
  }
  const actions: Entry[] = [
    {
      label: 'Copiar chamadas',
      disabled: !rows.length,
      action: () => {
        copied = { scene: scene.id, signature: [...field.parameters], rows: rows.map((r) => ({ ...r })) }
        observers.forEach((notify) => notify())
      },
    },
    {
      label: 'Colar no fim',
      disabled:
        !copy ||
        scene.id !== copy.scene ||
        rows.length + copy.rows.length > limit ||
        !copy.rows.every(compatible),
      action: () => {
        if (!copy) return
        expand(true)
        save([...rows, ...copy.rows.map((r) => ({ ...r }))])
      },
    },
    '-',
    {
      label: 'Desligar todas',
      disabled: !rows.some((r) => r.state !== 'Off'),
      action: () => save(rows.map((r) => ({ ...r, state: 'Off' }))),
    },
    {
      label: 'Ativar desligadas na partida',
      disabled: !rows.some((r) => r.state === 'Off'),
      action: () => save(rows.map((r) => (r.state === 'Off' ? { ...r, state: 'RuntimeOnly' } : r))),
    },
  ]
  const move = (from: number, to: number) => {
    if (to < 0 || to >= rows.length || from === to) return
    const next = rows.slice()
    next.splice(to, 0, ...next.splice(from, 1))
    save(next)
  }
  const endDrag = () => {
    setDrag(undefined)
    setOver(undefined)
  }
  return (
    <div className="cs-property">
      {field.header && <b className="cs-field-title">{field.header}</b>}
      <div className="cs-event" role="group" aria-label={title + ' ' + args}>
        <div className="cs-event-head">
          <button
            type="button"
            aria-expanded={open}
            onClick={() => expand(!open)}
            title={field.tooltip || field.name + ' ' + args}
          >
            {open ? <ChevronDown size={13} /> : <ChevronRight size={13} />}
            <span>
              {title} <span>{args}</span>
            </span>
          </button>
          <span className="cs-event-count">{rows.length}</span>
          <button
            type="button"
            className="icon"
            title="Opções do evento"
            aria-label={'Opções de ' + title}
            {...trigger(part.id + '.' + field.name + '.actions', actions, false, true)}
          >
            <EllipsisVertical size={13} />
          </button>
          <Icon
            title={'Limpar chamadas de ' + title}
            icon={RotateCcw}
            size={12}
            disabled={!rows.length}
            onClick={() => save([])}
          />
        </div>
        {open && (
          <>
            {!rows.length && <div className="cs-empty-event">Nenhuma chamada</div>}
            {rows.map((row, i) => {
              const target = scene.entities.find((e) => e.id === row.target)
              const methods = target ? eventMethods(target, metadata, nativeMethods, scene) : []
              const group = methods.find((g) => g.component === row.component)
              const required =
                row.mode === 'dynamic' ? field.parameters : row.mode === 'void' ? [] : [row.mode]
              const found = group?.methods.some((m) => m.name === row.method && same(m.parameters, required))
              const missing =
                row.target && !target
                  ? 'Objeto ausente · ' + row.target
                  : row.method && !found
                    ? 'Função ausente · ' + row.method + signature(required)
                    : row.mode === 'GameObject' && row.argument && !options.has(String(row.argument))
                      ? 'Objeto do argumento ausente'
                      : ''
              const method = !row.method
                ? 'Sem função'
                : (group ? group.label + '.' : '') + member(row.method)
              const suffix = ' ' + (i + 1) + ' de ' + title
              const change = (binding: EventBinding, group = '') => {
                const next = rows.slice()
                next[i] = binding
                save(next, group)
              }
              const retarget = (id: string) => {
                if (id === row.target) return
                const next = scene.entities.find((e) => e.id === id)
                if (next && found) {
                  const script = target?.components?.find((c) => c.id === row.component)?.script
                  const sameScript = script ? next.components?.filter((c) => c.script === script) : undefined
                  const component = sameScript?.length === 1 ? sameScript[0].id : row.component
                  if (
                    eventMethods(next, metadata, nativeMethods, scene).some(
                      (g) =>
                        g.component === component &&
                        g.methods.some((m) => m.name === row.method && same(m.parameters, required)),
                    )
                  )
                    return change({ ...row, target: id, component })
                }
                change(empty(id, row.state))
              }
              return (
                <div
                  className={
                    'cs-listener' +
                    (row.state === 'Off' ? ' off' : '') +
                    (over === i && drag !== undefined && drag !== i
                      ? drag > i
                        ? ' over-top'
                        : ' over-bottom'
                      : '')
                  }
                  key={i}
                  role="group"
                  aria-label={'Chamada' + suffix}
                  onDragOver={(ev) => {
                    if (drag === undefined) return
                    ev.preventDefault()
                    ev.dataTransfer.dropEffect = 'move'
                    setOver(i)
                  }}
                  onDrop={(ev) => {
                    if (drag === undefined) return
                    ev.preventDefault()
                    ev.stopPropagation()
                    move(drag, i)
                    endDrag()
                  }}
                >
                  <span
                    className="cs-listener-grip"
                    title="Arraste para reordenar"
                    draggable={rows.length > 1}
                    onDragStart={(ev) => {
                      ev.dataTransfer.effectAllowed = 'move'
                      ev.dataTransfer.setData('somnium/event-listener', String(i))
                      setDrag(i)
                    }}
                    onDragEnd={endDrag}
                  >
                    <GripVertical size={14} />
                  </span>
                  <div className="cs-callback">
                    <select
                      aria-label={'Estado' + suffix}
                      value={row.state}
                      onChange={(ev) =>
                        change({ ...row, state: ev.currentTarget.value as EventBinding['state'] })
                      }
                    >
                      <option value="Off">Desativado</option>
                      <option value="EditorAndRuntime">Editor e execução</option>
                      <option value="RuntimeOnly">Só execução</option>
                    </select>
                    <button
                      type="button"
                      className="cs-function"
                      disabled={!target}
                      aria-label={'Função' + suffix}
                      title={row.method ? method + signature(required) : 'Escolha o objeto e a função'}
                      {...trigger(
                        part.id + '.' + field.name + '.' + i,
                        methodMenu(methods, field.parameters, row, change),
                      )}
                    >
                      <span>{method}</span>
                      <ChevronDown size={12} />
                    </button>
                    <ObjectField
                      label={'Objeto' + suffix}
                      options={options}
                      value={row.target}
                      change={retarget}
                    />
                    <Argument
                      key={row.mode}
                      row={row}
                      label={'Argumento' + suffix}
                      options={options}
                      change={(argument) => {
                        if (argument !== row.argument)
                          change(
                            { ...row, argument },
                            ['string', 'int', 'float'].includes(row.mode)
                              ? 'event.' + field.name + '.' + i
                              : '',
                          )
                      }}
                    />
                  </div>
                  <div className="cs-listener-actions">
                    <Icon
                      icon={ArrowUp}
                      size={12}
                      title={'Subir chamada' + suffix}
                      disabled={!i}
                      onClick={() => move(i, i - 1)}
                    />
                    <Icon
                      icon={ArrowDown}
                      size={12}
                      title={'Descer chamada' + suffix}
                      disabled={i === rows.length - 1}
                      onClick={() => move(i, i + 1)}
                    />
                    <Icon
                      icon={Copy}
                      size={12}
                      title={'Duplicar chamada' + suffix}
                      disabled={rows.length >= limit}
                      onClick={() => save([...rows.slice(0, i + 1), { ...row }, ...rows.slice(i + 1)])}
                    />
                    <Icon
                      icon={Minus}
                      size={13}
                      title={'Remover chamada' + suffix}
                      onClick={() => save(rows.filter((_, at) => at !== i))}
                    />
                  </div>
                  {missing && (
                    <span className="cs-event-warning" role="status">
                      <TriangleAlert size={12} />
                      {missing}
                    </span>
                  )}
                </div>
              )
            })}
            <div className="cs-event-foot">
              <button
                type="button"
                disabled={rows.length >= limit}
                aria-label={'Adicionar chamada a ' + title}
                onClick={() => save([...rows, empty()])}
              >
                <Plus size={13} />
                Adicionar chamada
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  )
}

export function ScriptEvents(props: Props) {
  const { fields, part, scene } = props
  if (!fields?.length && !part.events) return null
  const options = objectNames(scene)
  const remaining = new Set(Object.keys(part.events ?? {}))
  for (const key of props.hiddenEvents ?? []) remaining.delete(key)
  const names = new Set(fields?.map((f) => f.name))
  const lists = fields?.map((field) => {
    const source = remaining.has(field.name)
      ? field.name
      : (field.aliases?.find((a) => !names.has(a) && remaining.has(a)) ?? field.name)
    remaining.delete(source)
    return <EventList key={field.name} {...props} field={field} source={source} options={options} />
  })
  return (
    <>
      {lists}
      {Array.from(remaining, (name) => (
        <span className="cs-event-warning" key={name}>
          <TriangleAlert size={12} />
          Evento {name} indisponível. Chamadas preservadas.
        </span>
      ))}
    </>
  )
}
