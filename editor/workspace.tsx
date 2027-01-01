// SPDX-License-Identifier: MIT
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { logicActions, relinkAction } from '../engine/logic-references'
import {
  ArrowLeft,
  BookOpen,
  Box,
  Braces,
  Camera,
  Check,
  ChevronDown,
  ChevronsDown,
  ChevronsUp,
  CircleAlert,
  ClipboardPaste,
  CodeXml,
  Component,
  Copy,
  Download,
  Eye,
  FilePlus2,
  Focus,
  FolderOpen,
  Gamepad2,
  Globe2,
  Layers,
  LayoutPanelLeft,
  Lock,
  LockOpen,
  Maximize,
  Minimize,
  Package,
  Pause,
  PenLine,
  Play,
  Plus,
  Redo2,
  RotateCcw,
  Save,
  Scan,
  Search,
  FileImage,
  Palette,
  Settings2,
  SkipForward,
  Square,
  Trash2,
  Undo2,
  Upload,
} from 'lucide-react'
import logo from '../art/mark-small.svg'
import { History } from './history'
import type { Edit } from './history'
import { storage, readAsset, accept, windows, ProjectConflict } from './storage'
import { Session } from '../player/session'
import type { Stats } from '../player/session'
import {
  activeBaseCamera,
  attachVolumes,
  clone,
  copyVolumes,
  id,
  isBaseCamera,
  maxSceneVolumes,
  problems,
  blankScene,
  validate,
  VERSION,
} from '../engine/model'
import type { Project, Scene, Entity, Vec, Volume, Component as ComponentKey } from '../engine/model'
import { syntax } from '../engine/check'
import { Icon, isTyping, Modal, Select, textError, useToast } from './ui'
import { Viewport } from './viewport'
import type { PreviewTransform, Tool, TransformDraft } from './viewport'
import { createObject, createList, createNames, componentNames } from './catalog'
import { Inspector } from './inspector'
import { editorTool } from '../engine/managed'
import { ToolQueue, componentRequest, positionRequest } from './scene-tools'
import type { Arrange, ToolResult } from './scene-tools'
import { preferences } from './hub'
import { Script } from './lua'
import { useScripts } from './csharp'
import { Console, CreateMenu, Profiler, Timeline, tabs } from './panels'
import type { Tab, Log } from './panels'
import { Files } from './project-browser'
import type { FolderKey } from './project-browser'
import { ComponentPicker } from './inspector-controls'
import { MultiInspector } from './multi-inspector'
import { selectedRoots, descendants, pickKeys, prefabRoots, branchParents } from './selection'
import type { PickMode } from './selection'
import { useSelectionSets } from './selection-sets'
import { Hierarchy } from './hierarchy'
import { arrange } from './hierarchy-ops'
import type { Placement } from './hierarchy-ops'
import { SettingsDialog, ExportDialog } from './dialogs'
import { Help, chapterIndex } from './help'
import { useMenus } from './menu'
import type { Entry } from './menu'
import { useLayout, TabBar, titles } from './layout'
import type { Panel, Slot } from './workspace-layout'
import { useGameView, gameToolsHeight } from './game-view'
import { GlobalSearch } from './global-search'
import { defaults as consoleDefaults } from './diagnostics'
import { insertPrefab, unlink, copyObjects, cleanLinks } from './prefab-ops'
import { usePrefabs } from './prefab-controls'
import { useMaterials } from './material-controls'
import { assignMaterial, unlinkMaterial, materialImages } from '../engine/materials'

const emptySet = new Set<string>()
type Dialog =
  'search' | 'new' | 'back' | 'conflict' | 'export' | 'settings' | 'scene' | 'help' | 'confirm' | 'rename'
