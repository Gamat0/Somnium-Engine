import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Archive,
  ArrowDown,
  ArrowRight,
  ArrowUp,
  BookOpen,
  ChevronRight,
  Clock3,
  Copy,
  Ellipsis,
  ExternalLink,
  FileDown,
  FileUp,
  Folder,
  FolderOpen,
  Grid2X2,
  History,
  LayoutTemplate,
  List,
  Monitor,
  Plus,
  RotateCcw,
  Search,
  Settings2,
  Star,
  Tags,
  X,
} from 'lucide-react'
import { id, VERSION } from '../engine/model'
import type { Project } from '../engine/model'
import { config, readProject, windows, storage, summary, deliver } from './storage'
import type { Summary } from './storage'
import { makeProject } from './templates'
import type { Template } from './templates'
import type { TemplateLook } from './template-looks'
import { Icon, Modal, Field, Select, textError, useToast } from './ui'
import { Help, chapterIndex } from './help'
import { baseName, Cover, Creator, Dimension, Examples, Models } from './hub-models'
import { TagEditor, readTags, tagsFor, type HubTags } from './hub-tags'
import {
  ActiveFilters,
  FilterButton,
  FilterPopup,
  ProjectTags,
  TagNavigation,
  noFilters,
  projectMatcher,
  tagIndex,
  type FilterControls,
  type Picker,
} from './hub-filters'
import logo from '../art/mark.svg'
import hero from '../build/art/identity.png'

const sections = { projects: 'Projetos', templates: 'Modelos', favorites: 'Favoritos', archive: 'Arquivados' }
type Page = keyof typeof sections
const dateFormat = new Intl.DateTimeFormat('pt-BR', {
  month: 'short',
  day: 'numeric',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})
const savedAt = (time: number) =>
  Number.isFinite(new Date(time).getTime()) ? dateFormat.format(time) : 'Data indisponível'
const collator = new Intl.Collator('pt-BR', { numeric: true, sensitivity: 'base' })
const sceneCount = (p: Summary) => (p.scenes === 1 ? '1 cena' : p.scenes + ' cenas')
// O nome no arquivo também dá título ao jogo. Diferencie projetos homônimos
// só na biblioteca, sem renomear a autoria ou o arquivo exportado.
type LibraryEntry = Summary & { identity?: string }
const libraryTitle = (p: LibraryEntry) => (p.identity ? p.name + ' · ' + p.identity : p.name)
function libraryEntries(projects: Summary[]): LibraryEntry[] {
  const names = new Set<string>()
  const repeated = new Set<string>()
  for (const p of projects) {
    if (names.has(p.name)) repeated.add(p.name)
    names.add(p.name)
  }
  return projects.map((p) => {
    if (!repeated.has(p.name)) return p
    const label = config.read('imported.' + p.id, false) ? 'Importado' : 'ID'
    return { ...p, identity: label + ' ' + p.id.slice(0, 8) }
  })
}

export const preferences = () =>
  config.read('prefs', { autosave: false, grid: true, snap: false, step: 0.5, stats: false })

function Welcome({
  last,
  busy,
  resume,
  guide,
}: {
  last?: LibraryEntry
  busy: boolean
  resume: (p: Summary) => void
  guide: () => void
}) {
  if (last)
    return (
      <section className="welcome resume">
        <History size={16} />
        <span>Último projeto salvo</span>
        <h2 title={libraryTitle(last)}>{libraryTitle(last)}</h2>
        <button className="link" disabled={busy} onClick={() => resume(last)}>
          Continuar editando <ArrowRight size={15} />
        </button>
      </section>
    )
  return (
    <section className="welcome">
      <img className="welcome-art" alt="" draggable={false} src={hero} />
      <div className="intro">
        <h2>Bem-vindo à Somnium</h2>
        <p>Aprenda a editar uma cena e exporte seu primeiro jogo com o modelo Rota das Estrelas.</p>
        <div className="row">
          <button className="btn" onClick={guide}>
            Abrir guia rápido <ArrowRight />
          </button>
          <span className="guide-time">
            <Clock3 size={14} />
            10 min
          </span>
        </div>
      </div>
    </section>
  )
}

