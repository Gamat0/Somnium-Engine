import { CodeXml, FilePenLine, RotateCcw, X } from 'lucide-react'
import { useLayoutEffect, useRef, useState } from 'react'
import { maxScriptText } from '../engine/model'
import type { CSharpComponent, CSharpValue, Entity, Scene, Project } from '../engine/model'
import type { ScriptField } from '../engine/managed'
import { resetScriptEvents, type ActionMenu } from './inspector-actions'
import { InspectorVector } from './inspector-controls'
import { ScriptEvents } from './csharp-events'
import { useMenus } from './menu'
import type { Scripts } from './csharp'
import { Color, Field, Icon, Section, Select } from './ui'

function checkPaste(ev: React.ClipboardEvent<HTMLTextAreaElement | HTMLInputElement>) {
  const el = ev.currentTarget
  const text = ev.clipboardData.getData('text/plain').replace(/\r\n?/g, '\n')
  const selected = (el.selectionEnd ?? 0) - (el.selectionStart ?? 0)
  if (el.value.length + text.length - selected <= maxScriptText) return
  ev.preventDefault()
  el.setCustomValidity('O campo aceita até 65.536 unidades de texto UTF-16.')
  el.reportValidity()
  el.setCustomValidity('')
}

const display = (name: string) =>
  name
    .replace(/^_+/, '')
    .replace(/_/g, ' ')
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/^./, (s) => s.toUpperCase())
function inputColor(v: CSharpValue) {
  if (typeof v === 'string' && /^#[a-f\d]{6}/i.test(v)) return v.slice(0, 7)
  if (Array.isArray(v))
    return (
      '#' +
      v
        .slice(0, 3)
        .map((n) =>
          Math.max(0, Math.min(255, Math.round(n * 255)))
            .toString(16)
            .padStart(2, '0'),
        )
        .join('')
    )
  return '#000000'
}
function ScriptText({
  field,
  value,
  override,
  change,
}: {
  field: ScriptField
  value: string
  override?: CSharpValue
  change: (value?: CSharpValue) => void
}) {
  const input = useRef<HTMLTextAreaElement>(null)
  const initial = useRef(override)
  const area = field.minLines != null
  const lines = Math.max(1, Math.min(12, field.minLines ?? field.lines ?? 3))
  const max = area ? Math.max(lines, Math.min(12, field.maxLines ?? lines)) : lines
  const label = display(field.name)
  useLayoutEffect(() => {
    const el = input.current
    if (!el || !area || lines === max) return
    let width = el.offsetWidth
    const fit = () => {
      const scroll = el.scrollTop
      el.style.height = 'auto'
      el.style.height = el.scrollHeight + (el.offsetHeight - el.clientHeight) + 'px'
      el.scrollTop = scroll
    }
    fit()
    // O divisor do Inspetor altera o número de quebras mesmo sem edição.
    const observer = new ResizeObserver(() => {
      if (el.offsetWidth === width) return
      width = el.offsetWidth
      fit()
    })
    observer.observe(el)
    return () => {
      observer.disconnect()
      el.style.removeProperty('height')
    }
  }, [value, area, lines, max])
  return (
    <label className={area ? 'field cs-area' : 'field cs-multiline'} title={field.tooltip}>
      <span>{label}</span>
      <textarea
        ref={input}
        aria-label={label}
        value={value}
        rows={lines}
        style={{ maxHeight: 'calc(' + max + 'lh + 8px)' }}
        wrap={area ? 'soft' : 'off'}
        maxLength={maxScriptText}
        onFocus={() => (initial.current = override)}
        onChange={(ev) => change(ev.currentTarget.value)}
        onPaste={checkPaste}
        onKeyDown={(ev) => {
          if (ev.nativeEvent.isComposing) return
          if (ev.key === 'Escape') {
            ev.preventDefault()
            ev.stopPropagation()
            change(initial.current)
            ev.currentTarget.blur()
          } else if (ev.key === 'Enter' && (ev.ctrlKey || ev.metaKey)) {
            ev.preventDefault()
            ev.currentTarget.blur()
          }
        }}
      />
    </label>
  )
}
function ScriptInput({
  f,
  part,
  scene,
  change,
}: {
  f: ScriptField
  part: CSharpComponent
  scene: Scene
  change: (value?: CSharpValue) => void
}) {
  const label = display(f.name)
  const override = Object.hasOwn(part.values, f.name) ? part.values[f.name] : undefined
  const v = override ?? f.initial ?? (f.kind === 'string' || f.kind === 'GameObject' ? '' : 0)
  if (f.kind === 'Vector3' || f.kind === 'Vector2') {
    const numbers = Array.isArray(v) ? v : []
    const value = Array.from({ length: f.kind === 'Vector2' ? 2 : 3 }, (_, i) => numbers[i] ?? 0)
    return <InspectorVector label={label} title={f.tooltip} value={value} change={change} />
  }
  if (f.kind === 'Color') return <Color label={label} value={inputColor(v)} change={change} />
  if (f.kind === 'GameObject')
    return (
      <Field label={label} title={f.tooltip}>
        <Select
          label={label}
          value={typeof v === 'string' ? v : ''}
          options={[['', 'Nenhum'], ...scene.entities.map((e) => [e.id, e.name] as [string, string])]}
          change={change}
        />
      </Field>
    )
  if (f.kind === 'bool')
    return (
      <Field label={label} title={f.tooltip}>
        <input type="checkbox" checked={v === true} onChange={(ev) => change(ev.currentTarget.checked)} />
      </Field>
    )
  if (f.kind === 'string' && (f.minLines != null || f.lines != null || /[\r\n]/.test(String(v))))
    return <ScriptText field={f} value={String(v)} override={override} change={change} />
  if (f.kind === 'string')
    return (
      <Field label={label} title={f.tooltip}>
        <input
          value={String(v)}
          maxLength={maxScriptText}
          onPaste={checkPaste}
          onChange={(ev) => change(ev.currentTarget.value)}
        />
      </Field>
    )
  return <ScriptNumber f={f} value={typeof v === 'number' ? v : 0} change={change} />
}

function ScriptNumber({ f, value, change }: { f: ScriptField; value: number; change: (n: number) => void }) {
  const [draft, edit] = useState<string>()
  const [invalid, warn] = useState(false)
  const label = display(f.name)
  const integer = f.kind === 'int'
  const bound = f.kind === 'float' ? 3.4028234663852886e38 : Number.MAX_VALUE
  const min = integer
    ? Math.max(-2147483648, Math.ceil(f.min ?? -Infinity))
    : Math.max(-bound, f.min ?? -Infinity)
  const max = integer
    ? Math.min(2147483647, Math.floor(f.max ?? Infinity))
    : Math.min(bound, f.max ?? Infinity)
  const valid = (n: number) => n >= min && n <= max && (!integer || Number.isInteger(n))
  const apply = (n: number) => {
    if (valid(n)) {
      change(n)
      warn(false)
    }
  }
  return (
    <Field label={label} title={f.tooltip}>
      <span className="cs-number">
        {f.min != null && f.max != null && f.min < f.max && (
          <input
            type="range"
            aria-label={label + ' controle deslizante'}
            min={min}
            max={max}
            step={f.kind === 'int' ? 1 : 'any'}
            value={value}
            onChange={(ev) => apply(ev.currentTarget.valueAsNumber)}
          />
        )}
        <input
          type="number"
          aria-label={label}
          aria-invalid={invalid}
          min={min}
          max={max}
          step={integer ? 1 : 'any'}
          value={draft ?? String(value)}
          onChange={(ev) => {
            edit(ev.currentTarget.value)
            apply(ev.currentTarget.valueAsNumber)
          }}
          onKeyDown={(ev) => {
            if (ev.key === 'Enter') ev.currentTarget.blur()
            if (ev.key === 'Escape') {
              edit(undefined)
              warn(false)
            }
          }}
          onBlur={(ev) => {
            if (draft !== undefined) warn(!valid(ev.currentTarget.valueAsNumber))
            edit(undefined)
          }}
        />
        {invalid && (
          <small role="alert" className="err">
            Valor incompatível com {f.kind}. Último valor válido preservado.
          </small>
        )}
      </span>
    </Field>
  )
}
export function ScriptComponents({
  cs,
  e,
  s,
  p,
  mutate,
  menu,
}: {
  cs: Scripts
  e: Entity
  s: Scene
  p: Project
  menu?: ActionMenu
  mutate: (fn: (x: Entity) => void, group?: string) => void
}) {
  const functions = useMenus()
  return (
    <>
      {e.components?.map((part, index) => {
        const file = p.scripts.find((x) => x.id === part.script)
        const info = cs.metadata(part.script)
        const name = info?.name ?? file?.name.replace(/\.cs$/, '') ?? 'Ausente'
        const modify = (fn: (c: CSharpComponent) => void, key = '') =>
          mutate((obj) => fn(obj.components![index]), key && 'cs.' + part.id + '.' + key)
        return (
          <Section
            key={part.id}
            title={name + ' (C#)'}
            menu={menu?.(part, info)}
            icon={CodeXml}
            action={
              <>
                <Icon
                  icon={RotateCcw}
                  size={13}
                  title="Restaurar valores do script"
                  disabled={!info}
                  onClick={() =>
                    modify((c) => {
                      for (const field of info?.fields ?? [])
                        if (field.kind !== 'GameObject') delete c.values[field.name]
                      if (info) resetScriptEvents(c, info)
                    })
                  }
                />
                <Icon
                  icon={X}
                  size={14}
                  title={'Remover componente ' + name}
                  onClick={() =>
                    mutate((o) => {
                      o.components!.splice(index, 1)
                    })
                  }
                />
              </>
            }
          >
            <div className="row">
              <input
                aria-label={'Ativar ' + name}
                type="checkbox"
                checked={part.enabled}
                onChange={(ev) =>
                  modify((c) => {
                    c.enabled = ev.target.checked
                  })
                }
              />
              <button className="btn cs-asset" title="Editar código C#" onClick={() => cs.open(part.script)}>
                <FilePenLine />
                {file?.name ?? 'Script ausente'}
              </button>
            </div>
            {!info && (
              <small>
                {cs.status === 'Compilado' ? 'Defina uma classe que herde de SomniumBehaviour.' : cs.status}
              </small>
            )}
            {info?.fields.map((field) => (
              <div
                className="cs-property"
                key={field.name}
                title={field.tooltip ?? field.name}
                style={
                  field.space
                    ? { paddingTop: Math.round(Math.min(128, Math.max(0, field.space))) }
                    : undefined
                }
              >
                {field.header && <b className="cs-field-title">{field.header}</b>}
                <ScriptInput
                  f={field}
                  part={part}
                  scene={s}
                  change={(value) =>
                    modify((c) => {
                      if (value === undefined) delete c.values[field.name]
                      else c.values[field.name] = value
                    }, field.name)
                  }
                />
                {field.initial === null && !Object.hasOwn(part.values, field.name) && (
                  <small>Valor calculado pelo script ao iniciar.</small>
                )}
              </div>
            ))}
            <ScriptEvents
              part={part}
              fields={info?.events}
              hiddenEvents={info?.hiddenEvents}
              nativeMethods={info?.nativeMethods}
              scene={s}
              metadata={cs.metadata}
              modify={modify}
              display={display}
              trigger={functions.trigger}
            />
          </Section>
        )
      })}
      {functions.element}
    </>
  )
}
