import { useEffect, useRef, useState } from 'react'
import { ArrowRight, Box, Check, ChevronRight, Folder, Layers, Play } from 'lucide-react'
import type { Template } from './templates'
import { makeProject, templates } from './templates'
import { Modal, textError } from './ui'
import { standalone } from '../engine/export'
import { compileScripts, diagnosticText } from '../engine/managed'
import { templateLooks, type TemplateLook } from './template-looks'
import lookout from '../art/looks/lookout.webp'
import tides from '../art/looks/tides.webp'
import archipelago from '../art/looks/archipelago.webp'
import stars from '../art/looks/stars.webp'
import doors from '../art/looks/doors.webp'
import orbit from '../art/looks/orbit.webp'
import boreal from '../art/looks/boreal.webp'
import prism from '../art/looks/prism.webp'
import flat from '../art/scene-2d.svg'
import space from '../art/scene-3d.svg'

const art: Record<string, string> = {
  lookout,
  tides,
  archipelago,
  doors,
  stars,
  orbit,
  boreal,
  prism,
  flat,
  space,
}
const isScene = (key: Template) => key === 'flat' || key === 'space'
const scenes = templates.filter((t) => isScene(t.key))
const games = templates.filter((t) => !isScene(t.key))
type Model = (typeof templates)[number]
type ModelActions = { start: (key: Template) => void; busy: boolean }

const getTemplate = (key: Template) => templates.find((t) => t.key === key)!
export const baseName = (key: Template) => (isScene(key) ? 'Meu jogo' : getTemplate(key).name)

export function Cover({
  item,
  cover,
  mode,
  look = 'original',
}: {
  item: string
  cover?: string
  mode: string
  look?: TemplateLook
}) {
  const sheet = !cover && games.some((t) => t.key === item)
  const row = Math.max(
    0,
    templateLooks.findIndex((t) => t.key === look),
  )
  const fallback = mode === '3D' ? space : flat
  const image = cover || (Object.hasOwn(art, item) ? art[item] : fallback)
  return (
    <span className="cover" aria-hidden="true">
      <img
        alt=""
        draggable={false}
        src={image}
        style={
          sheet
            ? {
                position: 'absolute',
                top: '50%',
                height: 'auto',
                minHeight: templateLooks.length * 100 + '%',
                transform: 'translateY(-' + ((row + 0.5) * 100) / templateLooks.length + '%)',
              }
            : undefined
        }
        onError={(e) => {
          if (e.currentTarget.src !== fallback) e.currentTarget.src = fallback
        }}
      />
    </span>
  )
}

export function Dimension({ mode }: { mode: string }) {
  const Glyph = mode === '3D' ? Box : Layers
  return (
    <span className="dimension">
      <Glyph size={14} />
      {mode}
    </span>
  )
}

function ModelCard({ model: t, start, busy }: ModelActions & { model: Model }) {
  return (
    <button className="card model" onClick={() => start(t.key)} disabled={busy}>
      <Cover item={t.key} mode={t.mode} />
      <span className="card-body">
        <span className="row">
          <b>{t.name}</b>
          {isScene(t.key) ? <ChevronRight size={16} /> : <Dimension mode={t.mode} />}
        </span>
        <span className="caption">{t.description}</span>
      </span>
    </button>
  )
}

export function Examples({ all, ...actions }: ModelActions & { all: () => void }) {
  return (
    <section className="examples">
      <div className="hub-sub">
        <h2>Projetos de exemplo</h2>
        <button className="link" onClick={all}>
          Ver todos os modelos <ChevronRight size={15} />
        </button>
      </div>
      <div className="cards">
        {games.slice(0, 3).map((t) => (
          <ModelCard key={t.key} model={t} {...actions} />
        ))}
      </div>
    </section>
  )
}

export function Models(actions: ModelActions) {
  const [filter, show] = useState('Todos')
  return (
    <>
      <section className="blank-models">
        <div className="hub-sub">
          <h2>Começar do zero</h2>
        </div>
        <div className="cards">
          {scenes.map((t) => (
            <ModelCard key={t.key} model={t} {...actions} />
          ))}
        </div>
      </section>
      <section>
        <div className="hub-sub">
          <h2>Jogos de exemplo</h2>
          <div className="model-filters" role="group" aria-label="Filtrar jogos de exemplo">
            {['Todos', '2D', '3D'].map((mode) => (
              <button key={mode} aria-pressed={mode === filter} onClick={() => show(mode)}>
                {mode}
              </button>
            ))}
          </div>
        </div>
        <div className="cards">
          {games
            .filter((t) => filter === 'Todos' || filter === t.mode)
            .map((t) => (
              <ModelCard key={t.key} model={t} {...actions} />
            ))}
        </div>
      </section>
    </>
  )
}

type CreateProps = {
  template: Template
  suggestion: string
  location: string
  error: string
  busy: boolean
  close: () => void
  pick: (key: Template) => void
  commit: (name: string, look: TemplateLook) => void
}

