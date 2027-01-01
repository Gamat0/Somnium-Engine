// SPDX-License-Identifier: MIT
import { useEffect, useRef, useState, useMemo } from 'react'
import {
  ArrowLeft,
  ArrowRight,
  Box,
  Boxes,
  ChevronDown,
  ChevronRight,
  CodeXml,
  Copy,
  FileMusic,
  Eye,
  ListFilter,
  FilePlus2,
  Folder,
  FolderOpen,
  Home,
  Image,
  Layers,
  LayoutGrid,
  List,
  Package,
  PanelLeft,
  PenLine,
  Plus,
  RotateCcw,
  Search,
  Trash2,
  Upload,
  X,
} from 'lucide-react'
import type { Asset, Material, Prefab, Project, Scene } from '../engine/model'
import type { Scripts } from './csharp'
import { config } from './storage'
import type { Entry, Popup } from './menu'
import { assetDrag, hierarchyDrag, scriptDrag } from './hierarchy-ops'
import { Icon, Modal } from './ui'
import { componentTerms, parseFilter, matchesTerms, token } from './browser-search'
import './browsers.css'
import { PrefabPreview } from './prefab-controls'
import { Palette } from 'lucide-react'
import { materialDrag } from './material-controls'
import type { Materials } from './material-controls'
import { MaterialPreview } from './material-preview'
import type { ProjectPrefabs } from './prefab-controls'

export type FolderKey = 'assets' | 'scenes' | 'prefabs' | 'scripts' | 'materials'
const directories = {
  scenes: ['Cenas', Layers],
  scripts: ['Scripts', CodeXml],
  prefabs: ['Prefabs', Package],
  materials: ['Materiais', Palette],
} as const
const keys = Object.keys(directories) as (keyof typeof directories)[]
const root = 'Recursos'
type FileItem = {
  id: string
  name: string
  folder: FolderKey
  asset?: Asset
  prefab?: Prefab
  material?: Material
}
type FilesProps = {
  scriptShortcut?: string
  reveal?: string
  p: Project
  s: Scene
  cs: Scripts
  folder: FolderKey
  navigate: (key: FolderKey) => void
  popup: Popup
  upload: (replacement?: string) => void
  use: (id: string) => void
  remove: (id: string) => void
  rename: (folder: FolderKey, id: string, name: string) => void
  newScene: () => void
  duplicate: (id: string) => void
  setStart: (id: string) => void
  prefab: (id: string) => void
  selected?: string
  prefabs: ProjectPrefabs
  materials: Materials
}

function FolderArt({ kind }: { kind: keyof typeof directories }) {
  const Glyph = directories[kind][1]
  return (
    <span className={'folder-art ' + kind}>
      <svg viewBox="0 0 64 54" fill="none" aria-hidden="true">
        <path fill="#8a96a5" d="M3 12V8c0-2 1.5-4 4-4h16c2 0 3 .5 4 1.4l5.7 4.7H56c3 0 5 1.5 5 4.4V41H3Z" />
        <rect x="7" y="13" width="50" height="23" rx="2" fill="#e3e9f0" />
        <path
          fill="currentColor"
          d="M2 21c-.1-2 1-4 3.5-4h53c2.5 0 3.7 2 3.5 4L60 46a4.5 4.5 0 0 1-4.5 4h-47A4.5 4.5 0 0 1 4 46Z"
        />
        <path stroke="#fff" strokeOpacity=".45" d="M3 19Q4 17.5 6 17.5H58Q60 17.5 61 19" />
      </svg>
      <Glyph aria-hidden="true" />
    </span>
  )
}
function Preview({ file, start, p, total }: { file: FileItem; start: boolean; p: Project; total: number }) {
  const { asset, folder } = file
  const Glyph =
    folder === 'scripts'
      ? CodeXml
      : folder === 'scenes'
        ? Layers
        : asset?.kind === 'audio'
          ? FileMusic
          : asset?.kind === 'model'
            ? Box
            : Package
  return (
    <div className={'file-preview ' + folder}>
      {file.material ? (
        <MaterialPreview value={file.material} image={p.assets.find((a) => a.id === file.material!.asset)} />
      ) : file.prefab ? (
        <PrefabPreview file={file.prefab} p={p} total={total} />
      ) : asset?.kind === 'image' ? (
        <img src={asset.data} loading="lazy" draggable={false} alt="" />
      ) : folder === 'scripts' ? (
        <div className="source-file">
          <span>C#</span>
        </div>
      ) : (
        <Glyph />
      )}
      {start && <Home className="initial-scene" aria-label="Cena inicial" />}
    </div>
  )
}

