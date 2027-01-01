// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { Bookmark, Trash2 } from 'lucide-react'
import type { Scene } from '../engine/model'
import type { Panel } from './workspace-layout'
import { config } from './storage'
import { Icon, Modal } from './ui'
import type { Notice } from './ui'
import './selection-sets.css'

type Saved = { keys: readonly string[]; active: string; anchor: string }
type Profile = 'somnium' | 'unity'
const bindings: Record<Profile, Partial<Record<Panel, string>>> = {
  somnium: { scene: '1', camera: '2', project: '3', console: '4', csharp: '5' },
  unity: { scene: '1', camera: '2', inspector: '3', hierarchy: '4', project: '5', console: 'Shift+C' },
}
const slots = [1, 2, 3, 4, 5, 6, 7, 8, 9, 0]
const profileKey = 'editor.shortcutProfile'
const unavailable = 'Não foi possível acessar as preferências locais. Confira o armazenamento do navegador.'

function decode(raw: string | null): Saved | undefined {
  if (raw === null) return
  const item = JSON.parse(raw)
  if (
    !Array.isArray(item?.keys) ||
    !item.keys.length ||
    !item.keys.every((id: unknown) => typeof id === 'string' && id.length) ||
    new Set(item.keys).size !== item.keys.length ||
    !item.keys.includes(item.active) ||
    !item.keys.includes(item.anchor)
  )
    throw new Error('Conjunto inválido')
  return item
}

