// SPDX-License-Identifier: MIT
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { Check, ChevronRight } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'

export type Command = {
  label: string
  icon?: LucideIcon
  shortcut?: string
  checked?: boolean
  disabled?: boolean
  danger?: boolean
  action?: () => void
  children?: Entry[]
}
export type Entry = Command | '-'
export type Popup = (event: React.MouseEvent, items: Entry[]) => void
type Position = { x: number; y: number; left?: number; above?: number }
interface MenuState extends Position {
  name: string
  items: Entry[]
  origin: HTMLElement | null
}
const focusable = (el: HTMLElement) =>
  Array.from(el.querySelectorAll<HTMLButtonElement>(':scope > button:enabled'))

// As camadas são irmãs. Um submenu pode cruzar a borda de um painel rolável.
function Layer({
  name,
  items,
  x,
  y,
  left,
  above,
  close,
  parent,
}: Omit<MenuState, 'origin'> & {
  close: () => void
  parent?: () => void
}) {
  const ref = useRef<HTMLDivElement>(null)
  const [child, open] = useState<{ index: number; at: Position; origin: HTMLButtonElement }>()
  useLayoutEffect(() => {
    const el = ref.current!
    const w = el.offsetWidth,
      h = el.offsetHeight
    const proposedX = x + w > innerWidth - 4 && left !== undefined ? left - w : x
    const proposedY = y + h > innerHeight - 4 && above !== undefined ? above - h : y
    el.style.left = Math.max(4, Math.min(proposedX, innerWidth - w - 4)) + 'px'
    el.style.top = Math.max(4, Math.min(proposedY, innerHeight - h - 4)) + 'px'
    ;(focusable(el)[0] ?? el).focus({ preventScroll: true })
  }, [x, y, left, above])
  function branch(i: number, btn: HTMLButtonElement) {
    if (i === child?.index) return
    const item = items[i]
    if (item === '-' || !item.children || item.disabled) {
      open(undefined)
      return
    }
    const pos = btn.getBoundingClientRect()
    open({ index: i, at: { x: pos.right + 2, left: pos.left - 2, y: pos.top - 4 }, origin: btn })
  }
  function move(ev: React.KeyboardEvent<HTMLDivElement>) {
    const el = ref.current!,
      buttons = focusable(el),
      current = document.activeElement as HTMLButtonElement
    const index = buttons.indexOf(current)
    if (ev.key === 'Escape' || (ev.key === 'ArrowLeft' && parent)) (parent ?? close)()
    else if (
      ev.key === 'ArrowRight' &&
      current.dataset.index !== undefined &&
      current.hasAttribute('aria-haspopup')
    )
      branch(+current.dataset.index, current)
    else if (['End', 'Home', 'ArrowDown', 'ArrowUp'].includes(ev.key)) {
      open(undefined)
      buttons[
        ev.key === 'Home'
          ? 0
          : ev.key === 'End'
            ? buttons.length - 1
            : (index + (ev.key === 'ArrowUp' ? -1 : 1) + buttons.length) % buttons.length
      ]?.focus()
    } else if (ev.key === 'Tab') {
      close()
      return
    } else return
    ev.stopPropagation()
    ev.preventDefault()
  }
  const selected = child && items[child.index]
  return (
    <>
      <div
        className="command-menu"
        ref={ref}
        tabIndex={-1}
        role="menu"
        aria-label={name}
        onKeyDown={move}
        onScroll={() => open(undefined)}
        onContextMenu={(ev) => ev.preventDefault()}
      >
        {items.map((v, i) => {
          if (v === '-') return <hr key={i} />
          const Glyph = v.checked ? Check : v.icon
          return (
            <button
              role="menuitem"
              type="button"
              key={i}
              data-index={i}
              aria-label={v.label}
              disabled={v.disabled}
              aria-haspopup={v.children ? 'menu' : undefined}
              aria-expanded={v.children ? i === child?.index : undefined}
              className={(i === child?.index ? 'branch ' : '') + (v.danger ? 'err' : '')}
              onPointerEnter={(ev) => {
                if (!v.disabled) ev.currentTarget.focus({ preventScroll: true })
                branch(i, ev.currentTarget)
              }}
              onClick={(ev) => {
                if (v.children) {
                  branch(i, ev.currentTarget)
                  return
                }
                close()
                v.action?.()
              }}
            >
              <span className="menu-glyph">{Glyph && <Glyph size={14} />}</span>
              <span>{v.label}</span>
              <kbd>{v.shortcut}</kbd>
              {v.children && <ChevronRight size={13} />}
            </button>
          )
        })}
      </div>
      {child && selected && selected !== '-' && selected.children && (
        <Layer
          key={child.index}
          name={selected.label}
          items={selected.children}
          {...child.at}
          close={close}
          parent={() => {
            child.origin.focus()
            open(undefined)
          }}
        />
      )}
    </>
  )
}