const kindName = (file: FileItem) =>
  file.folder === 'assets'
    ? file.asset?.kind === 'image'
      ? 'Imagem'
      : file.asset?.kind === 'audio'
        ? 'Áudio'
        : 'Modelo GLB'
    : file.folder === 'scripts'
      ? 'Script C#'
      : file.folder === 'scenes'
        ? 'Cena'
        : file.folder === 'materials'
          ? 'Material'
          : 'Prefab'
function Details({
  item,
  p,
  close,
  action,
  label,
}: {
  item: FileItem
  p: Project
  close: () => void
  action: () => void
  label: string
}) {
  const file = item.asset
  const [size, setSize] = useState('')
  const objects = item.prefab?.entities ?? p.scenes.find((s) => s.id === item.id)?.entities
  const script = p.scripts.find((s) => s.id === item.id)
  const uses = [...p.scenes, ...p.prefabs].flatMap((a) =>
    a.entities
      .filter(
        (o) =>
          [
            o.mesh?.material,
            o.mesh?.asset,
            o.mesh?.normalMap,
            o.mesh?.metalRoughMap,
            o.mesh?.occlusionMap,
            o.mesh?.emissionMap,
            o.ui?.asset,
            o.sound?.asset,
            o.prefab,
          ].includes(item.id) || o.components?.some((c) => c.script === item.id),
      )
      .map((o) => a.name + ' / ' + o.name),
  )
  for (const scene of p.scenes) if (scene.skyImage === item.id) uses.push(scene.name + ' / Skybox')
  return (
    <Modal
      title="Prévia do arquivo"
      wide="resource-details"
      close={close}
      actions={
        <>
          <button className="btn" onClick={close}>
            Fechar prévia
          </button>
          <button
            className="btn primary"
            onClick={() => {
              close()
              action()
            }}
          >
            {label}
          </button>
        </>
      }
    >
      <h3>{item.name}</h3>
      <p>
        {kindName(item)}
        {file &&
          ' · ' +
            Math.max(1, Math.round(((file.data.length - file.data.indexOf(',') - 1) * 0.75) / 1024)) +
            ' KiB'}
        {size && ' · ' + size}
      </p>
      {file?.kind === 'image' ? (
        <img
          alt={file.name}
          src={file.data}
          onLoad={(ev) =>
            setSize(ev.currentTarget.naturalWidth + ' × ' + ev.currentTarget.naturalHeight + ' px')
          }
        />
      ) : file?.kind === 'audio' ? (
        <audio controls src={file.data} />
      ) : script ? (
        <pre>
          {script.code.slice(0, 8000)}
          {script.code.length > 8000 ? '…' : ''}
        </pre>
      ) : item.material ? (
        <MaterialPreview
          value={item.material}
          image={p.assets.find((a) => a.id === item.material!.asset)}
          size={256}
        />
      ) : null}
      {objects && (
        <>
          <b>Objetos ({objects.length})</b>
          <ul>
            {objects.slice(0, 100).map((o) => (
              <li key={o.id}>
                {o.name}
                {o.tag && ' · ' + o.tag}
              </li>
            ))}
          </ul>
          {objects.length > 100 && <small>Primeiros 100 objetos</small>}
        </>
      )}
      {item.folder !== 'scenes' && (
        <>
          <b>Usos em cenas e prefabs ({uses.length})</b>
          <ul>
            {uses.slice(0, 100).map((name, i) => (
              <li key={i}>{name}</li>
            ))}
          </ul>
          {uses.length > 100 && <small>Primeiros 100 usos</small>}
        </>
      )}
    </Modal>
  )
}

