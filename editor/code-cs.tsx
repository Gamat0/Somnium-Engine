import { useLayoutEffect, useRef } from 'react'
import { Transaction, EditorState } from '@codemirror/state'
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
import { lintGutter, setDiagnostics } from '@codemirror/lint'
import { oneDark } from '@codemirror/theme-one-dark'
import { csharp } from '@codemirror/legacy-modes/mode/clike'
import type { Diagnostic } from '../engine/managed'

const words =
  'using Somnium SomniumBehaviour public private protected static float double int string bool void if return class new Vector2 Vector3 Color GameObject GetComponent transform position rotation localScale Translate Rotate Input KeyCode Game Debug Time deltaTime Mathf GetAxis GetButtonDown GetKeyDown Rigidbody Renderer Collider Collision AudioSource Start Awake Update FixedUpdate LateUpdate OnClick OnInteract OnTriggerEnter OnTriggerExit OnCollisionEnter OnCollisionExit OnEnable OnDisable OnDestroy Destroy SetActive Range SerializeField Tooltip Header'
const complete = completeFromList(
  words
    .split(' ')
    .map((label) => ({ label, type: label[0] === label[0].toUpperCase() ? 'class' : 'keyword' })),
)

export function SourceEditor({
  src,
  set,
  diagnostics,
  compile,
  target,
}: {
  target?: Diagnostic
  src: string
  set: (s: string) => void
  diagnostics: Diagnostic[]
  compile: () => void
}) {
  const host = useRef<HTMLDivElement>(null)
  const editor = useRef<EditorView>(null)
  const actions = useRef({ set, compile })
  actions.current = { set, compile }
  useLayoutEffect(() => {
    const view = new EditorView({
      parent: host.current!,
      doc: src,
      extensions: [
        EditorView.contentAttributes.of({ 'aria-label': 'Código C#', spellcheck: 'false' }),
        EditorState.tabSize.of(4),
        oneDark,
        StreamLanguage.define(csharp),
        highlightActiveLine(),
        history(),
        lineNumbers(),
        drawSelection(),
        highlightSpecialChars(),
        indentOnInput(),
        bracketMatching(),
        closeBrackets(),
        autocompletion({ override: [complete] }),
        lintGutter(),
        keymap.of([
          {
            key: 'Mod-Enter',
            run: () => {
              actions.current.compile()
              return true
            },
          },
          ...completionKeymap,
          ...closeBracketsKeymap,
          ...defaultKeymap,
          ...historyKeymap,
          ...searchKeymap,
          indentWithTab,
        ]),
        EditorView.updateListener.of((update) => {
          if (
            update.docChanged &&
            update.transactions.some((t) => t.annotation(Transaction.addToHistory) !== false)
          )
            actions.current.set(update.state.doc.toString())
        }),
      ],
    })
    editor.current = view
    return () => {
      view.destroy()
      editor.current = null
    }
  }, [])
  useLayoutEffect(() => {
    const v = editor.current
    if (v && v.state.doc.toString() !== src)
      v.dispatch({
        changes: { from: 0, to: v.state.doc.length, insert: src },
        annotations: Transaction.addToHistory.of(false),
      })
  }, [src])
  useLayoutEffect(() => {
    const v = editor.current
    if (!v) return
    v.dispatch(
      setDiagnostics(
        v.state,
        diagnostics.map((d) => {
          const line = v.state.doc.line(Math.min(Math.max(1, d.line), v.state.doc.lines))
          const from = Math.min(line.to, line.from + Math.max(0, d.column - 1))
          return {
            from,
            to: Math.min(line.to, from + Math.max(d.length, 1)),
            severity: d.severity,
            message: d.code + ' · ' + d.message,
          }
        }),
      ),
    )
  }, [diagnostics])
  useLayoutEffect(() => {
    const v = editor.current
    if (!v || !target) return
    const line = v.state.doc.line(Math.max(1, Math.min(target.line, v.state.doc.lines)))
    const anchor = Math.min(line.to, line.from + Math.max(0, target.column - 1))
    v.dispatch({
      selection: { anchor, head: Math.min(line.to, anchor + target.length) },
      effects: EditorView.scrollIntoView(anchor, { y: 'center' }),
    })
    v.focus()
  }, [target])
  return <div className="lua cs-code" ref={host} />
}
