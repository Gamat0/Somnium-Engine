import { useLayoutEffect, useRef, useState } from 'react'
import { EditorState, Transaction } from '@codemirror/state'
import {
  EditorView,
  keymap,
  lineNumbers,
  highlightActiveLine,
  drawSelection,
  highlightSpecialChars,
} from '@codemirror/view'
import { history, historyKeymap, defaultKeymap, indentWithTab } from '@codemirror/commands'
import { StreamLanguage, bracketMatching, indentOnInput } from '@codemirror/language'
import {
  autocompletion,
  completionKeymap,
  closeBrackets,
  closeBracketsKeymap,
  completeFromList,
} from '@codemirror/autocomplete'
import { searchKeymap } from '@codemirror/search'
import { lintGutter, linter } from '@codemirror/lint'
import { oneDark } from '@codemirror/theme-one-dark'
import { lua } from '@codemirror/legacy-modes/mode/lua'
import { BookOpen, CodeXml, Download, FileUp } from 'lucide-react'
import { Kernel } from '../engine/kernel'
import api from '../engine/api.lua'
import type { Entity } from '../engine/model'
import { part } from '../engine/model'
import { Icon, Modal, textError } from './ui'
import { saveScript } from './storage'

const options = [...api.matchAll(/^function (\w+)(\(.*?\))/gm)].map(([, label, detail]) => ({
  label,
  detail,
  type: 'function',
}))
const complete = completeFromList([
  ...options,
  ...['start', 'update', 'enter', 'exit', 'interact', 'click'].map((label) => ({ label, type: 'method' })),
])

function Code({ src, set }: { src: string; set: (value: string) => void }) {
  const host = useRef<HTMLDivElement>(null)
  const editor = useRef<EditorView>(null)
  const onChange = useRef(set)
  onChange.current = set
  useLayoutEffect(() => {
    const kernel = new Kernel()
    const view = new EditorView({
      parent: host.current!,
      doc: src,
      extensions: [
        EditorView.contentAttributes.of({ 'aria-label': 'Script Lua', spellcheck: 'false' }),
        EditorState.tabSize.of(2),
        oneDark,
        StreamLanguage.define(lua),
        highlightActiveLine(),
        history(),
        lineNumbers(),
        drawSelection(),
        highlightSpecialChars(),
        indentOnInput(),
        bracketMatching(),
        closeBrackets(),
        autocompletion({ override: [complete] }),
        keymap.of([
          ...completionKeymap,
          ...closeBracketsKeymap,
          ...defaultKeymap,
          ...historyKeymap,
          ...searchKeymap,
          indentWithTab,
        ]),
        lintGutter(),
        linter(
          (v) => {
            try {
              kernel.check(v.state.doc.toString())
              return []
            } catch (e) {
              const message = textError(e)
              const index = Number(message.match(/jogo:(\d+)/)?.[1]) || 1
              const line = v.state.doc.line(Math.min(index, v.state.doc.lines))
              return [{ from: line.from, to: line.to, severity: 'error', message }]
            }
          },
          { delay: 420 },
        ),
        EditorView.updateListener.of((update) => {
          if (
            update.docChanged &&
            update.transactions.some((t) => t.annotation(Transaction.addToHistory) !== false)
          ) {
            onChange.current(update.state.doc.toString())
          }
        }),
      ],
    })
    editor.current = view
    return () => {
      view.destroy()
      editor.current = null
      kernel.dispose()
    }
  }, [])
  useLayoutEffect(() => {
    const v = editor.current
    if (v && v.state.doc.toString() !== src) {
      v.dispatch({
        changes: { from: 0, to: v.state.doc.length, insert: src },
        annotations: Transaction.addToHistory.of(false),
      })
    }
  }, [src])
  return <div className="lua" ref={host} />
}
export function Script({
  e,
  change,
  help,
}: {
  e?: Entity
  change: (patch: Partial<Entity>, group?: string) => void
  help: () => void
}) {
  const [notice, show] = useState('')
  const [file, source] = useState<string>()
  const input = useRef<HTMLInputElement>(null)
  if (!e) return <p className="hint">Selecione um objeto na hierarquia para editar um script.</p>
  if (!e.script)
    return (
      <div className="file-empty">
        <button className="btn" onClick={() => change({ script: part('script') })}>
          <CodeXml />
          Adicionar script a {e.name}
        </button>
      </div>
    )
  const code = e.script.code
  const update = (v: string) => change({ script: { code: v } }, e.id + '.code')
  async function load(f: File) {
    if (f.size > 131071) throw Error('Arquivo acima do limite de 128 KiB.')
    const value = await f.text()
    if (value.length > 80000 || value.includes('\0')) throw Error('Use texto UTF-8 de até 80 mil caracteres.')
    source(value)
  }
  return (
    <div className="code-panel">
      <div className="row">
        <CodeXml size={14} />
        <span>{e.name}.lua</span>
        <div className="grow" />
        <input
          type="file"
          ref={input}
          hidden
          accept=".lua,.txt"
          onChange={(ev) => {
            const f = ev.target.files?.[0]
            ev.target.value = ''
            if (f) load(f).catch((err) => show(textError(err)))
          }}
        />
        <Icon icon={FileUp} title="Carregar arquivo Lua" onClick={() => input.current?.click()} />
        <Icon
          icon={Download}
          title="Exportar arquivo Lua"
          onClick={() =>
            saveScript(e.name, code)
              .then((p) => show('Script exportado em ' + p))
              .catch((err) => show(textError(err)))
          }
        />
        <button onClick={help}>
          <BookOpen size={13} />
          Consultar API
        </button>
      </div>
      <Code key={e.id} src={code} set={update} />
      {notice && (
        <Modal close={() => show('')} title="Arquivo Lua">
          <p className="path">{notice}</p>
        </Modal>
      )}
      {file !== undefined && (
        <Modal
          title="Substituir script?"
          close={() => source(undefined)}
          actions={
            <>
              <button className="btn" onClick={() => source(undefined)}>
                Cancelar
              </button>
              <button
                className="btn primary"
                onClick={() => {
                  update(file)
                  source(undefined)
                }}
              >
                Importar Lua
              </button>
            </>
          }
        >
          O script ficará incorporado ao objeto {e.name}. Você pode desfazer essa edição.
        </Modal>
      )}
    </div>
  )
}