export function Files({
  scriptShortcut,
  reveal,
  p,
  s,
  cs,
  folder,
  navigate,
  popup,
  upload,
  use,
  remove,
  rename,
  newScene,
  duplicate,
  setStart,
  prefab,
  prefabs,
  materials,
  selected,
}: FilesProps) {
  const [picked, pick] = useState(
    reveal || (folder === 'prefabs' ? prefabs.initial : folder === 'materials' ? materials.initial : ''),
  )
  const files = useRef<HTMLDivElement>(null)
  const [preview, view] = useState(false)
  useEffect(() => {
    if (picked) files.current?.querySelector('button.active')?.scrollIntoView({ block: 'nearest' })
  }, [picked])
  const [query, search] = useState('')
  const [type, filter] = useState('')
  const [collapsed, fold] = useState(false)
  const [hidden, hide] = useState(false)
  const [landing, mark] = useState(false)
  const [tiles, setTiles] = useState(() => {
    const size = config.read('studio.tileSize', 80)
    return Number.isInteger(size) && size >= 52 && size <= 126 ? size : 80
  })
  const [past, back] = useState<FolderKey[]>([]),
    [future, forward] = useState<FolderKey[]>([])
  const input = useRef<HTMLInputElement>(null)
  const all: FileItem[] = [
    ...p.assets.map((asset) => ({ id: asset.id, name: asset.name, asset, folder: 'assets' as const })),
    ...p.scenes.map((sc) => ({ id: sc.id, name: sc.name, folder: 'scenes' as const })),
    ...p.prefabs.map((f) => ({ id: f.id, name: f.name, prefab: f, folder: 'prefabs' as const })),
    ...p.materials.map((m) => ({ id: m.id, name: m.name, material: m, folder: 'materials' as const })),
    ...p.scripts.map((f) => ({ id: f.id, name: f.name, folder: 'scripts' as const })),
  ]
  const rootView = folder === 'assets',
    text = query.trim()
  const terms = useMemo(() => parseFilter(text), [text])
  const sources = useMemo(() => new Map(p.scripts.map((f) => [f.id, f.name])), [p.scripts])
  const searchGroups = useMemo(() => {
    const result = new Map<string, { tags: string[]; components: string[] }>()
    if (!terms.some((t) => t.field === 'tags' || t.field === 'components')) return result
    for (const group of [...p.scenes, ...p.prefabs])
      for (const o of group.entities) {
        const c = componentTerms(o, sources)
        for (const key of [
          group.id,
          o.mesh?.asset,
          o.mesh?.normalMap,
          o.mesh?.metalRoughMap,
          o.mesh?.occlusionMap,
          o.mesh?.emissionMap,
          o.mesh?.material,
          o.ui?.asset,
          o.sound?.asset,
          o.prefab,
          ...(o.components?.map((c) => c.script) ?? []),
        ]) {
          if (!key) continue
          const details = result.get(key) ?? { tags: [], components: [] }
          if (o.tag) details.tags.push(o.tag)
          details.components.push(...c)
          result.set(key, details)
        }
      }
    return result
  }, [p.scenes, p.prefabs, sources, terms])
  const items = all.filter((f) => {
    const kind = f.asset?.kind ?? f.folder
    if (((!rootView || (!text && !type)) && f.folder !== folder) || (type && type !== kind)) return false
    if (!terms.length) return true
    const names = [kind, kindName(f)]
    if (f.folder !== 'assets') names.push(directories[f.folder][0])
    if (f.folder === 'scripts') names.push('script', 'C#', 'cs')
    if (kind === 'model') names.push('modelo', 'GLB')
    return matchesTerms(terms, { name: f.name, type: names, ...searchGroups.get(f.id) })
  })
  useEffect(() => {
    if (!reveal) return
    const f = all.find((item) => item.id === reveal)
    if (!f) return
    search('')
    filter('')
    fold(false)
    pick(f.id)
    if (f.folder !== folder) navigate(f.folder)
    const frame = requestAnimationFrame(() =>
      files.current?.querySelector<HTMLButtonElement>('button.active')?.scrollIntoView({ block: 'nearest' }),
    )
    return () => cancelAnimationFrame(frame)
  }, [reveal])
  const subfolders = rootView && !text && !type ? keys : []
  const current = items.find((v) => v.id === picked)
  const list = tiles < 57
  function tileSize(n: number) {
    setTiles(n)
    config.set('studio.tileSize', n)
  }
  // Guarde o tamanho de origem antes de atravessar a divisão entre lista e grade.
  function rememberTileSize() {
    config.set(list ? 'studio.listSize' : 'studio.gridSize', tiles)
  }
  function toggleTiles() {
    rememberTileSize()
    const size = list ? config.read('studio.gridSize', 80) : config.read('studio.listSize', 52)
    const valid = Number.isInteger(size) && (list ? size >= 57 && size <= 126 : size >= 52 && size < 57)
    tileSize(valid ? size : list ? 80 : 52)
  }
  function go(k: FolderKey, direction: 'back' | 'forward' | 'new' = 'new') {
    if (k !== folder) {
      back(direction === 'back' ? past.slice(0, -1) : [...past.slice(-50), folder])
      forward(direction === 'forward' ? future.slice(0, -1) : direction === 'back' ? [...future, folder] : [])
    }
    if (files.current?.contains(document.activeElement)) files.current.focus({ preventScroll: true })
    pick('')
    search('')
    filter('')
    navigate(k)
    if (k !== 'assets') fold(false)
  }
  const create: Entry[] = [
    { label: 'Nova cena', icon: Layers, action: newScene, shortcut: 'Ctrl+N' },
    { label: 'Novo script C#', icon: CodeXml, action: () => cs.create(), shortcut: scriptShortcut },
    { label: 'Novo material', icon: Palette, action: () => materials.create() },
    { label: 'Prefab da seleção', icon: Package, action: () => prefab(selected!), disabled: !selected },
    '-',
    { label: 'Importar arquivos…', icon: Upload, action: () => upload() },
  ]
  const open = (file: FileItem) =>
    file.material ? materials.open(file.id) : file.folder === 'scripts' ? cs.open(file.id) : use(file.id)
  const removeItem = (file: FileItem) =>
    file.material
      ? materials.remove(file.material)
      : file.folder === 'scripts'
        ? cs.remove(file.id)
        : remove(file.id)
  const label = (file: FileItem) =>
    file.folder === 'scenes'
      ? 'Abrir'
      : file.folder === 'scripts' || file.material
        ? 'Editar'
        : file.asset?.kind === 'audio'
          ? 'Criar fonte'
          : 'Inserir'
  function fileMenu(f: FileItem) {
    const items: Entry[] = [{ label: label(f), icon: FolderOpen, action: () => open(f), shortcut: 'Enter' }]
    items.push({ label: 'Visualizar arquivo', icon: Eye, shortcut: 'Espaço', action: () => view(true) })
    if (f.folder === 'scenes')
      items.push(
        { label: 'Duplicar cena', icon: Copy, action: () => duplicate(f.id) },
        {
          label: 'Definir como cena inicial',
          icon: Home,
          checked: f.id === p.start,
          action: () => setStart(f.id),
        },
      )
    if (f.material)
      items.push({
        label: 'Aplicar à seleção',
        icon: Palette,
        disabled: !materials.canAssign,
        action: () => materials.attach(f.id, selected!),
      })
    if (f.prefab) items.push(...prefabs.actions(f.prefab))
    if (f.folder === 'assets')
      items.push({ label: 'Reimportar e manter referências', icon: RotateCcw, action: () => upload(f.id) })
    if (f.folder === 'scripts')
      items.push({
        label: 'Adicionar à seleção',
        icon: Plus,
        disabled: !selected,
        action: () => cs.attach(f.id, selected!),
      })
    if (f.folder !== 'scripts' && !f.material)
      items.push({
        label: 'Renomear',
        icon: PenLine,
        shortcut: 'F2',
        action: () => rename(f.folder, f.id, f.name),
      })
    items.push('-', {
      label: 'Excluir arquivo',
      icon: Trash2,
      danger: true,
      action: () => removeItem(f),
      shortcut: 'Del',
    })
    return items
  }
  function filterProject() {
    const tags = new Set<string>(),
      components = new Set<string>()
    for (const group of [...p.scenes, ...p.prefabs])
      for (const o of group.entities) {
        if (o.tag) tags.add(o.tag)
        for (const name of componentTerms(o, sources)) if (!/^[a-z]+$/.test(name)) components.add(name)
      }
    const fields = (field: string, values: Iterable<string>) =>
      [...values]
        .sort((a, b) => a.localeCompare(b, 'pt-BR'))
        .map((label) => ({
          label,
          action: () => {
            if (field === 't' && !rootView) go('assets')
            search((old) => (old.trim() + ' ' + token(field, label) + ' ').trimStart())
            requestAnimationFrame(() => input.current?.focus())
          },
        }))
    const result: Entry[] = [
      {
        label: 'Tipo',
        children: fields('t', ['Imagem', 'Áudio', 'Modelo GLB', 'Material', 'Cena', 'Script C#', 'Prefab']),
      },
      { label: 'Componente', children: fields('c', components), disabled: !components.size },
      { label: 'Tag', children: fields('tag', tags), disabled: !tags.size },
      '-',
      {
        label: 'Limpar filtros',
        disabled: !type && !text,
        action: () => {
          search('')
          filter('')
        },
      },
    ]
    return result
  }
  function focusAt(index: number) {
    const buttons = files.current!.querySelectorAll<HTMLButtonElement>('button')
    const button = buttons[Math.max(0, Math.min(index, buttons.length - 1))]
    if (!button) return
    button.focus({ preventScroll: true })
    button.scrollIntoView({ block: 'nearest' })
    pick(button.dataset.item!)
  }
  function navigateFiles(ev: React.KeyboardEvent) {
    const list = Array.from(files.current!.querySelectorAll<HTMLButtonElement>('button'))
    const i = list.indexOf(ev.target as HTMLButtonElement)
    if (i < 0) {
      if (list.length && ['ArrowRight', 'ArrowDown', 'Home', 'End'].includes(ev.key)) {
        focusAt(ev.key === 'End' ? list.length - 1 : 0)
        ev.preventDefault()
        ev.stopPropagation()
      }
      return
    }
    const key = ev.key
    if (
      !['ArrowRight', 'ArrowLeft', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown'].includes(
        key,
      ) ||
      ev.altKey
    )
      return
    const start = list[0].offsetTop
    const columns = list.findIndex((b) => b.offsetTop !== start)
    const n = columns === -1 ? list.length : columns
    const page = Math.max(1, Math.floor(files.current!.clientHeight / list[0].offsetHeight)) * n
    const offsets: Record<string, number> = {
      ArrowRight: 1,
      ArrowLeft: -1,
      ArrowUp: -n,
      ArrowDown: n,
      PageUp: -page,
      PageDown: page,
    }
    focusAt(key === 'Home' ? 0 : key === 'End' ? list.length - 1 : i + offsets[key])
    ev.stopPropagation()
    ev.preventDefault()
  }
  function keyboard(ev: React.KeyboardEvent) {
    if (
      preview ||
      ev.target instanceof HTMLInputElement ||
      ev.target instanceof HTMLSelectElement ||
      ev.target instanceof HTMLAudioElement
    )
      return
    if (ev.altKey && ev.key === 'ArrowLeft' && past.length) go(past.at(-1)!, 'back')
    else if (ev.altKey && ev.key === 'ArrowRight' && future.length) go(future.at(-1)!, 'forward')
    else if (ev.code === 'Space' && !ev.shiftKey && current && files.current?.contains(ev.target as Node))
      view(true)
    else if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'd' && current) {
      if (current.folder === 'scenes') duplicate(current.id)
    } else if (ev.key === 'Delete' && current) removeItem(current)
    else if (ev.key === 'F2' && current?.material) materials.open(current.id)
    else if (ev.key === 'F2' && current && current.folder !== 'scripts')
      rename(current.folder, current.id, current.name)
    else if (ev.key === 'Escape') {
      pick('')
      search('')
      filter('')
    } else if (ev.key === 'Backspace' && !rootView) go('assets')
    else if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'f') input.current?.select()
    else if (ev.key === 'Delete' || ev.key === 'F2') {
      ev.stopPropagation()
      return
    } else return
    ev.stopPropagation()
    ev.preventDefault()
  }
  return (
    <div
      className={'files' + (landing ? ' target' : '')}
      style={{ '--tile': tiles + 'px' } as React.CSSProperties}
      onKeyDown={keyboard}
      onDragOver={(ev) => {
        if (!ev.dataTransfer.types.includes(hierarchyDrag)) return
        ev.preventDefault()
        ev.dataTransfer.dropEffect = 'copy'
        mark(true)
      }}
      onDragLeave={(ev) => {
        if (!ev.currentTarget.contains(ev.relatedTarget as Node | null)) mark(false)
      }}
      onDrop={(ev) => {
        mark(false)
        const id = ev.dataTransfer.getData(hierarchyDrag)
        if (id) {
          ev.preventDefault()
          ev.stopPropagation()
          prefab(id)
        }
      }}
    >
      <div className="file-tools row">
        <button className="btn" onClick={(ev) => popup(ev, create)} title="Criar no projeto">
          <Plus />
          Criar
          <ChevronDown />
        </button>
        {folder === 'scenes' ? (
          <>
            <button className="btn" onClick={newScene}>
              <FilePlus2 />
              Nova cena
            </button>
            <Icon title="Duplicar cena atual" icon={Copy} onClick={() => duplicate(s.id)} />
            <Icon
              icon={Home}
              title="Tornar a cena atual inicial"
              onClick={() => setStart(s.id)}
              active={s.id === p.start}
            />
          </>
        ) : folder === 'materials' ? (
          <button className="btn" onClick={() => materials.create()}>
            <Palette />
            Novo material
          </button>
        ) : folder === 'scripts' ? (
          <button className="btn" onClick={() => cs.create()}>
            <CodeXml />
            Novo script C#
          </button>
        ) : (
          <button className="btn" onClick={() => upload()}>
            <Upload />
            Importar
          </button>
        )}
        <i />
        <Icon
          title={hidden ? 'Mostrar pastas' : 'Ocultar pastas'}
          icon={PanelLeft}
          size={14}
          onClick={() => hide(!hidden)}
        />
        <Icon
          title="Pasta anterior"
          icon={ArrowLeft}
          size={13}
          disabled={!past.length}
          onClick={() => go(past.at(-1)!, 'back')}
        />
        <Icon
          title="Próxima pasta"
          icon={ArrowRight}
          size={13}
          disabled={!future.length}
          onClick={() => go(future.at(-1)!, 'forward')}
        />
        <div className="crumbs">
          <button aria-label="Ir para a raiz do projeto" onClick={() => go('assets')}>
            {root}
          </button>
          {!rootView && (
            <>
              <ChevronRight size={12} />
              <b>{directories[folder][0]}</b>
            </>
          )}
        </div>
        <div className="grow" />
        <div className="search">
          <Search size={13} />
          <input
            ref={input}
            aria-label="Filtrar arquivos"
            value={query}
            title="Filtros • t:Imagem tag:player c:Eventos"
            placeholder={rootView ? 'Buscar no projeto' : 'Buscar na pasta'}
            onChange={(ev) => search(ev.target.value)}
            onKeyDown={(ev) => {
              if (ev.key === 'Enter' || ev.key === 'ArrowDown') {
                ev.preventDefault()
                ev.stopPropagation()
                focusAt(0)
                return
              }
              if (ev.key === 'Escape') {
                filter('')
                search('')
                ev.currentTarget.blur()
                ev.stopPropagation()
              }
            }}
          />
          {query && <Icon title="Limpar busca" icon={X} size={12} onClick={() => search('')} />}
          <Icon
            title="Filtros do projeto"
            size={13}
            icon={ListFilter}
            active={!!type || terms.some((t) => t.field)}
            onClick={(ev) => popup(ev, filterProject())}
          />
        </div>
        {rootView && (
          <select aria-label="Filtrar por tipo" value={type} onChange={(ev) => filter(ev.target.value)}>
            <option value="">Todos</option>
            <option value="image">Imagens</option>
            <option value="audio">Áudio</option>
            <option value="model">Modelos 3D</option>
            {keys.map((k) => (
              <option key={k} value={k}>
                {directories[k][0]}
              </option>
            ))}
          </select>
        )}
        <Icon
          title={list ? 'Ver miniaturas' : 'Ver lista'}
          icon={list ? LayoutGrid : List}
          size={14}
          onClick={toggleTiles}
        />
      </div>
      <div className="file-area">
        {!hidden && (
          <div
            className="directories"
            onKeyDown={(ev) => {
              if ((ev.target as HTMLElement).closest('.icon')) return
              const buttons = Array.from(
                ev.currentTarget.querySelectorAll<HTMLButtonElement>('.folder-row>button:not(.icon)'),
              )
              const i = buttons.indexOf(ev.target as HTMLButtonElement)
              if (ev.key === 'ArrowRight' && i === 0 && collapsed) fold(false)
              else if (ev.key === 'ArrowRight') focusAt(0)
              else if (ev.key === 'ArrowLeft' && i === 0) fold(true)
              else if (['Home', 'End', 'ArrowLeft', 'ArrowUp', 'ArrowDown'].includes(ev.key)) {
                const index =
                  ev.key === 'End'
                    ? buttons.length - 1
                    : ev.key === 'ArrowDown'
                      ? i + 1
                      : ev.key === 'ArrowUp'
                        ? i - 1
                        : 0
                const button = buttons[Math.max(0, Math.min(index, buttons.length - 1))]
                button.focus()
                button.click()
              } else return
              ev.preventDefault()
              ev.stopPropagation()
            }}
          >
            <div className={rootView ? 'folder-row current' : 'folder-row'}>
              <Icon
                title={collapsed ? 'Expandir pastas' : 'Recolher pastas'}
                icon={collapsed ? ChevronRight : ChevronDown}
                size={13}
                onClick={() => fold(!collapsed)}
              />
              <button onClick={() => go('assets')}>
                <FolderOpen size={15} />
                {root}
              </button>
            </div>
            {!collapsed &&
              keys.map((k) => {
                const [name] = directories[k]
                const Glyph = folder === k ? FolderOpen : Folder
                return (
                  <div className={'folder-row sub' + (k === folder ? ' current' : '')} key={k}>
                    <button onClick={() => go(k)}>
                      <Glyph size={14} />
                      {name}
                    </button>
                  </div>
                )
              })}
          </div>
        )}
        <div
          ref={files}
          tabIndex={-1}
          onKeyDown={navigateFiles}
          className={'file-items' + (list ? ' listing' : '')}
          onContextMenu={(ev) => popup(ev, create)}
          onClick={(ev) => {
            if (ev.target === ev.currentTarget) pick('')
          }}
        >
          <div className="folder-grid">
            {subfolders.map((k) => (
              <button
                key={k}
                data-item={k}
                onFocus={() => pick(k)}
                title={directories[k][0]}
                aria-label={'Abrir pasta ' + directories[k][0]}
                onDoubleClick={() => go(k)}
                onClick={() => pick(k)}
                className={picked === k ? 'active' : ''}
                onKeyDown={(ev) => {
                  if (ev.key === 'Enter') go(k)
                }}
              >
                <FolderArt kind={k} />
                <span>{directories[k][0]}</span>
              </button>
            ))}
          </div>
          <div className="file-grid">
            {items.map((f) => {
              const isScene = f.folder === 'scenes'
              const total = prefabs.counts.get(f.id) ?? 0
              const chosen = f.id === picked || (!picked && isScene && s.id === f.id)
              return (
                <button
                  type="button"
                  key={f.folder + f.id}
                  data-item={f.id}
                  data-kind={kindName(f)}
                  aria-pressed={chosen}
                  onFocus={() => pick(f.id)}
                  className={chosen ? 'active' : ''}
                  draggable={!isScene}
                  onDragStart={(ev) => {
                    ev.dataTransfer.effectAllowed = 'copy'
                    ev.dataTransfer.setData(
                      f.material ? materialDrag : f.folder === 'scripts' ? scriptDrag : assetDrag,
                      f.id,
                    )
                  }}
                  title={
                    f.name +
                    (f.prefab
                      ? ' · Prefab · ' + f.prefab.entities.length + ' objeto(s) · ' + total + ' instância(s)'
                      : '') +
                    ' · Clique duas vezes para ' +
                    label(f).toLowerCase()
                  }
                  onClick={() => pick(f.id)}
                  onDoubleClick={() => open(f)}
                  onKeyDown={(ev) => {
                    if (ev.key === 'Enter') open(f)
                  }}
                  onContextMenu={(ev) => {
                    pick(f.id)
                    popup(ev, fileMenu(f))
                  }}
                >
                  <Preview file={f} p={p} total={total} start={isScene && f.id === p.start} />
                  <span>{f.name}</span>
                </button>
              )
            })}
          </div>
          {!items.length && !subfolders.length && (
            <div className="file-empty">
              {text || type ? (
                'Nenhum resultado.'
              ) : folder === 'materials' ? (
                <>
                  <Palette />
                  Crie um material no Inspetor ou use Novo material.
                </>
              ) : folder === 'scripts' ? (
                <>
                  <CodeXml />
                  Crie um script C# ou importe um arquivo .cs.
                </>
              ) : (
                <>
                  <Boxes />
                  Arraste um objeto da Hierarquia para criar um prefab.
                </>
              )}
            </div>
          )}
        </div>
        {landing && (
          <div className="save-prefab">
            <Package size={17} />
            Solte para salvar como prefab
          </div>
        )}
      </div>
      {preview && current && (
        <Details
          item={current}
          p={p}
          close={() => {
            view(false)
            requestAnimationFrame(() =>
              files.current?.querySelector<HTMLButtonElement>('button.active')?.focus(),
            )
          }}
          label={label(current)}
          action={() => open(current)}
        />
      )}
      <div className="project-footer">
        {current ? (
          <>
            <span title={current.name}>{current.name}</span>
            <Icon title="Visualizar arquivo (Espaço)" size={13} icon={Eye} onClick={() => view(true)} />
            {current.asset?.kind === 'audio' && <audio controls src={current.asset.data} />}
            <button className="btn" onClick={() => open(current)}>
              {label(current)}
            </button>
            {current.material && (
              <button
                className="btn"
                disabled={!materials.canAssign}
                onClick={() => materials.attach(current.id, selected!)}
              >
                Aplicar à seleção
              </button>
            )}
            {current.prefab && (
              <button
                className="btn prefab-count"
                title="Localizar instâncias"
                disabled={!prefabs.counts.get(current.id)}
                onClick={() => prefabs.list(current.prefab!)}
              >
                {prefabs.counts.get(current.id) ?? 0}{' '}
                {prefabs.counts.get(current.id) === 1 ? 'instância' : 'instâncias'}
              </button>
            )}
            {current.asset && (
              <Icon
                icon={RotateCcw}
                size={13}
                title="Reimportar e manter referências"
                onClick={() => upload(current.id)}
              />
            )}
            {current.folder === 'scripts' && (
              <Icon
                icon={Plus}
                title="Adicionar script à seleção"
                disabled={!selected}
                onClick={() => cs.attach(current.id, selected!)}
              />
            )}
            <Icon title="Excluir arquivo" size={13} icon={Trash2} onClick={() => removeItem(current)} />
          </>
        ) : (
          <>
            <span>
              {items.length + subfolders.length} {items.length + subfolders.length === 1 ? 'item' : 'itens'}
            </span>
            {rootView && <span className="asset-hint">Arraste arquivos para importar</span>}
          </>
        )}
        <div className="grow" />
        <Image size={12} />
        <input
          type="range"
          aria-label="Tamanho das miniaturas"
          min={52}
          max={126}
          value={tiles}
          onPointerDown={rememberTileSize}
          onKeyDown={rememberTileSize}
          onChange={(ev) => tileSize(ev.target.valueAsNumber)}
        />
      </div>
    </div>
  )
}