export function useMenus() {
  const [menu, set] = useState<MenuState>()
  function close() {
    set(undefined)
    menu?.origin?.focus({ preventScroll: true })
  }
  const popup: Popup = (ev, items) => {
    ev.preventDefault()
    ev.stopPropagation()
    set({ x: ev.clientX, y: ev.clientY, name: 'Ações', items, origin: ev.currentTarget as HTMLElement })
  }
  function show(button: HTMLElement, name: string, items: Entry[], right = false) {
    const pos = button.getBoundingClientRect()
    set({
      name,
      items,
      origin: button,
      x: right ? innerWidth : pos.left,
      left: right ? pos.right : undefined,
      y: pos.bottom + 1,
      above: pos.top - 1,
    })
  }
  function trigger(name: string, items: Entry[], bar = false, right = false) {
    return {
      'aria-haspopup': 'menu' as const,
      'aria-expanded': menu?.name === name,
      'data-opens-menu': name,
      onClick: (ev: React.MouseEvent<HTMLButtonElement>) =>
        menu?.name === name ? close() : show(ev.currentTarget, name, items, right),
      onPointerEnter: (ev: React.PointerEvent<HTMLButtonElement>) => {
        if (bar && menu?.origin?.closest('.app-menu') && menu.name !== name)
          show(ev.currentTarget, name, items)
      },
      onKeyDown: (ev: React.KeyboardEvent<HTMLButtonElement>) => {
        if (ev.key === 'ArrowDown') {
          ev.preventDefault()
          show(ev.currentTarget, name, items, right)
        }
      },
    }
  }
  useEffect(() => {
    if (!menu) return
    const events = new AbortController(),
      opt = { signal: events.signal }
    window.addEventListener(
      'pointerdown',
      (ev) => {
        if (ev.target instanceof Element && !ev.target.closest('.command-menu,[data-opens-menu]'))
          set(undefined)
      },
      { ...opt, capture: true },
    )
    window.addEventListener(
      'keydown',
      (ev) => {
        if (ev.key === 'Escape') {
          ev.preventDefault()
          close()
          return
        }
        if (!['ArrowLeft', 'ArrowRight'].includes(ev.key)) return
        const buttons = Array.from(
          menu.origin?.closest('.app-menu')?.querySelectorAll<HTMLButtonElement>('button:enabled') ?? [],
        )
        const i = buttons.indexOf(menu.origin as HTMLButtonElement)
        if (i >= 0) {
          ev.preventDefault()
          buttons[(i + buttons.length + (ev.key === 'ArrowRight' ? 1 : -1)) % buttons.length].click()
        }
      },
      opt,
    )
    window.addEventListener('resize', () => set(undefined), opt)
    window.addEventListener('blur', () => set(undefined), opt)
    return () => events.abort()
  }, [menu])
  return {
    popup,
    trigger,
    open: !!menu,
    close,
    element: menu && <Layer key={menu.name} {...menu} close={close} />,
  }
}