type LibraryProps = {
  page: Exclude<Page, 'templates'>
  projects: LibraryEntry[]
  tags: HubTags
  controls: FilterControls
  fav: string[]
  busy: boolean
  toggle: (key: string) => void
  manage: (p: Summary, trigger: HTMLElement) => void
  enter: (p: Summary) => void
}
function Library({ page, projects, tags, controls, fav, busy, enter, toggle, manage }: LibraryProps) {
  const { filters, change } = controls
  const { query, favorites, tag, mode } = filters
  const filtering = !!(query.trim() || favorites || mode || tag !== null)
  const [sort, order] = useState(() => config.read('sort', 'time'))
  const [layout, arrange] = useState(() => config.read('view', 'list'))
  const input = useRef<HTMLInputElement>(null)
  const matches = projectMatcher(filters, tags, fav)
  const byTitle = (p: LibraryEntry) => matches(query && p.identity ? { ...p, name: libraryTitle(p) } : p)
  const list = projects.filter(byTitle).sort((a, b) => {
    switch (sort) {
      case 'name':
        return collator.compare(a.name, b.name)
      case 'name-desc':
        return collator.compare(b.name, a.name)
      case 'oldest':
        return a.updated - b.updated
      default:
        return b.updated - a.updated
    }
  })
  useEffect(() => {
    function key(e: KeyboardEvent) {
      if (
        (e.ctrlKey || e.metaKey) &&
        e.key.toLowerCase() === 'k' &&
        !document.querySelector('dialog[open]')
      ) {
        e.preventDefault()
        input.current?.select()
      }
    }
    window.addEventListener('keydown', key)
    return () => window.removeEventListener('keydown', key)
  }, [])
  const setView = (v: string) => {
    arrange(v)
    config.set('view', v)
  }
  const setOrder = (value: string) => {
    order(value)
    config.set('sort', value)
  }
  const sortHeading = (label: string, asc: string, desc: string, next: string) => {
    const ascending = sort === asc
    const descending = sort === desc
    const Direction = ascending ? ArrowUp : ArrowDown
    return (
      <button
        onClick={() => setOrder(ascending ? desc : descending ? asc : next)}
        aria-label={`Ordenar por ${label}${ascending ? ', ordem crescente' : descending ? ', ordem decrescente' : ''}`}
      >
        {label}
        {(ascending || descending) && <Direction size={14} />}
      </button>
    )
  }
  const clear = () => {
    change({ query: '' })
    input.current?.focus()
  }
  const moveSelection = (event: React.KeyboardEvent<HTMLButtonElement>) => {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
    const grid = layout === 'grid'
    const horizontal = event.key === 'ArrowLeft' || event.key === 'ArrowRight'
    if (horizontal ? !grid : !['ArrowUp', 'ArrowDown', 'Home', 'End'].includes(event.key)) return
    event.preventDefault()
    const parent = event.currentTarget.closest('.record')!.parentElement!
    const buttons = [...parent.querySelectorAll<HTMLButtonElement>('.record-open')]
    const current = buttons.indexOf(event.currentTarget)
    const columns = grid ? getComputedStyle(parent).gridTemplateColumns.split(' ').length : 1
    let next = current
    switch (event.key) {
      case 'Home':
        next = 0
        break
      case 'End':
        next = buttons.length - 1
        break
      case 'ArrowRight':
        next++
        break
      case 'ArrowLeft':
        next--
        break
      case 'ArrowUp':
        next -= columns
        break
      case 'ArrowDown':
        if (Math.floor(current / columns) < Math.floor((buttons.length - 1) / columns))
          next = Math.min(current + columns, buttons.length - 1)
        break
    }
    if (next < 0 && event.key === 'ArrowUp') input.current?.focus()
    else buttons[next]?.focus()
  }
  const EmptyIcon = filtering ? Search : page === 'favorites' ? Star : Archive
  return (
    <section className="library" aria-label="Projetos da biblioteca">
      <div className="shelf">
        <div className="search">
          <Search size={16} />
          <input
            aria-label="Buscar projetos"
            aria-keyshortcuts="Control+k Meta+k"
            ref={input}
            placeholder="Buscar projetos ou #etiquetas"
            value={query}
            onChange={(e) => change({ query: e.target.value })}
            onKeyDown={(e) => {
              if (e.nativeEvent.isComposing) return
              if (e.key === 'Escape') {
                if (query) clear()
                else change(noFilters)
              }
              if (e.key === 'Enter' && list.length && !busy) enter(list[0])
              if (e.key === 'ArrowDown' && list.length) {
                e.preventDefault()
                input.current?.closest('.library')?.querySelector<HTMLButtonElement>('.record-open')?.focus()
              }
            }}
          />
          {query ? <Icon icon={X} title="Limpar busca" onClick={clear} /> : <kbd>Ctrl K</kbd>}
        </div>
        <div className="grow" />
        {page !== 'favorites' && (
          <Icon
            title="Somente favoritos"
            icon={Star}
            size={18}
            className="only-favorites"
            aria-pressed={favorites}
            onClick={() => change({ favorites: !favorites })}
          />
        )}
        <FilterButton controls={controls} />
        <Select
          label="Ordenar"
          value={sort}
          change={setOrder}
          options={[
            ['time', 'Recentes'],
            ['oldest', 'Mais antigos'],
            ['name', 'Nome A–Z'],
            ['name-desc', 'Nome Z–A'],
          ]}
        />
        <div className="segment" role="group" aria-label="Exibição dos projetos">
          <Icon
            icon={List}
            title="Lista"
            aria-pressed={layout === 'list'}
            active={layout === 'list'}
            onClick={() => setView('list')}
          />
          <Icon
            icon={Grid2X2}
            title="Grade"
            aria-pressed={layout === 'grid'}
            active={layout === 'grid'}
            onClick={() => setView('grid')}
          />
        </div>
      </div>
      {filtering && <ActiveFilters controls={controls} count={list.length} total={projects.length} />}
      {!list.length && (
        <div className="empty" role="status">
          <EmptyIcon />
          <h2>{filtering ? 'Nenhum resultado' : page === 'archive' ? 'Arquivo vazio' : 'Nenhum favorito'}</h2>
          <p>
            {filtering
              ? 'Ajuste a busca ou remova um dos filtros.'
              : page === 'archive'
                ? 'Os projetos que você arquivar aparecerão aqui.'
                : 'Marque a estrela de um projeto para encontrá-lo aqui.'}
          </p>
          {filtering && (
            <button
              className="link"
              onClick={() => {
                change(noFilters)
                input.current?.focus()
              }}
            >
              Limpar filtros
            </button>
          )}
        </div>
      )}
      <div className={layout === 'grid' ? 'cards' : 'records'}>
        {layout === 'list' && list.length > 0 && (
          <div className="record-head">
            {sortHeading('Projeto', 'name', 'name-desc', 'name')}
            <span>Tipo</span>
            <span>Cenas</span>
            <span>Versão do jogo</span>
            {sortHeading('Última alteração', 'oldest', 'time', 'time')}
          </div>
        )}
        {list.map((p) => (
          <article
            className="card record"
            key={p.id}
            aria-label={libraryTitle(p)}
            onContextMenu={(event) => {
              event.preventDefault()
              if (!busy) manage(p, event.currentTarget.querySelector<HTMLButtonElement>('.record-open')!)
            }}
          >
            <button
              className="record-open"
              disabled={busy}
              onClick={() => enter(p)}
              title={libraryTitle(p)}
              onKeyDown={moveSelection}
            >
              <b>{p.name}</b>
              {p.identity && <small className="project-id">{p.identity}</small>}
            </button>
            <Cover item={p.template} mode={p.mode} cover={p.cover} />
            <Dimension mode={p.mode} />
            <ProjectTags labels={tagsFor(tags, p.id)} controls={controls} grid={layout === 'grid'} />
            <span className="project-scenes">{sceneCount(p)}</span>
            <span className="project-version" title={'Versão do jogo • ' + p.version}>
              {p.version}
            </span>
            <span className="project-date">{savedAt(p.updated)}</span>
            <Icon
              className="project-star"
              title="Favorito"
              icon={Star}
              disabled={busy}
              aria-pressed={fav.includes(p.id)}
              onClick={() => toggle(p.id)}
            />
            <Icon
              className="project-more"
              title="Opções do projeto"
              icon={Ellipsis}
              disabled={busy}
              onClick={(event) => manage(p, event.currentTarget)}
            />
          </article>
        ))}
      </div>
    </section>
  )
}