export function Workspace({ initial, back }: { initial: Project; back: () => void }) {
  const [history] = useState(() => new History(initial))
  const [tools] = useState(() => new ToolQueue())
  const [, refresh] = useState(0)
  const render = () => refresh((x) => x + 1)
  const { p, scene: s, selected: e, dirty } = history
  const transformDraft = useRef<TransformDraft | undefined>(undefined)
  const previewTransform: PreviewTransform = (apply) => {
    transformDraft.current = apply && { source: s, apply }
  }
  const selectionGroup = useMemo(
    () => selectedRoots(s.entities, history.page.keys),
    [s.entities, history.page.keys],
  )
  const many = selectionGroup.members.length > 1
  const instances = useMemo(
    () => prefabRoots(s.entities, selectionGroup.members),
    [s.entities, selectionGroup],
  )
  const [busy, saving] = useState(false)
  const [editing, setEditing] = useState(false)
  const [dialog, show] = useState<Dialog>()
  const [chapter, book] = useState(0)
  const [name, rename] = useState('')
  const [dimension, dimensionSet] = useState(s.mode)
  const [tool, setTool] = useState<Tool>('translate')
  const [focus, focusOn] = useState(0)
  const [follow, followOn] = useState(0)
  const [home, reset] = useState(0)
  const [fileTarget, highlightFile] = useState<string>()
  const [folder, navigate] = useState<FolderKey>('assets')
  const [request, refreshFiles] = useState(0)
  const [renaming, renameObject] = useState('')
  const [clipboard, copyToClipboard] = useState<{
    scene: string
    items: Entity[]
    roots: number
    sourceIds: string[]
    volumes: Volume[]
  }>()
  const [renamed, targetFile] = useState<{ id: string; folder: FolderKey }>()
  const [consoleSettings, configureConsole] = useState(consoleDefaults)
  const logSettings = useRef(consoleDefaults)
  logSettings.current = consoleSettings
  const [logs, messages] = useState<Log[]>([
    { text: 'Projeto aberto · ' + p.name, err: false, time: new Date().toLocaleTimeString() },
  ])
  const [pinned, setPinned] = useState<{ scene: string; id: string }>()
  const pin = pinned?.scene === s.id ? s.entities.find((o) => o.id === pinned.id) : undefined
  const inspected = pin ?? e
  const [visibility, setHiddenState] = useState<{ scene: string; ids: Set<string>; previous?: Set<string> }>(
    () => ({
      scene: s.id,
      ids: new Set(),
    }),
  )
  const hidden = visibility.scene === s.id ? visibility.ids : emptySet
  const isolated = visibility.scene === s.id ? visibility.previous : undefined
  function toggleHidden(id: string) {
    const ids = new Set(hidden)
    if (ids.has(id)) ids.delete(id)
    else ids.add(id)
    setHiddenState({ scene: s.id, ids, previous: isolated })
  }
  function hideSelection() {
    const ids = new Set(hidden)
    const path = branchParents(s.entities, selectionGroup.members)
    if ([...path].some((id) => ids.has(id))) {
      for (const id of path) ids.delete(id)
    } else for (const o of selectionGroup.roots) ids.add(o.id)
    setHiddenState({ scene: s.id, ids, previous: isolated })
  }
  function isolateSelection() {
    if (isolated) return setHiddenState({ scene: s.id, ids: isolated })
    if (!e) return
    const keep = branchParents(s.entities, selectionGroup.roots)
    for (const item of descendants(s.entities, selectionGroup.roots)) keep.add(item.id)
    const ids = new Set(s.entities.filter((o) => !keep.has(o.id)).map((o) => o.id))
    setHiddenState({ scene: s.id, ids, previous: hidden })
    stage('scene')
  }
  function lockSelection() {
    const items = descendants(s.entities, selectionGroup.roots)
    const locked = items.some((o) => !o.locked)
    const ids = new Set(items.map((o) => o.id))
    edit((scene) => {
      for (const o of scene.entities) if (ids.has(o.id)) o.locked = locked
    })
    notify(locked ? 'Seleção bloqueada na Cena.' : 'Seleção desbloqueada na Cena.')
  }
  useEffect(() => {
    if (pinned && !pin) setPinned(undefined)
  }, [pin, pinned])
  const [playing, play] = useState(false)
  const [paused, pause] = useState(false)
  const [stats, profile] = useState<Stats[]>([])
  const [meter, toggleMeter] = useState(() => preferences().stats)
  const [time, seek] = useState<number>()
  const { toast, notify } = useToast()
  const layout = useLayout(playing, notify)
  const sceneBox = layout.slot('scene'),
    gameBox = layout.slot('camera'),
    hierarchyBox = layout.slot('hierarchy')
  const gameView = useGameView(p, gameBox, layout.height, () =>
    edit((_, project) => {
      if (project.fpsMouse) delete project.fpsMouse
      else project.fpsMouse = true
    }),
  )
  const previewProject = gameView.project
  const menus = useMenus()
  const { large } = layout
  const [drag, drop] = useState(false)
  const [fault, error] = useState('')
  const [prefs] = useState(preferences)

  const uploadInput = useRef<HTMLInputElement>(null)
  const replacementId = useRef('')

  const preparing = useRef(false)
  const [starting, setStarting] = useState(false)
  const player = useRef<HTMLDivElement>(null)
  const session = useRef<Session>(null)
  const capture = useRef<() => string>(null)
  const confirm = useRef<{ title: string; body: string; yes: () => void }>({
    title: '',
    body: '',
    yes: () => {},
  })
  const autosaving = useRef(false)
  const storedRevision = useRef(initial.updated)
  function log(text: string, err = false, source?: Log['source']) {
    if (err && logSettings.current.pauseOnError && session.current && !session.current.paused)
      session.current.pause(true)
    messages((rows) => [...rows.slice(-299), { text, err, source, time: new Date().toLocaleTimeString() }])
  }
  const status = logs.at(-1)
  const caught = (reason: unknown) => {
    const text = textError(reason)
    notify(text, true)
    log(text, true)
    error(text)
  }
  function close() {
    show(undefined)
    error('')
  }
  function ask(title: string, body: string, yes: () => void) {
    confirm.current = { title, body, yes }
    show('confirm')
  }
  function help(page = 0) {
    book(page)
    show('help')
  }
  function panel(next: Tab | FolderKey, file?: string) {
    if (
      next === 'assets' ||
      next === 'materials' ||
      next === 'scenes' ||
      next === 'scripts' ||
      next === 'prefabs'
    ) {
      navigate(next)
      refreshFiles((n) => n + 1)
      highlightFile(file)
      layout.show('project')
    } else layout.show(next)
    if (next !== 'animator') seek(undefined)
  }
  function stage(next: 'scene' | 'camera') {
    layout.show(next)
    if (next === 'camera') session.current?.root.focus()
  }
  function openPanel(key: Panel) {
    if (key === 'scene' || key === 'camera') stage(key)
    else if (key === 'inspector' || key === 'hierarchy') layout.show(key)
    else panel(key)
    if (playing && key !== 'scene' && gameBox) session.current?.root.focus()
  }
  function pick(key: string, mode?: PickMode) {
    select(key, mode, true)
  }
  function select(key: string, mode?: PickMode, manual = false) {
    const next = pickKeys(history.page.keys, history.page.anchor, key, mode)
    applySelection(next.keys, next.keys.at(-1) ?? '', next.anchor, manual)
  }
  const sets = useSelectionSets(
    p.id,
    s,
    { keys: history.page.keys, active: history.page.selection, anchor: history.page.anchor },
    ({ keys, active, anchor }) => applySelection(keys, active, anchor, true),
    notify,
  )
  function applySelection(keys: readonly string[], active: string, anchor: string, manual: boolean) {
    renameObject('')
    history.select(active, keys, anchor, manual)
    seek(undefined)
    render()
    if (tool === 'paint' && (!history.selected?.tiles || keys.length > 1)) setTool('translate')
  }
  function edit(fn: Edit, group = '') {
    if (playing) return
    history.edit(fn, group)
    render()
  }
  function change(key: string, v: Partial<Entity>, group?: string) {
    edit((scene) => {
      const dest = scene.entities.find((o) => o.id === key)
      if (dest) Object.assign(dest, v)
    }, group)
  }
  function patch(v: Partial<Entity>, group?: string) {
    if (e) change(e.id, v, group)
  }
  const cs = useScripts({ p, s, e, edit, panel, log, notify, help })
  const materials = useMaterials({
    p,
    s,
    e: inspected,
    edit,
    select,
    notify,
    log,
    reveal: () => panel('materials'),
    inspect: () => layout.show('inspector'),
  })
  const prefabs = usePrefabs({
    p,
    s,
    e: inspected,
    edit,
    select,
    notify,
    log,
    popup: menus.popup,
    reveal: () => panel('prefabs'),
    help: () => help(chapterIndex.prefabs),
    locate: (scene, id) => {
      if (scene !== s.id) openScene(scene)
      layout.restore()
      select(id)
      focusSelection()
    },
  })
  function undo(redo = false) {
    if (playing || materials.protect()) return
    if (redo) history.redo()
    else history.undo()
    if (!history.selected?.tiles && tool === 'paint') setTool('translate')
    seek(undefined)
    renameObject('')
    render()
  }
  function openScene(key: string) {
    if (key !== s.id) setHiddenState({ scene: key, ids: new Set() })
    history.open(key)
    stage('scene')
    setTool('translate')
    seek(undefined)
    renameObject('')
    render()
  }
  function focusSelection() {
    stage('scene')
    focusOn((f) => f + 1)
  }
  function followSelection() {
    stage('scene')
    followOn((f) => f + 1)
  }
  function add(list: Entity[], rootCount = 1, volumes: Volume[] = []) {
    if (!list.length || playing) return
    if (s.entities.length + list.length > 8192) {
      notify('A cena ultrapassaria 8.192 objetos.', true)
      return
    }
    if (volumes.length && (s.volumes?.length ?? 0) + volumes.length > maxSceneVolumes(p, s)) {
      notify('A cópia ultrapassaria 16 volumes na cena ou em uma de suas composições.', true)
      return
    }
    // Uma sobreposição referenciada na área de transferência pode ter mudado de tipo ou sido removida.
    const overlays = new Set(
      [...s.entities, ...list].filter((o) => o.camera?.renderType === 'overlay').map((o) => o.id),
    )
    for (const o of list)
      if (o.camera?.cameraStack) o.camera.cameraStack = o.camera.cameraStack.filter((id) => overlays.has(id))
    edit((sc) => {
      attachVolumes(sc, volumes)
      sc.entities.push(...list)
      if (!sc.camera) sc.camera = list.find(isBaseCamera)?.id ?? ''
    })
    if (rootCount > 1) select('', { all: true, range: list.slice(0, rootCount).map((o) => o.id) })
    else select(list[0].id)
    setTool(rootCount === 1 && list[0].tiles ? 'paint' : 'translate')
    stage(list[0].ui ? 'camera' : 'scene')
  }
  function create(type: string, parent = '') {
    const o = createObject(type, s.mode)
    if (parent) {
      if (o.collider || o.controller || o.agent || o.tiles?.solid) {
        notify('Corpos físicos precisam ficar na raiz da cena.', true)
        return
      }
      let depth = 1
      for (
        let key = s.entities.find((e) => e.id === parent)?.parent;
        key;
        key = s.entities.find((e) => e.id === key)?.parent
      )
        depth++
      if (depth > 64) {
        notify('A hierarquia permite até 64 níveis abaixo da raiz.', true)
        return
      }
      o.parent = parent
    }
    add([o])
    close()
    if (type === 'model' || type === 'sprite' || type === 'sound') panel('assets')
  }
  const rootsFor = (source: Entity) =>
    many && selectionGroup.ids.has(source.id) ? selectionGroup.roots : [source]
  function duplicate(source = e) {
    if (!source) return
    const roots = rootsFor(source)
    const original = descendants(s.entities, roots)
    const batch = copyObjects(p, original)
    for (const o of batch.slice(0, roots.length)) {
      o.position[0] = Math.min(1e6, o.position[0] + 0.6)
      o.name = o.name.slice(0, 238) + ' (cópia)'
    }
    add(batch, roots.length, copyVolumes(s.volumes, original, batch))
  }
  function copy(source = e) {
    if (source)
      copyToClipboard({
        scene: s.id,
        items: clone(descendants(s.entities, rootsFor(source))),
        roots: rootsFor(source).length,
        sourceIds: s.entities.map((o) => o.id),
        volumes: clone(s.volumes ?? []),
      })
  }
  function paste() {
    if (!clipboard) return
    const origin = clipboard.scene === s.id ? undefined : clipboard.sourceIds
    const batch = copyObjects(p, clipboard.items, origin)
    for (const o of batch)
      if (o.mesh?.material) {
        const m = p.materials.find((item) => item.id === o.mesh!.material)
        if (m) assignMaterial(o.mesh, m)
        else {
          unlinkMaterial(o.mesh)
          if (!p.assets.some((a) => a.id === o.mesh!.asset)) o.mesh.asset = ''
        }
      }
    const parents = new Set(s.entities.map((o) => o.id))
    for (const o of batch.slice(0, clipboard.roots)) if (o.parent && !parents.has(o.parent)) o.parent = ''
    add(batch, clipboard.roots, copyVolumes(clipboard.volumes, clipboard.items, batch))
  }
  function move(source: string, target: string, where: Placement) {
    try {
      edit((sc) => arrange(sc, source, target, where))
      select(source)
    } catch (reason) {
      notify(textError(reason), true)
    }
  }
  async function sceneTool(command: 'component' | Arrange, data: (sc: Scene) => unknown, done?: () => void) {
    if (playing || preparing.current || session.current) return
    setEditing(true)
    try {
      await tools.run(history, (sc) => editorTool<ToolResult>(command, data(sc)))
      render()
      done?.()
    } catch (reason) {
      caught(reason)
    } finally {
      setEditing(tools.busy)
    }
  }
  function groupComponent(key: ComponentKey) {
    void sceneTool(
      'component',
      (sc) => componentRequest(sc, key, selectionGroup.ids),
      () => log(componentNames[key][0] + ' · seleção de ' + selectionGroup.members.length + ' objetos'),
    )
  }
  function component(key: ComponentKey, target = e) {
    if (!target || target[key]) return
    void sceneTool(
      'component',
      (sc) => componentRequest(sc, key, new Set([target.id])),
      () => {
        if (key === 'script' || key === 'animator' || key === 'tiles') {
          if (target.id !== history.selected?.id) select(target.id)
          if (key === 'tiles') chooseTool('paint')
          else panel(key)
        }
        if (key === 'ui') stage('camera')
      },
    )
  }
  function removeObject(e = history.selected) {
    if (!e) return
    const roots = rootsFor(e)
    const ids = new Set(descendants(s.entities, roots).map((o) => o.id))
    const run = () => {
      edit((sc) => {
        sc.entities = sc.entities.filter((o) => !ids.has(o.id))
        cleanLinks(p, sc, ids)
        if (sc.sun && ids.has(sc.sun)) delete sc.sun
        if (ids.has(sc.camera))
          sc.camera = activeBaseCamera(sc)?.id ?? sc.entities.find(isBaseCamera)?.id ?? ''
        if (sc.volumes) sc.volumes = sc.volumes.filter((v) => !v.owner || !ids.has(v.owner))
        for (const o of sc.entities) {
          if (o.camera && ids.has(o.camera.follow)) o.camera.follow = ''
          if (o.camera?.volumeAnchor && ids.has(o.camera.volumeAnchor)) o.camera.volumeAnchor = ''
          if (o.agent && ids.has(o.agent.target)) o.agent.target = ''
          if (o.collider?.joint && ids.has(o.collider.joint.target)) delete o.collider.joint
          if (o.rules) o.rules = o.rules.filter((r) => !ids.has(r.target))
          for (const block of logicActions(o))
            if (block.action !== 'scene' && block.action !== 'spawn' && ids.has(block.target))
              relinkAction(block, '')
        }
      })
      select('')
    }
    if (ids.size > 1)
      ask(
        roots.length > 1 ? 'Excluir seleção' : 'Excluir hierarquia',
        roots.length > 1
          ? 'Excluir ' + ids.size + ' objetos, incluindo os filhos? Você pode desfazer com Ctrl + Z.'
          : 'Excluir “' +
              e.name +
              '” e seus ' +
              (ids.size - 1) +
              ' descendentes? Você pode desfazer com Ctrl + Z.',
        run,
      )
    else run()
  }
  function openNewScene() {
    rename('Cena ' + (p.scenes.length + 1))
    dimensionSet(s.mode)
    show('scene')
  }
  function createScene(copyId?: string) {
    const source = p.scenes.find((sc) => sc.id === copyId)
    const next = source
      ? { ...clone(source), id: id(), name: source.name.slice(0, 230) + ' (cópia)' }
      : blankScene(name.trim(), dimension)
    if (!next.name) return
    if (source)
      for (const entity of next.entities)
        for (const block of logicActions(entity))
          if (block.action === 'scene' && block.target === source.id) block.target = next.id
    edit((_, p) => {
      p.scenes.push(next)
    })
    openScene(next.id)
    close()
  }
  function renameFile(folder: FolderKey, id: string, value: string) {
    targetFile({ id, folder })
    rename(value)
    show('rename')
  }
  const duplicateName =
    dialog === 'rename' &&
    renamed?.folder === 'prefabs' &&
    p.prefabs.some(
      (f) => f.id !== renamed.id && f.name.toLocaleLowerCase() === name.trim().toLocaleLowerCase(),
    )
  function confirmName() {
    if (!renamed || !name.trim() || duplicateName) return
    edit((_, proj) => {
      const file = proj[renamed.folder].find((f) => f.id === renamed.id)
      if (file) file.name = name.trim()
    })
    close()
  }
  function filePicker(replacement = '') {
    const input = uploadInput.current
    if (playing || !input) return
    replacementId.current = replacement
    input.accept = replacement ? accept : accept + ',.cs'
    input.multiple = !replacement
    input.click()
  }
  async function upload(files: File[], replacement?: string) {
    if (playing || !files.length) return
    try {
      const scripts = files.filter((f) => /\.cs$/i.test(f.name))
      if (scripts.length && !replacement) {
        await cs.importFiles(scripts)
        files = files.filter((f) => !scripts.includes(f))
        if (!files.length) return
      }
      const assets = await Promise.all(files.map(readAsset))
      if (replacement && p.assets.find((a) => a.id === replacement)?.kind !== assets[0].kind)
        throw Error('Escolha um arquivo do mesmo tipo.')
      if (
        assets.reduce((n, a) => n + a.data.length, 0) +
          p.assets.reduce((n, a) => n + (a.id === replacement ? 0 : a.data.length), 0) >
        94000000
      )
        throw Error('Recursos maiores que o limite do projeto. Reduza o tamanho dos arquivos.')
      edit((_, proj) => {
        if (replacement)
          proj.assets = proj.assets.map((a) => (a.id === replacement ? { ...assets[0], id: replacement } : a))
        else proj.assets.push(...assets)
      })
      panel('assets')
      log(
        replacement
          ? 'Recurso atualizado · ' + assets[0].name
          : 'Importados ' + assets.length + ' recurso(s).',
      )
    } catch (err) {
      caught(err)
    }
  }
  function insert(key: string, ...position: [] | Vec) {
    const asset = p.assets.find((a) => a.id === key),
      prefab = p.prefabs.find((f) => f.id === key)
    if (asset) {
      const o = createObject(
        asset.kind === 'image' ? 'sprite' : asset.kind === 'model' ? 'model' : 'sound',
        s.mode,
        position.length ? position : undefined,
      )
      o.name = asset.name.replace(/\.[^.]+$/, '') || asset.name
      if (o.mesh) o.mesh.asset = key
      if (o.sound) {
        o.sound.asset = key
        o.sound.autoplay = true
      }
      add([o])
    } else if (prefab) {
      try {
        if (s.entities.length + prefab.entities.length > 8192)
          throw Error('A cena ultrapassaria 8.192 objetos.')
        const batch = insertPrefab(p, prefab)
        if (position.length) batch[0].position = position
        add(batch)
      } catch (reason) {
        notify(textError(reason), true)
      }
    } else if (p.scenes.some((sc) => sc.id === key)) openScene(key)
  }
  function removeFile(key: string) {
    const sc = p.scenes.find((scene) => scene.id === key)
    if (sc && p.scenes.length === 1) {
      notify('O projeto precisa de pelo menos uma cena.', true)
      return
    }
    const mat = p.materials.find((m) => materialImages(m).includes(key))
    if (mat) {
      notify(
        'A imagem está em uso no material “' + mat.name + '”. Remova a textura antes de excluir o arquivo.',
        true,
      )
      return
    }
    const used =
      p.scenes.some((scene) => scene.skyImage === key) ||
      [...p.scenes, ...p.prefabs].some(
        (group) =>
          group.id !== key &&
          group.entities.some(
            (o) =>
              (o.mesh && materialImages(o.mesh).includes(key)) ||
              o.ui?.asset === key ||
              o.sound?.asset === key ||
              o.rules?.some((r) => r.target === key) ||
              logicActions(o).some((block) => block.target === key),
          ),
      )
    if (used) {
      notify('Remova primeiro as referências ao arquivo nas cenas e nos prefabs.', true)
      return
    }
    const prefab = p.prefabs.find((f) => f.id === key)
    const description = prefab
      ? 'As instâncias de “' +
        prefab.name +
        '” em todas as cenas serão desvinculadas. Os objetos e seus filhos permanecerão nas cenas.'
      : 'O item será removido deste projeto.'
    ask(
      'Excluir ' + (sc ? 'cena' : prefab ? 'prefab' : 'recurso'),
      description + ' Ctrl + Z desfaz esta ação.',
      () => {
        edit((_, proj) => {
          proj.scenes = proj.scenes.filter((x) => x.id !== key)
          if (sc)
            for (const scene of proj.scenes)
              if (scene.additive) scene.additive = scene.additive.filter((item) => item.scene !== key)
          proj.assets = proj.assets.filter((x) => x.id !== key)
          proj.prefabs = proj.prefabs.filter((x) => x.id !== key)
          if (prefab)
            proj.scenes = p.scenes.map((scene) => {
              const roots = new Set(scene.entities.filter((o) => o.prefab === key).map((o) => o.id))
              return roots.size ? unlink(scene, roots) : scene
            })
          if (proj.start === key) proj.start = proj.scenes[0].id
        })
        if (sc?.id === s.id) openScene(history.scene.id)
      },
    )
  }
  async function save(leave = false, automatic = false, copy = false) {
    if (tools.busy) {
      if (!automatic) notify('Aguarde a edição antes de salvar.')
      return
    }
    if (autosaving.current || playing || (!automatic && materials.protect())) return
    autosaving.current = true
    saving(true)
    error('')
    const snapshot = history.p
    try {
      const cover = capture.current?.() || snapshot.cover
      const result = copy
        ? await storage.save({ ...snapshot, id: id(), name: name.trim(), cover })
        : await storage.save(
            { ...snapshot, cover },
            { updated: storedRevision.current, changed: history.dirty },
          )
      if (copy) {
        if (history.p === snapshot) {
          storage.dirty(false)
          back()
        } else {
          close()
          notify('Cópia salva. Há alterações posteriores ainda no editor.')
        }
        return
      }
      storedRevision.current = result.updated
      history.saved = snapshot
      if (!automatic) notify('Projeto salvo')
      log('Salvo · ' + result.name)
      if (leave && !history.dirty) {
        storage.dirty(false)
        back()
      } else if (leave) close()
    } catch (err) {
      if (err instanceof ProjectConflict && !automatic && !copy) {
        rename(snapshot.name.slice(0, 235) + ' (cópia local)')
        show('conflict')
      } else caught(err)
    } finally {
      saving(false)
      autosaving.current = false
      render()
    }
  }
  function exit() {
    if (tools.busy) return notify('Aguarde a edição antes de sair.')
    if (playing) {
      stop()
      return
    }
    if (materials.protect()) return
    if (autosaving.current) return notify('Aguarde o salvamento antes de sair.')
    if (history.dirty) show('back')
    else back()
  }
  async function check() {
    try {
      const errors = [...problems(validate(p)), ...syntax(p)]
      for (const item of errors) log(item, true)
      if (errors.length) {
        panel('console')
        notify(errors[0], true)
        return false
      }
      if (p.scripts.length && !(await cs.compile())) return false
      if (history.p !== p || history.scene.id !== s.id) {
        notify('O projeto mudou durante a verificação. Execute novamente para usar a versão atual.')
        return false
      }
      log('Projeto verificado · ' + p.scenes.length + ' cena(s)')
      return true
    } catch (err) {
      caught(err)
      return false
    }
  }
  async function run() {
    if (tools.busy) return notify('Aguarde a edição antes de jogar.')
    if (playing) {
      stop()
      return
    }
    // Uma compilação de fundo pode ser reutilizada pelo Play. A trava vale
    // somente entre o pedido de execução e a validação do mesmo projeto.
    if (preparing.current || materials.protect()) return
    if (consoleSettings.clearOnPlay) messages([])
    preparing.current = true
    setStarting(true)
    try {
      if (!(await check())) return
      if (history.p !== p || history.scene.id !== s.id || document.querySelector('dialog[open]')) return
      layout.enterPlay(gameView.maximize)
      pause(false)
      seek(undefined)
      profile([])
      play(true)
    } finally {
      preparing.current = false
      setStarting(false)
    }
  }
  function stop() {
    play(false)
    pause(false)
    layout.exitPlay()
    log('Simulação encerrada · cena de autoria preservada.')
  }
  function chooseTool(v: Tool) {
    setTool(v)
    stage('scene')
    seek(undefined)
  }
  useLayoutEffect(() => {
    if (!playing) return
    try {
      const game = new Session(player.current!, p, s.id, {
        log,
        pause,
        stats: (value) => profile((old) => [...old.slice(-59), value]),
        exit: stop,
      })
      session.current = game
      return () => {
        game.dispose()
        session.current = null
      }
    } catch (e) {
      caught(e)
      play(false)
      layout.exitPlay()
    }
  }, [playing])
  useLayoutEffect(() => {
    if (!playing) return
    if (gameBox) session.current?.root.focus()
    else session.current?.world.input.clear()
  }, [playing, !!gameBox])
  useLayoutEffect(() => {
    session.current?.gamePointer?.enable(!!gameBox, gameView.confine)
  }, [playing, !!gameBox, gameView.confine])
  useLayoutEffect(() => {
    if (playing && gameBox)
      session.current?.previewFrame(previewProject.width, previewProject.height, gameView.muted)
  }, [playing, !!gameBox, previewProject.width, previewProject.height, gameView.muted])
  useEffect(() => {
    storage.dirty(dirty)
    const ask = (evt: BeforeUnloadEvent) => {
      if (history.dirty) {
        evt.preventDefault()
        evt.returnValue = true
      }
    }
    window.addEventListener('beforeunload', ask)
    return () => window.removeEventListener('beforeunload', ask)
  }, [dirty])
  useEffect(() => {
    if (prefs.autosave && dirty && !playing && !dialog) {
      const timer = setTimeout(() => save(false, true), 10000)
      return () => clearTimeout(timer)
    }
  }, [p, playing, dirty, dialog])
  useEffect(() => {
    function keyboard(ev: KeyboardEvent) {
      if (ev.defaultPrevented && ev.key !== 'F5') return
      const ctrl = ev.ctrlKey || ev.metaKey,
        key = ev.key.toLowerCase(),
        saveKey = ctrl && key === 's' && !ev.altKey && !ev.shiftKey
      if (dialog || menus.open || document.querySelector('dialog[open]')) {
        // Não deixe o navegador recarregar o projeto ou salvar a página sobre uma confirmação.
        if (saveKey || (key === 'f5' && !ctrl && !ev.shiftKey && !ev.altKey)) ev.preventDefault()
        return
      }
      if (key === 'f5') {
        ev.preventDefault()
        if (!ev.repeat && !ctrl && !ev.shiftKey && !ev.altKey) void run()
        return
      }
      if (ctrl && key === 'p') {
        if (ev.isComposing || isTyping(ev.target) || (ev.ctrlKey && ev.metaKey) || (ev.shiftKey && ev.altKey))
          return
        ev.preventDefault()
        if (ev.repeat) return
        if (ev.shiftKey) session.current?.pause(!paused)
        else if (ev.altKey) session.current?.step()
        else void run()
        return
      }
      if (ctrl && !isTyping(ev.target) && sets.keyboard(ev, playing, openPanel)) {
        ev.preventDefault()
        return
      }
      if (!ctrl && !ev.altKey && ev.shiftKey && ev.code === 'Space' && !isTyping(ev.target)) {
        ev.preventDefault()
        layout.toggle(
          large ??
            (ev.target as HTMLElement)?.closest?.<HTMLElement>('.work-stack')?.dataset.slot ??
            document.querySelector<HTMLElement>('.work-stack:hover')?.dataset.slot ??
            (sceneBox && document.querySelector('.stage-layer:hover')
              ? sceneBox.group.id
              : (layout.slots.find((g) => g.group.id === layout.focused)?.group.id ??
                layout.slots[0].group.id)),
        )
        return
      }
      if (playing) {
        if (saveKey) ev.preventDefault()
        if (
          !ctrl &&
          !ev.altKey &&
          key === 'f' &&
          sceneBox &&
          e &&
          !isTyping(ev.target) &&
          (ev.target as HTMLElement)?.closest?.('.world-view')
        ) {
          ev.preventDefault()
          if (!ev.repeat) (ev.shiftKey ? followSelection : focusSelection)()
          return
        }
        if (key === 'escape' && !session.current?.root.contains(ev.target as Node)) stop()
        return
      }
      if (ev.isComposing || (ev.ctrlKey && ev.metaKey) || (ctrl && ev.altKey)) return
      if (saveKey) {
        ev.preventDefault()
        if (!ev.repeat) void save()
        return
      }
      if (isTyping(ev.target)) return
      if (sets.unity && !ev.altKey) {
        const chord = (ctrl ? 'Ctrl+' : '') + (ev.shiftKey ? 'Shift+' : '') + key.toUpperCase()
        const command = selectionCommands.find((item) => item.shortcut === chord)
        if (command) {
          ev.preventDefault()
          if (!ev.repeat && !command.disabled) command.action?.()
          return
        }
        if (chord === 'Ctrl+Shift+N') {
          ev.preventDefault()
          if (!ev.repeat) create('empty')
          return
        }
      }
      if (sets.unity && !ctrl && ev.shiftKey && ev.altKey && key === 'n') {
        ev.preventDefault()
        if (!ev.repeat && e && !many) create('empty', e.id)
        return
      }
      if (ctrl) {
        if (ev.shiftKey && !['a', 'z', 'n'].includes(key)) return
        if (key === 'z') undo(ev.shiftKey)
        else if (key === 'y') undo(true)
        else if (key === 'k') show('search')
        else if (key === 'd') duplicate()
        else if (key === 'c' && !ev.shiftKey && !window.getSelection()?.toString()) copy()
        else if (key === 'v' && clipboard) paste()
        else if (key === 'a' && ev.shiftKey) show('new')
        else if (key === 'n' && ev.shiftKey) cs.create(many ? history.page.keys : e?.id)
        else if (key === 'n') openNewScene()
        else if (key === 'i') filePicker()
        else if (key === 'b') show('export')
        else if (key === 'f') {
          layout.show('hierarchy')
          requestAnimationFrame(() =>
            document.querySelector<HTMLInputElement>('.tree-search input')?.select(),
          )
        } else return
        ev.preventDefault()
        return
      }
      if (key === 'delete') removeObject()
      else if (key === 'escape') {
        if (large) layout.restore()
        else {
          pick('')
          stage('scene')
        }
      } else if (key === 'f' && !ev.altKey && !ev.repeat && e)
        (ev.shiftKey ? followSelection : focusSelection)()
      else if (key === 'f1') help(chapterIndex.espaco)
      else if (key === 'f2' && e && !many) {
        layout.show('hierarchy')
        renameObject(e.id)
      } else if (key === 'f10') document.querySelector<HTMLButtonElement>('.app-menu button')?.click()
      else if (key === 'b' && e?.tiles) chooseTool('paint')
      else if (!ev.repeat && !ev.altKey && ['q', 'w', 'e', 'r'].includes(key))
        chooseTool(({ q: 'pan', w: 'translate', e: 'rotate', r: 'scale' } as Record<string, Tool>)[key])
      else return
      ev.preventDefault()
    }
    window.addEventListener('keydown', keyboard)
    return () => window.removeEventListener('keydown', keyboard)
  })
  const currentStats = stats.at(-1)
  const scriptShortcut = sets.unity ? undefined : 'Ctrl+Shift+N'
  const importShortcut = sets.unity ? undefined : 'Ctrl+I'
  const selectionCommands = [
    {
      label: 'Selecionar todos na cena',
      shortcut: sets.unity ? 'Ctrl+A' : undefined,
      disabled: !s.entities.length,
      action: () => pick('', { all: true, range: s.entities.map((o) => o.id) }),
    },
    {
      label: 'Inverter seleção',
      shortcut: sets.unity ? 'Ctrl+I' : undefined,
      disabled: !s.entities.length,
      action: () =>
        pick('', {
          all: true,
          range: s.entities.filter((o) => !selectionGroup.ids.has(o.id)).map((o) => o.id),
        }),
    },
    {
      label: 'Selecionar ramo completo',
      shortcut: sets.unity ? 'Shift+C' : undefined,
      disabled: !e,
      action: () => {
        const keys = descendants(s.entities, selectionGroup.roots).map((o) => o.id)
        if (e) applySelection(keys, e.id, history.page.anchor, true)
      },
    },
    {
      label: 'Selecionar raiz do prefab',
      shortcut: sets.unity ? 'Ctrl+Shift+R' : undefined,
      disabled: !instances.length,
      action: () => pick('', { all: true, range: instances }),
    },
    {
      label: 'Limpar seleção',
      shortcut: sets.unity ? 'Shift+D' : undefined,
      disabled: !e,
      action: () => pick(''),
    },
    {
      label: 'Ocultar ou revelar seleção',
      shortcut: sets.unity ? 'H' : undefined,
      disabled: !e,
      action: hideSelection,
    },
    {
      label: isolated ? 'Sair do isolamento' : 'Isolar seleção',
      shortcut: sets.unity ? 'Shift+H' : undefined,
      disabled: !isolated && !e,
      action: isolateSelection,
    },
    {
      label: 'Bloquear ou desbloquear ramo',
      shortcut: sets.unity ? 'L' : undefined,
      disabled: !e,
      action: lockSelection,
    },
  ]
  function addOptions(parent?: string): Entry[] {
    const options: Entry[] = [
      { label: 'Adicionar objeto…', shortcut: 'Ctrl+Shift+A', icon: Plus, action: () => show('new') },
      '-',
    ]
    for (const [group, items] of Object.entries(createList)) {
      const entries = items.map((k) => {
        const [label, icon] = createNames[k]
        return {
          label,
          icon,
          shortcut: sets.unity && k === 'empty' ? (parent ? 'Alt+Shift+N' : 'Ctrl+Shift+N') : undefined,
          action: () => create(k, parent),
          disabled: !!parent && (k === 'ground' || k === 'player'),
        }
      })
      if (group === 'Objetos') options.push(...entries)
      else options.push({ label: group, icon: entries[0].icon, children: entries })
    }
    return options
  }
  function components(o = e): Entry[] {
    const bulk = !!o && many && selectionGroup.ids.has(o.id)
    const targets = bulk ? history.page.keys : o?.id
    const list: Entry[] = [
      { label: 'Novo script C#…', icon: CodeXml, shortcut: scriptShortcut, action: () => cs.create(targets) },
      {
        label: 'Script C# existente',
        icon: Braces,
        disabled: !o || !p.scripts.length,
        children: p.scripts.map((f) => ({
          label: f.name,
          icon: CodeXml,
          action: () => cs.attach(f.id, targets!),
        })),
      },
      '-',
    ]
    for (const key of Object.keys(componentNames) as ComponentKey[]) {
      if (key === 'script') continue
      const [label, icon] = componentNames[key]
      const objects = bulk ? selectionGroup.members : o ? [o] : []
      const invalidParent =
        ['controller', 'agent', 'collider'].includes(key) && objects.some((obj) => obj.parent)
      list.push({
        label,
        icon,
        disabled: !o || invalidParent || objects.every((obj) => !!obj[key]),
        action: () => (bulk ? groupComponent(key) : component(key, o)),
      })
    }
    return list
  }
  function selection(o = e): Entry[] {
    const bulk = o && many && selectionGroup.ids.has(o.id)
    return [
      {
        label: 'Renomear',
        shortcut: 'F2',
        icon: PenLine,
        disabled: !o || !!bulk,
        action: () => {
          layout.show('hierarchy')
          renameObject(o!.id)
        },
      },
      { label: 'Duplicar', shortcut: 'Ctrl+D', icon: Copy, disabled: !o, action: () => duplicate(o) },
      { label: 'Copiar', shortcut: 'Ctrl+C', icon: Copy, disabled: !o, action: () => copy(o) },
      { label: 'Colar', shortcut: 'Ctrl+V', icon: ClipboardPaste, disabled: !clipboard, action: paste },
      ...(bulk ? arrangeOptions() : []),
      {
        label: 'Excluir',
        shortcut: 'Del',
        icon: Trash2,
        disabled: !o,
        danger: true,
        action: () => removeObject(o),
      },
    ]
  }
  function arrangeOptions(): Entry[] {
    const objects = selectionGroup.members
    const axes = s.mode === '2D' ? ['X', 'Y'] : ['X', 'Y', 'Z']
    const blocked = objects.some((item) => item.locked || item.parent !== objects[0].parent)
    const actions = (op: Arrange) =>
      axes.map((axis, i) => ({
        label: (op === 'align' ? 'Alinhar em ' : 'Distribuir em ') + axis,
        action: () =>
          void sceneTool(op, (sc) => {
            const current = new Map(sc.entities.map((obj) => [obj.id, obj]))
            return positionRequest(
              objects.map((obj) => current.get(obj.id)!),
              i,
            )
          }),
      }))
    return [
      { label: 'Alinhar ao último selecionado', disabled: blocked, children: actions('align') },
      {
        label: 'Distribuir igualmente',
        disabled: blocked || objects.length < 3,
        children: actions('distribute'),
      },
    ]
  }
  function context(ev: React.MouseEvent, o?: Entity) {
    if (o && many && selectionGroup.ids.has(o.id)) {
      menus.popup(ev, [
        { label: 'Enquadrar seleção', icon: Focus, action: focusSelection },
        '-',
        ...selection(o).slice(1),
      ])
      return
    }
    select(o?.id ?? '')
    const actions: Entry[] = o
      ? [
          { label: 'Enquadrar seleção', icon: Focus, shortcut: 'F', action: focusSelection },
          { label: 'Criar filho', icon: Plus, children: addOptions(o.id).slice(2) },
          { label: 'Adicionar componente', icon: Component, children: components(o) },
          prefabs.menu(o),
          {
            label: o.locked ? 'Desbloquear na cena' : 'Bloquear na cena',
            icon: Lock,
            action: () => change(o.id, { locked: !o.locked }),
          },
          {
            label: 'Mover para a raiz',
            icon: Layers,
            disabled: !o.parent,
            action: () => move(o.id, '', 'inside'),
          },
          '-',
          ...selection(o),
        ]
      : [
          ...addOptions(),
          '-',
          { label: 'Colar', icon: ClipboardPaste, shortcut: 'Ctrl+V', disabled: !clipboard, action: paste },
        ]
    menus.popup(ev, actions)
  }
  const menuItems: Record<string, Entry[]> = {
    Arquivo: [
      { label: 'Nova cena…', icon: FilePlus2, shortcut: 'Ctrl+N', action: openNewScene },
      {
        label: 'Abrir cena',
        icon: FolderOpen,
        children: p.scenes.map((sc) => ({
          label: sc.name,
          checked: sc.id === s.id,
          action: () => openScene(sc.id),
        })),
      },
      { label: 'Salvar projeto', icon: Save, shortcut: 'Ctrl+S', action: () => void save(), disabled: busy },
      { label: 'Importar arquivos…', icon: Upload, shortcut: importShortcut, action: () => filePicker() },
      ...(windows
        ? [
            {
              label: 'Mostrar no Explorador',
              icon: FolderOpen,
              action: () => void storage.show().catch(caught),
            },
          ]
        : []),
      '-',
      { label: 'Configurar projeto…', icon: Settings2, action: () => show('settings') },
      { label: 'Exportar…', icon: Download, shortcut: 'Ctrl+B', action: () => show('export') },
      '-',
      { label: 'Voltar ao Hub', icon: ArrowLeft, action: exit },
    ],
    Editar: [
      {
        label: 'Desfazer',
        icon: Undo2,
        shortcut: 'Ctrl+Z',
        disabled: !history.undoable,
        action: () => undo(),
      },
      {
        label: 'Refazer',
        icon: Redo2,
        shortcut: 'Ctrl+Y',
        disabled: !history.redoable,
        action: () => undo(true),
      },
      '-',
      ...selection(),
      { label: 'Seleção', icon: Layers, children: selectionCommands },
      { label: 'Atalhos e conjuntos de seleção…', icon: Settings2, action: sets.open },
      '-',
      { label: 'Buscar em tudo…', icon: Search, shortcut: 'Ctrl+K', action: () => show('search') },
      { label: 'Verificar projeto', icon: Check, disabled: cs.compiling, action: () => void check() },
      {
        label: 'Compilar C#',
        icon: CodeXml,
        disabled: !p.scripts.length || cs.compiling,
        action: () => void cs.compile(),
      },
    ],
    Recursos: [
      { label: 'Importar arquivos…', icon: Upload, shortcut: importShortcut, action: () => filePicker() },
      { label: 'Novo script C#…', icon: CodeXml, action: () => cs.create() },
      { label: 'Novo material…', icon: Palette, action: () => materials.create() },
      {
        label: 'Criar prefab da seleção…',
        icon: Package,
        disabled: !e || many,
        action: () => prefabs.save(e?.id),
      },
      '-',
      { label: 'Todos os recursos', icon: FileImage, action: () => panel('assets') },
      { label: 'Cenas', icon: Layers, action: () => panel('scenes') },
      { label: 'Scripts', icon: CodeXml, action: () => panel('scripts') },
      { label: 'Prefabs', icon: Package, action: () => panel('prefabs') },
      { label: 'Materiais', icon: Palette, action: () => panel('materials') },
    ],
    Objeto: [
      ...addOptions(),
      '-',
      { label: 'Criar filho', icon: Plus, disabled: !e || many, children: addOptions(e?.id).slice(2) },
      ...(many ? [] : [prefabs.menu(e)]),
      { label: 'Enquadrar seleção', icon: Focus, disabled: !e, shortcut: 'F', action: focusSelection },
      { label: 'Seguir seleção', icon: Scan, disabled: !e, shortcut: 'Shift+F', action: followSelection },
    ],
    Componente: components(),
    Janela: [
      { label: 'Cena', icon: Box, shortcut: 'Ctrl+1', action: () => stage('scene') },
      { label: 'Jogo', icon: Gamepad2, shortcut: 'Ctrl+2', action: () => stage('camera') },
      {
        label: 'Hierarquia',
        icon: Layers,
        shortcut: sets.shortcut('hierarchy'),
        disabled: playing,
        action: () => layout.show('hierarchy'),
      },
      {
        label: 'Inspetor',
        icon: Settings2,
        shortcut: sets.shortcut('inspector'),
        disabled: playing,
        action: () => layout.show('inspector'),
      },
      '-',
      ...(Object.keys(tabs) as Tab[]).map((k) => ({
        label: k === 'script' ? 'Lua (compatibilidade)' : tabs[k][0],
        icon: tabs[k][1],
        shortcut: sets.shortcut(k),
        action: () => panel(k),
        checked: !!layout.slot(k),
        disabled: playing && !['console', 'stats'].includes(k),
      })),
      '-',
      { label: 'Layout', icon: LayoutPanelLeft, disabled: playing, children: layout.options },
      {
        label: large ? 'Restaurar painéis' : 'Ampliar área',
        icon: large ? Minimize : Maximize,
        shortcut: 'Shift+Espaço',
        action: () =>
          layout.toggle(
            large ??
              layout.slots.find((g) => g.group.id === layout.focused)?.group.id ??
              layout.slots[0].group.id,
          ),
      },
    ],
    Ajuda: [
      { label: 'Primeiros passos', icon: BookOpen, action: () => help(0) },
      {
        label: 'Área de trabalho',
        icon: LayoutPanelLeft,
        shortcut: 'F1',
        action: () => help(chapterIndex.espaco),
      },
      { label: 'Editor e componentes', icon: Component, action: () => help(chapterIndex.editor) },
      { label: 'Scripts em C#', icon: CodeXml, action: () => help(chapterIndex.csharp) },
      { label: 'Prefabs', icon: Package, action: () => help(chapterIndex.prefabs) },
      { label: 'Modelos e estilos', icon: BookOpen, action: () => help(chapterIndex.modelos) },
      { label: 'Exemplos jogáveis', icon: Gamepad2, action: () => help(chapterIndex.exemplos) },
    ],
  }
  const inspectorScene = () => {
    if (!materials.protect()) {
      materials.close()
      setPinned(undefined)
      select('')
      layout.show('inspector')
    }
  }
  const errorCount = logs.filter((l) => l.err).length
  function setFolds(expand: boolean) {
    document
      .querySelectorAll<HTMLButtonElement>(
        '.inspector-host .fold>header>button[aria-expanded="' + !expand + '"]',
      )
      .forEach((button) => button.click())
  }
  function contentBox(slot: Slot | undefined, game = false) {
    if (!slot) return { left: 0, top: 0, width: 1, height: 1 }
    const header = layout.height + (game ? gameToolsHeight : 0)
    return {
      left: slot.left,
      top: slot.top + header,
      width: slot.width,
      height: Math.max(0, slot.height - header),
    }
  }
  const surface = (mode: 'scene' | 'camera') => (
    <Viewport
      key={s.id}
      s={s}
      p={mode === 'camera' ? previewProject : p}
      e={e}
      tool={tool}
      setTool={chooseTool}
      select={pick}
      group={many ? selectionGroup : undefined}
      transformDraft={transformDraft}
      transformGroup={(changes) =>
        edit((scene) => {
          for (const item of scene.entities) {
            const next = changes.get(item.id)
            if (next) Object.assign(item, next)
          }
        })
      }
      change={change}
      focus={focus}
      follow={follow}
      home={home}
      saveView={(value) => {
        edit((scene) => {
          if (value) scene.editorView = value
          else delete scene.editorView
        })
        log(value ? 'Vista inicial salva na cena.' : 'Vista inicial removida.')
      }}
      resetView={() => reset((n) => n + 1)}
      mode={mode}
      hidden={hidden}
      log={log}
      time={playing ? undefined : time}
      live={playing}
      simulation={() => session.current?.world}
      popup={menus.popup}
      showCamera={() => stage('camera')}
      onDrop={insert}
      onMaterial={materials.attach}
      thumb={(get) => {
        if (mode === 'scene' || !sceneBox) capture.current = get
      }}
    />
  )
  return (
    <div
      className={
        'studio layout-' + layout.key + (large ? ' large-' + large : '') + (playing ? ' playing' : '')
      }

      onDragOver={(ev) => {
        if (ev.dataTransfer.types.includes('Files') && !playing) {
          ev.preventDefault()
          drop(true)
        }
      }}
      onDragLeave={(ev) => {
        if (!ev.relatedTarget) drop(false)
      }}
      onDrop={(ev) => {
        ev.preventDefault()
        drop(false)
        if (ev.dataTransfer.files.length) void upload([...ev.dataTransfer.files])
      }}
    >
      <header className="menubar">
        <button
          className="home-btn"
          title="Voltar ao Hub"
          aria-label="Voltar ao Hub"
          onClick={exit}
          disabled={playing}
        >
          <img src={logo} alt="Somnium" />
        </button>
        <div className="app-menu" aria-label="Menu principal">
          {Object.entries(menuItems).map(([name, entries]) => (
            <button
              key={name}
              aria-label={name === 'Recursos' ? 'Menu de recursos' : undefined}
              disabled={playing && name !== 'Janela'}
              {...menus.trigger(name, entries, true)}
            >
              {name}
            </button>
          ))}
        </div>
        <div className="grow" />
        <button
          className="project-title"
          title="Opções do projeto"
          onClick={() => show('settings')}
          disabled={playing}
        >
          <b>{p.name}</b>
          <span>/</span>
          <span>
            {s.name}
            {dirty ? ' *' : ''}
          </span>
        </button>
      </header>
      <header className="topbar">
        <Icon title="Salvar (Ctrl + S)" icon={Save} onClick={() => void save()} disabled={busy || playing} />
        <Icon
          title="Desfazer (Ctrl + Z)"
          icon={Undo2}
          disabled={!history.undoable || playing}
          onClick={() => undo()}
        />
        <Icon
          title="Refazer (Ctrl + Y)"
          icon={Redo2}
          disabled={!history.redoable || playing}
          onClick={() => undo(true)}
        />
        <i className="divider" />
        <button
          className="tool-text object-add"
          aria-label="Criar objeto"
          onClick={() => show('new')}
          disabled={playing}
        >
          <Plus size={15} />
          Objeto
        </button>
        <i className="divider scene-picker-divider" />
        <button
          className="tool-text scene-picker"
          title="Selecionar cena"
          aria-label="Selecionar cena"
          disabled={playing}
          {...menus.trigger('Lista de cenas', [
            ...p.scenes.map((sc) => ({
              label: sc.name,
              icon: Layers,
              checked: sc.id === s.id,
              action: () => openScene(sc.id),
            })),
            '-',
            { label: 'Nova cena…', shortcut: 'Ctrl+N', icon: FilePlus2, action: openNewScene },
          ])}
        >
          <Layers size={14} />
          <span>{s.name}</span>
          {dirty && <i title="Alterações pendentes" />}
          <ChevronDown size={12} />
        </button>
        <div className="transport">
          <Icon
            title={playing ? 'Parar (F5 ou Ctrl+P)' : 'Jogar (F5 ou Ctrl+P)'}
            aria-label={playing ? 'Parar (F5)' : 'Jogar (F5)'}
            aria-keyshortcuts="F5 Control+P Meta+P"
            icon={playing ? Square : Play}
            className="play"
            size={15}
            active={playing}
            disabled={starting}
            aria-busy={starting}
            onClick={() => void run()}
          />
          <Icon
            title={paused ? 'Continuar (Ctrl+Shift+P)' : 'Pausar (Ctrl+Shift+P)'}
            aria-label={paused ? 'Continuar' : 'Pausar'}
            aria-keyshortcuts="Control+Shift+P Meta+Shift+P"
            aria-pressed={paused}
            icon={Pause}
            active={paused}
            disabled={!playing}
            onClick={() => session.current?.pause(!paused)}
            size={14}
          />
          <Icon
            title="Avançar um passo (Ctrl+Alt+P)"
            aria-label="Avançar um passo"
            aria-keyshortcuts="Control+Alt+P Meta+Alt+P"
            icon={SkipForward}
            disabled={!playing}
            onClick={() => session.current?.step()}
            size={15}
          />
          {playing && (
            <Icon
              className="restart"
              title="Reiniciar"
              icon={RotateCcw}
              onClick={() => session.current?.restart()}
            />
          )}
        </div>
        <div className="grow" />
        <button
          className="search-trigger"
          aria-label="Busca global"
          title="Busca global (Ctrl + K)"
          disabled={playing}
          onClick={() => show('search')}
        >
          <Search size={14} />
          <span>Pesquisar</span>
          <kbd>Ctrl K</kbd>
        </button>
        <Icon title="Manual" icon={BookOpen} onClick={() => help(chapterIndex.espaco)} disabled={playing} />
        <Icon
          title="Configurar projeto"
          icon={Settings2}
          onClick={() => show('settings')}
          disabled={playing}
        />
        <i className="divider" />
        <button
          className="tool-text layout-picker"
          title="Layout do editor"
          disabled={playing}
          {...menus.trigger('layout', layout.options, false, true)}
        >
          <LayoutPanelLeft size={14} />
          <span>{layout.label}</span>
          <ChevronDown size={12} />
        </button>
        <button className="tool-text export" onClick={() => show('export')} disabled={playing}>
          <Download size={14} />
          Exportar
        </button>
      </header>

      <div
        className="main-panels"
        ref={layout.host}
        style={
          hierarchyBox?.left === 0
            ? ({ '--left': hierarchyBox.width + 'px' } as React.CSSProperties)
            : undefined
        }
      >
        {layout.slots.map(({ group, left, top, width, height }) => {
          const tab = group.active
          const area =
            tab === 'hierarchy'
              ? 'left-stack'
              : tab === 'inspector'
                ? 'right-stack'
                : tab === 'scene' || tab === 'camera'
                  ? 'center'
                  : 'dock'
          const more: Entry[] =
            tab === 'inspector' && !materials.editor
              ? [
                  { label: 'Expandir componentes', icon: ChevronsDown, action: () => setFolds(true) },
                  { label: 'Recolher componentes', icon: ChevronsUp, action: () => setFolds(false) },
                  { label: 'Configurar cena', icon: Globe2, action: inspectorScene },
                ]
              : []
          return (
            <section
              key={group.id}
              className={'work-stack panel ' + area + (layout.focused === group.id ? ' has-focus' : '')}
              data-slot={group.id}
              aria-label={titles[tab][0]}
              style={{ left, top, width, height, display: large && group.id !== large ? 'none' : undefined }}
              onPointerDownCapture={() => layout.focus(group.id)}
              onFocusCapture={(event) => {
                if (!isTyping(event.target)) layout.focus(group.id)
              }}
            >
              <TabBar
                group={group}
                playing={playing}
                layout={layout}
                popup={menus.popup}
                more={more}
                activate={openPanel}
                errors={errorCount}
              >
                {tab === 'inspector' && (
                  <>
                    <Icon
                      icon={pin ? Lock : LockOpen}
                      size={13}
                      title={pin ? 'Desafixar Inspetor' : 'Fixar Inspetor'}
                      active={!!pin}
                      aria-pressed={!!pin}
                      disabled={!!materials.editor || !inspected || playing || (many && !pin)}
                      onClick={() => setPinned(pin ? undefined : { scene: s.id, id: inspected!.id })}
                    />
                    <Icon
                      icon={Globe2}
                      size={14}
                      active={!inspected && !materials.editor}
                      title="Configurar cena"
                      onClick={inspectorScene}
                      disabled={playing}
                    />
                  </>
                )}
                {tab === 'scene' && (
                  <>
                    {isolated && !playing && (
                      <Icon
                        icon={Eye}
                        size={14}
                        active
                        title="Sair do isolamento"
                        onClick={isolateSelection}
                      />
                    )}
                    <Icon
                      icon={Focus}
                      size={14}
                      title="Enquadrar seleção (F)"
                      disabled={!e || playing}
                      onClick={focusSelection}
                    />
                    <Icon
                      icon={Scan}
                      size={14}
                      title="Restaurar vista"
                      onClick={() => {
                        stage('scene')
                        reset((n) => n + 1)
                      }}
                    />
                  </>
                )}
                {tab === 'camera' &&
                  (playing ? (
                    <span className="live">
                      <span className="dot" />
                      {paused ? 'Pausado' : 'Jogando'}
                    </span>
                  ) : (
                    <span className="resolution">
                      <Camera size={13} />
                      Prévia · {previewProject.width} × {previewProject.height}
                    </span>
                  ))}
              </TabBar>
              {layout.collapsed !== group.id &&
                (tab === 'hierarchy' ? (
                  <div className="tree-host" inert={playing}>
                    <Hierarchy
                      header={<></>}
                      hidden={hidden}
                      toggleHidden={toggleHidden}
                      revealAll={() => setHiddenState({ scene: s.id, ids: new Set() })}
                      scripts={p.scripts}
                      key={s.id}
                      scene={s}
                      prefabs={p.prefabs}
                      material={materials.attach}
                      selected={e}
                      selection={selectionGroup.ids}
                      select={pick}
                      focus={focusSelection}
                      change={change}
                      create={() => show('new')}
                      remove={() => removeObject()}
                      copy={() => duplicate()}
                      dirty={dirty}
                      context={context}
                      popup={menus.popup}
                      reparent={move}
                      use={insert}
                      attach={cs.attach}
                      renaming={renaming}
                      endRename={() => renameObject('')}
                    />
                  </div>
                ) : tab === 'inspector' ? (
                  <div className="inspector-host" inert={playing}>
                    {pin && pin !== e && !materials.editor && (
                      <button
                        className="pin-notice"
                        onClick={() => {
                          select(pin.id)
                          focusSelection()
                        }}
                        title="Selecionar objeto fixado"
                      >
                        <Lock size={12} />
                        Fixado em {pin.name}
                        <Focus size={12} />
                      </button>
                    )}
                    {materials.editor ??
                      (many && !pin ? (
                        <MultiInspector
                          key={history.page.keys.join(',')}
                          members={selectionGroup.members}
                          previewTransform={previewTransform}
                          picker={
                            <ComponentPicker
                              cs={cs}
                              e={e!}
                              p={p}
                              keys={(Object.keys(componentNames) as ComponentKey[]).filter(
                                (k) => k !== 'script',
                              )}
                              members={selectionGroup.members}
                              add={groupComponent}
                            />
                          }
                          edit={edit}
                          select={pick}
                          frame={focusSelection}
                          duplicate={() => duplicate()}
                          remove={() => removeObject()}
                        />
                      ) : (
                        <Inspector
                          component={component}
                          previewTransform={previewTransform}
                          popup={menus.popup}
                          materials={materials}
                          key={inspected?.id ?? s.id}
                          p={p}
                          s={s}
                          e={inspected}
                          edit={edit}
                          panel={(k) => {
                            if (inspected && inspected !== e) select(inspected.id)
                            panel(k)
                          }}
                          tool={(t) => {
                            if (inspected && inspected !== e) select(inspected.id)
                            chooseTool(t)
                          }}
                          prefab={() => prefabs.save(inspected?.id)}
                          prefabControls={prefabs.controls}
                          camera={() => stage('camera')}
                          select={select}
                          cs={cs}
                        />
                      ))}
                  </div>
                ) : tab === 'scene' || tab === 'camera' ? null : (
                  <div className="dock-body" inert={playing && !['console', 'stats'].includes(tab)}>
                    {tab === 'console' ? (
                      <Console
                        logs={logs}
                        popup={menus.popup}
                        options={consoleSettings}
                        set={configureConsole}
                        notify={notify}
                        clear={() => messages([])}
                        locate={playing ? undefined : cs.locate}
                      />
                    ) : tab === 'stats' ? (
                      <Profiler stats={stats} />
                    ) : tab === 'script' ? (
                      <Script key={e?.id} e={e} change={patch} help={() => help(chapterIndex.lua)} />
                    ) : tab === 'csharp' ? (
                      cs.editor
                    ) : tab === 'animator' ? (
                      !playing && <Timeline key={e?.id} e={e} change={patch} time={time} seek={seek} />
                    ) : (
                      <Files
                        scriptShortcut={scriptShortcut}
                        key={request}
                        reveal={fileTarget}
                        p={p}
                        s={s}
                        cs={cs}
                        materials={materials}
                        folder={folder}
                        navigate={(k) => {
                          highlightFile(undefined)
                          navigate(k)
                        }}
                        popup={menus.popup}
                        upload={filePicker}
                        use={insert}
                        remove={removeFile}
                        rename={renameFile}
                        duplicate={createScene}
                        prefab={prefabs.save}
                        prefabs={prefabs.files}
                        selected={e?.id}
                        newScene={openNewScene}
                        setStart={(id) =>
                          edit((_, p) => {
                            p.start = id
                          })
                        }
                      />
                    )}
                  </div>
                ))}
            </section>
          )
        })}
        {layout.splitters}
        <div
          className="stage-layer viewport"
          hidden={!sceneBox && !gameBox}
          style={contentBox(sceneBox ?? gameBox, !sceneBox)}
          onPointerDownCapture={() => {
            if (playing && sceneBox) session.current?.world.input.clear()
            layout.focus((sceneBox ?? gameBox)?.group.id ?? 'center')
          }}
        >
          <div className="camera-scale" {...(!sceneBox && gameBox ? gameView.viewport : {})}>
            {surface(sceneBox || !gameBox ? 'scene' : 'camera')}
          </div>
        </div>
        {sceneBox && gameBox && !playing && (
          <div
            className="stage-layer viewport"
            style={contentBox(gameBox, true)}
            onPointerDownCapture={() => layout.focus(gameBox.group.id)}
          >
            <div className="camera-scale" {...gameView.viewport}>
              {surface('camera')}
            </div>
          </div>
        )}
        <div
          className={'game-host' + (playing && gameBox ? ' visible' : '')}
          style={contentBox(gameBox, true)}
          inert={!gameBox}
          onPointerDownCapture={() => gameBox && layout.focus(gameBox.group.id)}
        >
          <div ref={player} {...gameView.viewport} />
        </div>
        {gameBox && (
          <div
            className="game-rail"
            style={contentBox(gameBox, false)}
            onPointerDownCapture={() => layout.focus(gameBox.group.id)}
          >
            {gameView.bar(menus.popup, playing, currentStats, meter, toggleMeter, () =>
              session.current?.root.focus(),
            )}
          </div>
        )}
        {layout.guide}
      </div>
      <footer className="statusbar">
        <button className={status?.err ? 'err' : ''} onClick={() => panel('console')} title="Abrir console">
          {status?.err ? <CircleAlert size={13} /> : <Check size={13} />}
          <span>{status?.text ?? 'Pronto'}</span>
        </button>
        <div className="grow" />
        {(starting || cs.compiling || editing) && (
          <>
            <span>
              {starting ? 'Preparando jogo…' : editing ? 'Aplicando ferramenta…' : 'Compilando C#…'}
            </span>
            <i />
          </>
        )}
        <button onClick={() => void check()} disabled={playing || cs.compiling}>
          Verificar
        </button>
        <i />
        {busy
          ? 'Salvando…'
          : materials.dirty
            ? 'Material em edição'
            : dirty
              ? 'Alterações pendentes'
              : 'Salvo'}
        <i />
        Somnium {VERSION}
      </footer>
      <div className="files upload-input" hidden>
        <input
          ref={uploadInput}
          type="file"
          accept={accept + ',.cs'}
          multiple
          onChange={(ev) => {
            void upload(Array.from(ev.target.files ?? []), replacementId.current)
            ev.target.value = ''
          }}
        />
      </div>
      {menus.element}
      {layout.modal}
      {gameView.modal}
      {sets.modal}
      {dialog === 'search' && (
        <GlobalSearch
          p={p}
          scene={s}
          menus={menuItems}
          close={close}
          inspect={(scene, id) => {
            if (scene !== s.id) openScene(scene)
            select(id)
            focusSelection()
          }}
          showFile={(folder, id, open) => {
            if (open && folder === 'scripts') cs.open(id)
            else if (open && folder === 'scenes') openScene(id)
            else panel(folder, id)
          }}
        />
      )}
      {cs.modal}
      {prefabs.modal}
      {materials.modal}
      {drag && <div className="drop">Solte os arquivos para importar</div>}
      {dialog === 'new' && <CreateMenu close={close} create={create} />}
      {dialog === 'settings' && (
        <SettingsDialog
          p={p}
          close={close}
          apply={(next) =>
            edit((_, p) => {
              Object.assign(p, next)
            })
          }
        />
      )}
      {dialog === 'export' && <ExportDialog p={p} close={close} log={log} />}
      {dialog === 'help' && <Help close={close} chapter={chapter} />}
      {dialog === 'conflict' && (
        <Modal
          title="Projeto alterado em outra janela"
          close={() => {
            if (!autosaving.current) close()
          }}
          actions={
            <>
              <button className="btn" disabled={busy} onClick={close}>
                Continuar editando
              </button>
              <button
                className="btn primary"
                disabled={busy || !name.trim()}
                onClick={() => void save(true, false, true)}
              >
                Salvar cópia e voltar ao Hub
              </button>
            </>
          }
        >
          <p>
            A versão de “{p.name}” na biblioteca foi preservada. Guarde suas alterações em um novo projeto.
          </p>
          <label className="stack">
            Nome da cópia
            <input
              autoFocus
              value={name}
              maxLength={256}
              disabled={busy}
              onFocus={(ev) => ev.currentTarget.select()}
              onChange={(ev) => rename(ev.target.value)}
            />
          </label>
          {fault && (
            <p className="err" role="alert">
              {fault}
            </p>
          )}
        </Modal>
      )}
      {dialog === 'back' && (
        <Modal
          title="Salvar antes de sair?"
          close={() => {
            if (!autosaving.current) close()
          }}
          actions={
            <>
              <button
                className="btn clear danger"
                disabled={busy}
                onClick={() => {
                  storage.dirty(false)
                  back()
                }}
              >
                Descartar
              </button>
              <button className="btn" disabled={busy} onClick={close}>
                Cancelar
              </button>
              <button className="btn primary" disabled={busy} onClick={() => void save(true)}>
                Salvar e sair
              </button>
            </>
          }
        >
          Há alterações no projeto “{p.name}”.{fault && <p className="err">{fault}</p>}
        </Modal>
      )}
      {dialog === 'confirm' && (
        <Modal
          title={confirm.current.title}
          close={close}
          actions={
            <>
              <button className="btn" onClick={close}>
                Cancelar
              </button>
              <button
                className="btn danger"
                onClick={() => {
                  confirm.current.yes()
                  close()
                }}
              >
                Excluir
              </button>
            </>
          }
        >
          {confirm.current.body}
        </Modal>
      )}
      {(dialog === 'scene' || dialog === 'rename') && (
        <Modal
          title={dialog === 'scene' ? 'Nova cena' : 'Renomear arquivo'}
          close={close}
          actions={
            <>
              <button className="btn" onClick={close}>
                Cancelar
              </button>
              <button
                className="btn primary"
                disabled={!name.trim() || duplicateName}
                onClick={() => (dialog === 'scene' ? createScene() : confirmName())}
              >
                {dialog === 'rename' ? 'Renomear' : 'Criar'}
              </button>
            </>
          }
        >
          <div className="fields">
            <label className="stack">
              Nome
              <input
                autoFocus
                maxLength={256}
                onFocus={(ev) => ev.currentTarget.select()}
                onKeyDown={(ev) => {
                  if (ev.key === 'Enter' && name.trim()) dialog === 'scene' ? createScene() : confirmName()
                }}
                value={name}
                onChange={(ev) => rename(ev.target.value)}
              />
            </label>
            {duplicateName && <small className="err">Já existe um prefab com esse nome.</small>}
            {dialog === 'scene' && (
              <Select
                value={dimension}
                change={(v) => dimensionSet(v === '2D' ? '2D' : '3D')}
                options={[
                  ['2D', '2D'],
                  ['3D', '3D'],
                ]}
              />
            )}
          </div>
        </Modal>
      )}
      {toast}
    </div>
  )
}
