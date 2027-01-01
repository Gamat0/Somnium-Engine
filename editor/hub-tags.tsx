import { useEffect, useId, useRef, useState } from 'react'
import { Tags } from 'lucide-react'
import { config, type Summary } from './storage'
import { Modal } from './ui'
import './hub-tag-editor.css'

export type HubTags = Record<string, string[]>

const maxTags = 5
const maxLength = 24
const clean = (s: string) =>
  s
    .trim()
    .replace(/^[#\s]+/u, '')
    .normalize('NFC')
export const tagKey = (tag: string) => clean(tag).toLocaleLowerCase('pt-BR').normalize('NFC')

// Ao ler preferências antigas, recupere as etiquetas válidas. Na edição, avise
// sobre cada limite antes de gravar, sem truncar o que foi digitado.
function parseTags(values: unknown[]) {
  const unique = new Map<string, string>()
  let error = ''
  for (const value of values) {
    if (typeof value !== 'string') continue
    const tag = clean(value)
    if (!tag) continue
    if (/[,;\p{Cc}]/u.test(tag)) {
      error = 'Remova os caracteres de controle das etiquetas.'
      continue
    }
    if (tag.length > maxLength) {
      error = 'Use no máximo 24 caracteres por etiqueta.'
      continue
    }
    const key = tagKey(tag)
    if (unique.has(key)) continue
    if (unique.size >= maxTags) {
      error = 'Use até cinco etiquetas por projeto.'
      continue
    }
    unique.set(key, tag)
  }
  return { labels: [...unique.values()], error }
}

function loadTags(fallback: HubTags): HubTags {
  const raw = config.read<unknown>('tags', fallback)
  const result: HubTags = Object.create(null)
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return fallback
  for (const [id, value] of Object.entries(raw)) {
    if (!id || !Array.isArray(value)) continue
    const { labels } = parseTags(value)
    if (labels.length) result[id] = labels
  }
  return result
}

export const readTags = (): HubTags => loadTags(Object.create(null))
export const tagsFor = (tags: HubTags, projectId: string): string[] =>
  Object.hasOwn(tags, projectId) && Array.isArray(tags[projectId]) ? tags[projectId] : []

type TagEditorProps = {
  project: Summary
  tags: HubTags
  close: () => void
  saved: (next: HubTags) => void
}

export function TagEditor({ project, tags, close, saved }: TagEditorProps) {
  const formId = useId()
  const input = useRef<HTMLInputElement>(null)
  const [text, setText] = useState(() => tagsFor(tags, project.id).join(', '))
  const [failure, setFailure] = useState('')
  const { labels, error } = parseTags(text.split(/[,;]/))
  const known = new Map<string, string>()
  for (const entries of Object.values(tags))
    for (const tag of entries) {
      const key = tagKey(tag)
      if (!known.has(key)) known.set(key, tag)
    }
  const suggestions = [...known.values()].sort((a, b) => a.localeCompare(b, 'pt-BR'))
  useEffect(() => {
    input.current?.focus()
    input.current?.select()
  }, [])

  function edit(value: string) {
    setText(value)
    setFailure('')
  }
  function submit() {
    if (error) return
    // Outra janela pode ter alterado as etiquetas de outros projetos.
    const next: HubTags = Object.assign(Object.create(null), loadTags(tags))
    if (labels.length) next[project.id] = labels
    else delete next[project.id]
    try {
      config.set('tags', next)
    } catch {
      setFailure(
        'Não foi possível salvar as etiquetas. Confira o armazenamento do navegador e tente de novo.',
      )
      return
    }
    saved(next)
  }

  return (
    <Modal
      title="Editar etiquetas"
      wide="hub-tag-editor"
      close={close}
      actions={
        <>
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button className="btn primary" type="submit" form={formId} disabled={!!error}>
            Salvar
          </button>
        </>
      }
    >
      <form
        id={formId}
        onSubmit={(event) => {
          event.preventDefault()
          submit()
        }}
      >
        <div className="row">
          <Tags size={17} />
          <strong title={project.name}>{project.name}</strong>
        </div>
        <div className="row">
          <label htmlFor={formId + '-input'}>Etiquetas</label>
          <small>
            {labels.length} / {maxTags}
          </small>
        </div>
        <input
          ref={input}
          id={formId + '-input'}
          autoComplete="off"
          spellCheck={false}
          placeholder="Ex. #Estudo, 3D"
          value={text}
          aria-invalid={!!error}
          aria-describedby={formId + '-hint' + (error || failure ? ' ' + formId + '-error' : '')}
          onChange={(event) => edit(event.target.value)}
        />
        <small id={formId + '-hint'}>
          Separe os nomes por vírgula ou ponto e vírgula. Use até 24 caracteres por etiqueta. Deixe em branco
          para remover todas.
        </small>
        {(error || failure) && (
          <div id={formId + '-error'} role="alert" className="err">
            {error || failure}
          </div>
        )}
        {suggestions.length > 0 && (
          <fieldset>
            <legend>Etiquetas da biblioteca</legend>
            <div>
              {suggestions.map((tag) => {
                const key = tagKey(tag)
                const active = labels.some((label) => tagKey(label) === key)
                return (
                  <button
                    key={key}
                    type="button"
                    aria-pressed={active}
                    disabled={!!error || (!active && labels.length >= maxTags)}
                    onClick={() => {
                      const next = active ? labels.filter((label) => tagKey(label) !== key) : [...labels, tag]
                      edit(next.join(', '))
                    }}
                  >
                    #{tag}
                  </button>
                )
              })}
            </div>
          </fieldset>
        )}
      </form>
    </Modal>
  )
}