function Preview({ model, look, close }: { model: Model; look: TemplateLook; close: () => void }) {
  const [url, setUrl] = useState('')
  const [error, setError] = useState('')
  useEffect(() => {
    let url = '',
      disposed = false
    async function prepare() {
      const project = makeProject(model.key, model.name, look)
      if (project.scripts.length) {
        const result = await compileScripts(project.scripts)
        if (!result.ok) throw Error(result.diagnostics.map(diagnosticText).join('\n'))
      }
      if (disposed) return
      url = URL.createObjectURL(new Blob([standalone(project)], { type: 'text/html;charset=utf-8' }))
      setUrl(url)
    }
    void prepare().catch((err) => {
      if (!disposed) setError(textError(err))
    })
    return () => {
      disposed = true
      if (url) URL.revokeObjectURL(url)
    }
  }, [model, look])
  const style = templateLooks.find((t) => t.key === look)!.name
  return (
    <Modal
      title={model.name + ' · ' + style}
      close={close}
      wide="play-template"
      actions={
        <>
          <span>Prévia sem salvar progresso</span>
          <button className="btn primary" onClick={close}>
            Voltar ao modelo
          </button>
        </>
      }
    >
      {url ? (
        <iframe
          title="Testar modelo"
          src={url + '#template'}
          sandbox="allow-scripts allow-pointer-lock"
          allowFullScreen
          onLoad={(event) => event.currentTarget.focus()}
        />
      ) : error ? (
        <p role="alert">{error}</p>
      ) : (
        <p role="status">Preparando o jogo…</p>
      )}
    </Modal>
  )
}

export function Creator({ template, suggestion, location, error, busy, close, pick, commit }: CreateProps) {
  const selected = getTemplate(template)
  const [preview, play] = useState(false)
  const [look, setLook] = useState<TemplateLook>('original')
  const style = isScene(template) ? 'original' : look
  // Uma vez editado, o nome pertence ao usuário, mesmo ao trocar o modelo.
  const [customName, rename] = useState<string>()
  const name = customName ?? suggestion
  const input = useRef<HTMLInputElement>(null)
  const choice = useRef<HTMLButtonElement>(null)
  useEffect(() => {
    input.current?.focus()
    input.current?.select()
  }, [])
  useEffect(() => {
    const showChoice = () => choice.current?.scrollIntoView({ block: 'nearest', inline: 'center' })
    showChoice()
    window.addEventListener('resize', showChoice)
    return () => window.removeEventListener('resize', showChoice)
  }, [template, preview])
  useEffect(() => {
    const run = (e: KeyboardEvent) => {
      if (e.ctrlKey && /^Digit[1-4]$/.test(e.code)) {
        e.preventDefault()
        setLook(templateLooks[Number(e.code.slice(-1)) - 1].key)
      }
      if (e.key === 'F5' && !e.ctrlKey && !e.shiftKey && !e.metaKey) {
        e.preventDefault()
        if (!e.repeat) play(true)
      }
    }
    if (!isScene(template) && !preview && !busy) window.addEventListener('keydown', run)
    return () => window.removeEventListener('keydown', run)
  }, [template, preview, busy])
  if (preview)
    return <Preview key={'preview-' + template} model={selected} look={style} close={() => play(false)} />
  const option = (t: Model) => (
    <button
      key={t.key}
      ref={template === t.key ? choice : null}
      aria-pressed={template === t.key}
      aria-label={isScene(t.key) ? t.name : t.name + ' ' + t.mode}
      onClick={() => {
        if (isScene(t.key)) setLook('original')
        pick(t.key)
      }}
      disabled={busy}
    >
      <Cover item={t.key} mode={t.mode} look={style} />
      <span>{t.name}</span>
      {template === t.key ? <Check size={16} /> : !isScene(t.key) && <small>{t.mode}</small>}
    </button>
  )
  return (
    <Modal
      title="Novo projeto"
      wide="create"
      close={close}
      actions={
        <>
          <button className="btn" disabled={busy} onClick={close}>
            Cancelar
          </button>
          <button className="btn primary" form="new-project" type="submit" disabled={!name.trim() || busy}>
            Criar projeto <ArrowRight />
          </button>
        </>
      }
    >
      <div className="creator">
        <nav aria-label="Escolha um modelo">
          <h3>Começar do zero</h3>
          {scenes.map(option)}
          <h3>Jogos de exemplo</h3>
          {games.map(option)}
        </nav>
        <form
          id="new-project"
          onSubmit={(e) => {
            e.preventDefault()
            if (name.trim() && !busy) commit(name.trim(), style)
          }}
        >
          <Cover item={template} mode={selected.mode} look={style} />
          {!isScene(template) && (
            <div className="look-picker" role="group" aria-label="Estilo visual do projeto">
              {templateLooks.map(({ key, name }) => (
                <button
                  key={key}
                  type="button"
                  disabled={busy}
                  aria-pressed={style === key}
                  onClick={() => setLook(key)}
                >
                  {name}
                </button>
              ))}
            </div>
          )}
          <div aria-live="polite">
            <div className="row">
              <h3>{selected.name}</h3>
              {isScene(template) ? (
                <Dimension mode={selected.mode} />
              ) : (
                <button
                  type="button"
                  className="btn test-model"
                  title="Testar modelo (F5)"
                  disabled={busy}
                  onClick={() => play(true)}
                >
                  <Play size={13} />
                  Testar modelo
                </button>
              )}
            </div>
            <p>{selected.description}</p>
          </div>
          <label className="stack">
            Nome do projeto
            <input
              ref={input}
              value={name}
              autoComplete="off"
              disabled={busy}
              maxLength={100}
              onFocus={(e) => e.target.select()}
              onChange={(e) => rename(e.target.value)}
            />
          </label>
          <small className="path">
            <Folder size={14} />
            {location}
          </small>
          {error && (
            <p role="alert" className="err">
              {error}
            </p>
          )}
        </form>
      </div>
    </Modal>
  )
}