export function useSelectionSets(
  project: string,
  scene: Scene,
  current: Saved,
  restore: (selection: Saved) => void,
  notify: Notice,
) {
  const [profile, setProfile] = useState<Profile>(() =>
    config.read<string>(profileKey, 'somnium') === 'unity' ? 'unity' : 'somnium',
  )
  const [visible, show] = useState(false)
  const [pending, confirm] = useState<{ index: number; original: string; remove: boolean }>()
  const [, refresh] = useState(0)
  const [error, setError] = useState('')
  const unity = profile === 'unity'
  const mapping = bindings[profile]
  const key = (index: number) => 'somnium.selection.' + JSON.stringify([project, scene.id, index])
  const read = (index: number) => localStorage.getItem(key(index))
  function close() {
    show(false)
    confirm(undefined)
    setError('')
  }
  function fail(message: string) {
    if (visible || pending) setError(message)
    else notify(message, true)
  }
  function switchProfile(next: Profile) {
    try {
      config.set(profileKey, next)
      setProfile(next)
      setError('')
    } catch {
      fail(unavailable)
    }
  }
  function write(index: number, remove = false, original?: string) {
    if (!remove && !current.keys.length) return fail('Selecione ao menos um objeto antes de guardar.')
    try {
      const raw = read(index)
      if (original !== undefined && raw !== original) {
        confirm(undefined)
        show(true)
        return setError('O conjunto mudou em outra janela. Confira a seleção antes de continuar.')
      }
      if (raw !== null && original === undefined) {
        setError('')
        confirm({ index, original: raw, remove })
        return
      }
      if (remove) localStorage.removeItem(key(index))
      else localStorage.setItem(key(index), JSON.stringify(current))
      confirm(undefined)
      refresh((n) => n + 1)
      setError('')
      notify('Conjunto ' + index + (remove ? ' removido.' : ' guardado nesta cena.'))
    } catch {
      fail(unavailable)
    }
  }
  function load(index: number) {
    let saved
    try {
      saved = decode(read(index))
    } catch {
      return fail('Não foi possível ler o conjunto ' + index + '. Os dados foram mantidos.')
    }
    if (!saved) return fail('O conjunto ' + index + ' está vazio nesta cena.')
    const ids = new Set(scene.entities.map((o) => o.id))
    const keys = saved.keys.filter((id) => ids.has(id))
    if (!keys.length) return fail('Os objetos desse conjunto não estão mais nesta cena.')
    const active = ids.has(saved.active) ? saved.active : keys.at(-1)!
    restore({ keys, active, anchor: ids.has(saved.anchor) ? saved.anchor : active })
    close()
    const missing = saved.keys.length - keys.length
    if (missing) notify('Conjunto ' + index + ' recuperado parcialmente. Objetos ausentes: ' + missing + '.')
  }
  function keyboard(ev: KeyboardEvent, playing: boolean, open: (panel: Panel) => void) {
    if (ev.isComposing || ev.ctrlKey === ev.metaKey || ev.getModifierState('AltGraph')) return false
    const digit = /^Digit[0-9]$/.test(ev.code) ? ev.code.slice(-1) : /^[0-9]$/.test(ev.key) ? ev.key : ''
    if (unity && digit && ev.altKey !== ev.shiftKey && !playing) {
      if (!ev.repeat) (ev.altKey ? write : load)(Number(digit))
      return true
    }
    if (ev.altKey) return false
    const chord = (ev.shiftKey ? 'Shift+' : '') + (digit || ev.key.toUpperCase())
    const panel = (Object.keys(mapping) as Panel[]).find((p) => mapping[p] === chord)
    if (!panel || (playing && !['scene', 'camera', 'console'].includes(panel))) return false
    if (!ev.repeat) open(panel)
    return true
  }
  function palette() {
    if (pending) {
      const { index, remove, original } = pending
      const cancel = () => {
        confirm(undefined)
        setError('')
      }
      return (
        <Modal
          title={(remove ? 'Remover' : 'Substituir') + ' conjunto ' + index + '?'}
          close={cancel}
          actions={
            <>
              <button className="btn" onClick={cancel}>
                Cancelar
              </button>
              <button
                className={'btn ' + (remove ? 'danger' : 'primary')}
                onClick={() => write(index, remove, original)}
              >
                {remove ? 'Remover' : 'Substituir'}
              </button>
            </>
          }
        >
          {remove
            ? 'Os objetos continuarão na cena.'
            : 'A seleção atual ficará no lugar dos objetos guardados neste conjunto.'}
          {error && (
            <p role="alert" className="err">
              {error}
            </p>
          )}
        </Modal>
      )
    }
    if (!visible) return null
    const names = new Map(scene.entities.map((o) => [o.id, o.name]))
    return (
      <Modal title="Atalhos e conjuntos de seleção" wide="selection-sets" close={close}>
        <div className="profile-switch">
          <strong>Perfil de atalhos</strong>
          <button aria-pressed={!unity} onClick={() => switchProfile('somnium')}>
            Somnium
          </button>
          <button aria-pressed={unity} onClick={() => switchProfile('unity')}>
            Unity
          </button>
        </div>
        <p>
          {unity
            ? 'Ctrl+3 abre o Inspetor, Ctrl+4 a Hierarquia e Ctrl+5 o Projeto. Ctrl+Shift+C abre o Console.'
            : 'Ctrl+3 abre o Projeto, Ctrl+4 o Console e Ctrl+5 o editor C#.'}
        </p>
        <p>
          {unity
            ? 'Ctrl+I inverte a seleção e Ctrl+Shift+N cria um objeto vazio. A importação e os scripts ficam no menu Recursos.'
            : 'No perfil Unity, Ctrl+I e Ctrl+Shift+N passam a inverter a seleção e criar um objeto vazio.'}
        </p>
        <div className="set-title">
          <Bookmark size={15} />
          <strong>{scene.name}</strong>
          <span>Somente neste navegador</span>
        </div>
        <p>
          {unity
            ? 'Ctrl+Alt+número guarda a seleção. Ctrl+Shift+número recupera.'
            : 'Selecione objetos na Hierarquia ou na Cena e guarde o grupo em uma posição.'}
        </p>
        {error && (
          <p role="alert" className="err">
            {error}
          </p>
        )}
        {slots.map((index) => {
          let item,
            invalid = false
          try {
            item = decode(read(index))
          } catch {
            invalid = true
          }
          const label = item
            ? item.keys.map((id) => names.get(id) ?? '(ausente)').join(', ')
            : invalid
              ? 'Leitura indisponível'
              : 'Vazio'
          return (
            <div key={index} className="set-row">
              <kbd>{index}</kbd>
              <span title={label} className={item ? '' : 'set-vacant'}>
                {label}
              </span>
              <button
                className="set-action"
                disabled={!item}
                aria-label={'Recuperar conjunto ' + index}
                title={unity ? 'Ctrl+Shift+' + index : undefined}
                onClick={() => load(index)}
              >
                Recuperar
              </button>
              <button
                className="set-action"
                disabled={!current.keys.length}
                aria-label={'Guardar conjunto ' + index}
                title={unity ? 'Ctrl+Alt+' + index : undefined}
                onClick={() => write(index)}
              >
                Guardar
              </button>
              <Icon
                title={'Remover conjunto ' + index}
                icon={Trash2}
                disabled={!item && !invalid}
                onClick={() => write(index, true)}
              />
            </div>
          )
        })}
      </Modal>
    )
  }
  return {
    unity,
    shortcut: (p: Panel) => (mapping[p] ? 'Ctrl+' + mapping[p] : undefined),
    keyboard,
    open: () => show(true),
    modal: palette(),
  }
}
