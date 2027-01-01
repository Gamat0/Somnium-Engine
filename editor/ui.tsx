import React, { useEffect, useRef, useState } from 'react'
import { X, Check, AlertCircle, ChevronDown, ChevronRight, EllipsisVertical } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { Vec } from '../engine/model'

export type Notice = (text: string, error?: boolean) => void
export function useToast() {
  const [toast, set] = useState<{ s: string; error: boolean } | null>(null)
  useEffect(() => {
    if (toast) {
      const token = setTimeout(() => set(null), toast.error ? 10000 : 3200)
      return () => clearTimeout(token)
    }
  }, [toast])
  const notify: Notice = (s, error = false) => set({ s, error })
  return {
    notify,
    toast: toast && (
      <div className={'toast' + (toast.error ? ' error' : '')} role="status">
        {toast.error ? <AlertCircle /> : <Check />}
        <span>{toast.s}</span>
        <Icon icon={X} title="Fechar aviso" onClick={() => set(null)} />
      </div>
    ),
  }
}
export function Icon({
  title,
  icon: Glyph,
  active,
  size = 16,
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement> & {
  icon: LucideIcon
  title: string
  active?: boolean
  size?: number
}) {
  return (
    <button
      type="button"
      title={title}
      aria-label={title}
      {...props}
      className={'icon ' + (active ? 'active ' : '') + (props.className || '')}
    >
      <Glyph size={size} />
    </button>
  )
}
export function Modal({
  title,
  close,
  children,
  wide = '',
  actions,
}: {
  title: string
  close: () => void
  children: React.ReactNode
  wide?: string
  actions?: React.ReactNode
}) {
  const dlg = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const d = dlg.current!
    d.showModal()
    return () => d.close()
  }, [])
  return (
    <dialog
      ref={dlg}
      className={wide}
      aria-label={title}
      onCancel={(e) => {
        e.preventDefault()
        close()
      }}
      onMouseDown={(e) => {
        if (e.target === e.currentTarget && e.clientX < e.currentTarget.getBoundingClientRect().left) close()
      }}
    >
      <header>
        <h2>{title}</h2>
        <Icon icon={X} title="Fechar" onClick={close} size={18} />
      </header>
      <div className="modal-body">{children}</div>
      {actions && <footer>{actions}</footer>}
    </dialog>
  )
}
export function Section({
  title,
  menu,
  icon: Glyph,
  children,
  action,
  initial = true,
}: {
  title: string
  icon?: LucideIcon
  children: React.ReactNode
  action?: React.ReactNode
  menu?: React.MouseEventHandler
  initial?: boolean
}) {
  const [open, toggle] = useState(initial)
  return (
    <section className="fold">
      <header onContextMenu={menu}>
        <button onClick={() => toggle(!open)} aria-expanded={open}>
          {open ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
          {Glyph && <Glyph size={15} />} {menu ? <span>{title}</span> : title}
        </button>
        {action}
        {menu && (
          <Icon
            title={'Opções de ' + title}
            aria-haspopup="menu"
            icon={EllipsisVertical}
            size={15}
            onClick={(ev) => {
              if (ev.detail) {
                menu(ev)
                return
              }
              const r = ev.currentTarget.getBoundingClientRect()
              ev.currentTarget.dispatchEvent(
                new MouseEvent('contextmenu', {
                  bubbles: true,
                  cancelable: true,
                  clientX: r.right,
                  clientY: r.bottom,
                }),
              )
            }}
          />
        )}
      </header>
      {open && <div className="fields">{children}</div>}
    </section>
  )
}
export function Field({
  label,
  children,
  title,
}: {
  label: string
  children: React.ReactNode
  title?: string
}) {
  return (
    <label className="field" title={title}>
      <span>{label}</span>
      {children}
    </label>
  )
}
export function Num({
  value,
  change,
  label,
  min = -1000000,
  max = 1000000,
  step = 0.1,
  precision = 4,
  mixed,
}: {
  mixed?: boolean
  value: number
  change: (n: number) => void
  label?: string
  min?: number
  max?: number
  step?: number
  precision?: number
}) {
  const [text, set] = useState<string>()
  return (
    <input
      type="number"
      aria-label={label}
      min={min}
      max={max}
      step={step}
      placeholder={mixed ? '—' : undefined}
      value={text ?? (mixed ? '' : Number(value.toFixed(precision)))}
      onChange={(e) => {
        const v = e.target.valueAsNumber
        set(e.target.value)
        if (Number.isFinite(v) && v >= min && v <= max) change(v)
      }}
      onBlur={() => {
        if (text !== undefined && text !== '' && Number.isFinite(Number(text)))
          change(Math.max(min, Math.min(max, Number(text))))
        set(undefined)
      }}
      onKeyDown={(e) => {
        if (e.key === 'Enter') e.currentTarget.blur()
      }}
    />
  )
}
export function Vector({ label, value, change }: { label: string; value: Vec; change: (v: Vec) => void }) {
  return (
    <div className="field vector">
      <span>{label}</span>
      <div>
        {value.map((n, i) => (
          <label key={i} className={'axis axis' + i}>
            <b>{'XYZ'[i]}</b>
            <Num
              label={label + ' ' + 'XYZ'[i]}
              value={n}
              change={(x) => {
                const v: Vec = [...value]
                v[i] = x
                change(v)
              }}
            />
          </label>
        ))}
      </div>
    </div>
  )
}
export function Color({
  label,
  value,
  change,
}: {
  label: string
  value: string
  change: (v: string) => void
}) {
  return (
    <Field label={label}>
      <span className="paint">
        <input type="color" aria-label={label} value={value} onChange={(e) => change(e.target.value)} />
        <code>{value.toUpperCase()}</code>
      </span>
    </Field>
  )
}
export function Select({
  value,
  options,
  change,
  label,
}: {
  value: string
  options: [string, string][]
  change: (v: string) => void
  label?: string
}) {
  return (
    <select value={value} aria-label={label} onChange={(e) => change(e.target.value)}>
      {options.map(([v, l]) => (
        <option key={v} value={v}>
          {l}
        </option>
      ))}
    </select>
  )
}
export function textError(e: unknown) {
  return e instanceof Error ? e.message : String(e)
}
export const isTyping = (el: EventTarget | null) =>
  el instanceof HTMLElement &&
  (el.isContentEditable ||
    el.closest('.cm-editor') !== null ||
    ['TEXTAREA', 'INPUT', 'SELECT'].includes(el.tagName))