export function Hub({ open }: { open: (p: Project) => void }) {
  const [page, setPage] = useState<Page>('projects')
  const [library, update] = useState<Summary[]>()
  const [fav, favorites] = useState<string[]>(() => config.read('fav', []))
  const [tags, setTags] = useState(readTags)
  const [editingTags, editTags] = useState<Summary>()
  const [filters, setFilters] = useState(noFilters)
  const [picker, setPicker] = useState<Picker>()
  const [hidden, archive] = useState<string[]>(() => config.read('archive', []))
  const [create, choose] = useState<Template | null>(null)
  const [prefs, settings] = useState(false)
  const [pref, setPref] = useState(preferences)
  const [help, manual] = useState(-1)
  const [location, folder] = useState('')
  const [manage, actions] = useState<Summary>()
  const [busy, wait] = useState(true)
  const [error, problem] = useState('')
  const [dropping, drop] = useState(false)
  const upload = useRef<HTMLInputElement>(null)
  const main = useRef<HTMLElement>(null)
  const returnFocus = useRef<HTMLElement | null>(null)
  const { notify, toast } = useToast()
  const run = async (fn: () => Promise<void>) => {
    wait(true)
    problem('')
    try {
      await fn()
    } catch (e) {
      problem(textError(e))
      notify(textError(e), true)
    } finally {
      wait(false)
    }
  }
  const load = () =>
    void run(async () => {
      folder(await storage.root())
      update(await storage.list((s) => notify(s, true)))
    })
  useEffect(load, [])
  useEffect(() => {
    if (manage || editingTags || !returnFocus.current) return
    const trigger = returnFocus.current
    returnFocus.current = null
    if (trigger.isConnected) trigger.focus({ preventScroll: true })
    else main.current?.querySelector<HTMLInputElement>('.shelf input')?.focus()
  }, [manage, editingTags])
  useEffect(() => {
    const sync = (e: StorageEvent) => {
      if (e.key === 'somnium.tags' || e.key === null) setTags(readTags())
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [])
  const navigate = (p: Page) => {
    setPage(p)
    setFilters(noFilters)
    setPicker(undefined)
    main.current?.scrollTo(0, 0)
  }
  const uniqueName = (base: string) => {
    let n = base,
      i = 2
    while (library?.some((p) => p.name === n)) n = base + ' ' + i++
    return n
  }
  const start = (key: Template = 'flat') => {
    problem('')
    choose(key)
  }
  const commit = (key: Template, name: string, look: TemplateLook) =>
    void run(async () => open(await storage.save(makeProject(key, name, look))))
  const enter = (p: Summary) => void run(async () => open(await storage.load(p.id)))
  const importProject = (file: File) =>
    void run(async () => {
      const project = await storage.save(await readProject(file))
      try {
        config.set('imported.' + project.id, true)
      } catch {
        // Sem preferências locais, o identificador ainda distingue os homônimos.
      }
      open(project)
    })
  const toggle = (type: 'archive' | 'fav', key: string) => {
    const current = type === 'fav' ? fav : hidden
    const next = current.includes(key) ? current.filter((k) => k !== key) : [...current, key]
    config.set(type, next)
    if (type === 'fav') favorites(next)
    else {
      archive(next)
      actions(undefined)
    }
  }
  const newCopy = (old: Summary, recover = false) =>
    void run(async () => {
      const obj = recover ? await storage.previous(old.id) : await storage.load(old.id)
      const p = await storage.save({
        ...obj,
        id: id(),
        name: uniqueName(recover ? obj.name : obj.name.slice(0, 225) + ' (cópia)'),
      })
      update([summary(p), ...(library ?? [])])
      actions(undefined)
      navigate('projects')
    })
  const collections = useMemo(() => {
    const archive = new Set(hidden)
    const starred = new Set(fav)
    const rows = libraryEntries(library ?? [])
    const projects = rows.filter((p) => !archive.has(p.id))
    return {
      projects,
      favorites: projects.filter((p) => starred.has(p.id)),
      archive: rows.filter((p) => archive.has(p.id)),
    }
  }, [library, hidden, fav])
  const index = useMemo(
    () => tagIndex(page === 'templates' ? [] : collections[page], tags),
    [page, collections, tags],
  )
  const controls: FilterControls = {
    filters,
    picker,
    show: (next) => setPicker((open) => (open?.anchor === next?.anchor ? undefined : next)),
    change: (patch) => {
      setFilters((current) => ({ ...current, ...patch }))
      main.current?.scrollTo(0, 0)
    },
  }
  const last = collections.projects.reduce<LibraryEntry | undefined>(
    (latest, p) => (!latest || p.updated > latest.updated ? p : latest),
    undefined,
  )
  const canImport = !busy && !create && !prefs && !manage && !editingTags && help < 0
  return (
    <div
      className="hub"
      onDragOver={(e) => {
        if (!e.dataTransfer.types.includes('Files')) return
        e.preventDefault()
        e.dataTransfer.dropEffect = canImport ? 'copy' : 'none'
        if (canImport) drop(true)
      }}
      onDragLeave={(e) => {
        if (!(e.relatedTarget instanceof Node && e.currentTarget.contains(e.relatedTarget))) drop(false)
      }}
      onDrop={(e) => {
        if (!e.dataTransfer.types.includes('Files')) return
        e.preventDefault()
        drop(false)
        if (!canImport) return
        const files = e.dataTransfer.files
        if (files.length !== 1 || !/\.(somnium|json)$/i.test(files[0].name))
          notify('Solte um único arquivo .somnium ou .json.', true)
        else importProject(files[0])
      }}
    >
      <aside>
        <div className="brand" role="img" aria-label="Somnium Hub">
          <img className="symbol" src={logo} alt="" />
          <div>Somnium Hub</div>
        </div>
        <nav aria-label="Biblioteca">
          <h2>Biblioteca</h2>
          {(
            [
              ['projects', Folder],
              ['favorites', Star],
              ['archive', Archive],
            ] as const
          ).map(([key, Glyph]) => (
            <button
              key={key}
              title={sections[key]}
              aria-label={sections[key]}
              aria-current={page === key ? 'page' : undefined}
              onClick={() => navigate(key)}
            >
              <Glyph />
              <span>{sections[key]}</span>
              {!!collections[key].length && <small aria-hidden="true">{collections[key].length}</small>}
            </button>
          ))}
        </nav>
        <nav aria-label="Recursos">
          <h2>Recursos</h2>
          <button
            title="Modelos"
            aria-label="Modelos"
            aria-current={page === 'templates' ? 'page' : undefined}
            onClick={() => navigate('templates')}
          >
            <LayoutTemplate />
            <span>Modelos</span>
          </button>
          <button title="Manual" aria-label="Manual" onClick={() => manual(0)}>
            <BookOpen />
            <span>Manual</span>
          </button>
        </nav>
        <TagNavigation index={index} controls={controls} />
        <div className="grow" />
        <nav aria-label="Aplicativo">
          <button
            title="Preferências"
            aria-label="Preferências"
            onClick={() => {
              problem('')
              settings(true)
            }}
          >
            <Settings2 />
            <span>Preferências</span>
          </button>
        </nav>
        <div className="hub-foot">
          <Monitor size={15} />
          Somnium {VERSION}
          <span>{windows ? 'Windows' : 'Web'}</span>
        </div>
      </aside>

      <main ref={main}>
        <div className="hub-inner">
          <header className="hub-heading">
            <h1>{sections[page]}</h1>
            <div className="grow" />
            <button
              className="btn"
              title="Importar ou soltar um arquivo .somnium ou .json"
              onClick={() => upload.current?.click()}
              disabled={busy}
            >
              <FolderOpen />
              Importar
            </button>
            <button className="btn primary" onClick={() => start()} disabled={busy}>
              <Plus />
              Novo projeto
            </button>
            <input
              type="file"
              accept=".somnium,.json"
              ref={upload}
              hidden
              onChange={(e) => {
                const file = e.target.files?.[0]
                e.target.value = ''
                if (file) importProject(file)
              }}
            />
          </header>
          {!library ? (
            <div className="empty" role="status">
              {busy ? (
                'Abrindo a biblioteca…'
              ) : (
                <>
                  <h2>Não foi possível abrir a biblioteca</h2>
                  <p className="err">{error}</p>
                  <button className="btn" onClick={load}>
                    Tentar novamente
                  </button>
                </>
              )}
            </div>
          ) : (
            <>
              {page === 'projects' && (
                <Welcome last={last} busy={busy} resume={enter} guide={() => manual(0)} />
              )}
              {page === 'templates' ? (
                <Models start={start} busy={busy} />
              ) : page === 'projects' && !last ? (
                <Examples start={start} busy={busy} all={() => navigate('templates')} />
              ) : (
                <Library
                  key={page}
                  page={page}
                  projects={collections[page]}
                  tags={tags}
                  controls={controls}
                  fav={fav}
                  busy={busy}
                  toggle={(key) => toggle('fav', key)}
                  enter={enter}
                  manage={(p, trigger) => {
                    returnFocus.current = trigger
                    problem('')
                    actions(p)
                  }}
                />
              )}
            </>
          )}
        </div>
      </main>

      {picker && <FilterPopup index={index} controls={controls} picker={picker} />}
      {editingTags && (
        <TagEditor
          project={editingTags}
          tags={tags}
          close={() => editTags(undefined)}
          saved={(next) => {
            setTags(next)
            editTags(undefined)
          }}
        />
      )}
      {create && (
        <Creator
          template={create}
          suggestion={uniqueName(baseName(create))}
          pick={start}
          location={location}
          busy={busy}
          error={error}
          close={() => {
            if (!busy) choose(null)
          }}
          commit={(name, look) => commit(create, name, look)}
        />
      )}
      {manage && (
        <Modal title={libraryTitle(manage)} close={() => actions(undefined)}>
          <div className="options hub-options">
            <button
              disabled={busy}
              onClick={() => {
                actions(undefined)
                editTags(manage)
              }}
            >
              <Tags />
              Editar etiquetas
            </button>
            <button disabled={busy} onClick={() => newCopy(manage)}>
              <Copy />
              Duplicar projeto
            </button>
            <button
              disabled={busy}
              onClick={() =>
                void run(async () => {
                  const dest = await deliver(await storage.load(manage.id), 'copy')
                  actions(undefined)
                  notify('Cópia salva em ' + dest.path)
                })
              }
            >
              <FileDown />
              Exportar arquivo .somnium
            </button>
            {windows ? (
              <button
                disabled={busy}
                onClick={() =>
                  void run(async () => {
                    await storage.show('backups')
                  })
                }
              >
                <RotateCcw />
                Abrir pasta de backups
              </button>
            ) : (
              <button disabled={busy} onClick={() => newCopy(manage, true)}>
                <RotateCcw />
                Recuperar versão anterior como cópia
              </button>
            )}
            <button disabled={busy} onClick={() => toggle('archive', manage.id)}>
              <Archive />
              {hidden.includes(manage.id) ? 'Restaurar' : 'Arquivar'}
            </button>
            {error && (
              <p className="err" role="alert">
                {error}
              </p>
            )}
            <small className="path">
              {sceneCount(manage)} · {manage.mode} · Versão do jogo {manage.version}
            </small>
          </div>
        </Modal>
      )}
      {prefs && (
        <Modal
          title="Preferências"
          close={() => settings(false)}
          actions={
            <button className="btn primary" onClick={() => settings(false)}>
              Concluir
            </button>
          }
        >
          <div className="fields prefs">
            {(
              [
                ['autosave', 'Salvar após 10 s sem editar'],
                ['grid', 'Mostrar grade ao abrir a cena'],
                ['snap', 'Encaixar na grade'],
                ['stats', 'Mostrar desempenho ao jogar'],
              ] as const
            ).map(([key, label]) => (
              <Field key={key} label={label}>
                <input
                  type="checkbox"
                  checked={pref[key]}
                  onChange={(e) => {
                    const next = { ...pref, [key]: e.target.checked }
                    setPref(next)
                    config.set('prefs', next)
                  }}
                />
              </Field>
            ))}
            <hr />
            <b>Local dos projetos</b>
            <small className="path">
              <Folder size={15} />
              {location}
            </small>
            {windows && (
              <button
                className="btn"
                onClick={() =>
                  void run(async () => {
                    await storage.show()
                  })
                }
              >
                <ExternalLink />
                Abrir pasta
              </button>
            )}
            {error && (
              <p className="err" role="alert">
                {error}
              </p>
            )}
            <hr />
            <div className="row">
              <Monitor size={17} />
              Somnium {VERSION} · {windows ? 'Windows x64' : 'Navegador'}
            </div>
            <button className="link" onClick={() => manual(chapterIndex.licencas)}>
              Código aberto e licenças <ChevronRight size={15} />
            </button>
          </div>
        </Modal>
      )}
      {help >= 0 && <Help close={() => manual(-1)} chapter={help} />}
      {dropping && (
        <div className="hub-drop">
          <FileUp size={36} />
          Solte o projeto para importar uma cópia<small>.somnium ou .json</small>
        </div>
      )}
      {toast}
    </div>
  )
}
