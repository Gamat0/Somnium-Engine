// SPDX-License-Identifier: MIT
import { useMemo, useState } from 'react'
import { FileCode2, FileDiff, Check } from 'lucide-react'
import type { CSharpSource } from '../engine/model'
import { Modal } from './ui'

// Para o diálogo basta saber o primeiro e o último ponto de divergência.
// O custo é linear até mesmo ao comparar dois arquivos muito diferentes.
function changes(previous: string, current: string) {
  const before = previous.replaceAll('\r\n', '\n').split('\n'),
    after = current.replaceAll('\r\n', '\n').split('\n')
  let start = 0,
    end = 0
  while (start < before.length && start < after.length && before[start] === after[start]) start++
  while (
    end < Math.min(before.length, after.length) - start &&
    before[before.length - 1 - end] === after[after.length - 1 - end]
  )
    end++
  const around = (lines: string[]) => {
    const head = lines.slice(Math.max(0, start - 2), start)
    const rest = lines.slice(start, lines.length - end)
    return {
      head: head.join('\n'),
      change: rest.join('\n'),
      tail: end ? lines.slice(-end).slice(0, 2).join('\n') : '',
    }
  }
  return { start: start + 1, before: around(before), after: around(after) }
}
function Code({ part }: { part: ReturnType<typeof changes>['before'] }) {
  return (
    <pre>
      {part.head && part.head + '\n'}
      <mark>{part.change || ' '}</mark>
      {part.tail && '\n' + part.tail}
    </pre>
  )
}
type Props = {
  files: CSharpSource[]
  patch: CSharpSource[]
  apply: (files: CSharpSource[]) => void
  close: () => void
}
export function ScriptMerge({ files, patch, apply, close }: Props) {
  const [visible, compare] = useState(patch[0])
  const [selected, set] = useState(() => new Set(patch.map((f) => f.id)))
  const byId = useMemo(() => new Map(files.map((f) => [f.id, f])), [files])
  const old = byId.get(visible.id)
  const diff = useMemo(() => changes(old?.code ?? '', visible.code), [old, visible])
  const toggle = (id: string) => {
    const next = new Set(selected)
    if (next.has(id)) next.delete(id)
    else next.add(id)
    set(next)
  }
  return (
    <Modal
      wide="cs-merge"
      title="Revisar scripts C#"
      close={close}
      actions={
        <>
          <small>
            {selected.size} de {patch.length} selecionados
          </small>
          <div className="grow" />
          <button className="btn" onClick={close}>
            Cancelar
          </button>
          <button
            className="btn primary"
            disabled={!selected.size}
            onClick={() => apply(patch.filter((f) => selected.has(f.id)))}
          >
            <Check />
            Aplicar alterações
          </button>
        </>
      }
    >
      <p>
        Confira as mudanças antes de aplicar. Os componentes mantêm seus valores. Arquivos ausentes continuam
        no projeto. Use Ctrl + Z na cena para desfazer a atualização.
      </p>
      <div className="cs-compare">
        <aside>
          {patch.map((f) => {
            const exists = byId.has(f.id)
            const Icon = exists ? FileDiff : FileCode2
            return (
              <div className={visible === f ? 'chosen' : ''} key={f.id}>
                <input
                  type="checkbox"
                  aria-label={'Incluir ' + f.name}
                  checked={selected.has(f.id)}
                  onChange={() => toggle(f.id)}
                />
                <button title={f.name} onClick={() => compare(f)}>
                  <Icon size={16} />
                  <span>{f.name}</span>
                  <small>{exists ? 'Alterado' : 'Novo'}</small>
                </button>
              </div>
            )
          })}
        </aside>
        <section>
          <strong>{visible.name}</strong>
          {old ? <small>Primeira mudança na linha {diff.start}</small> : <small>Novo arquivo</small>}
          {old && (
            <>
              <h4>Projeto atual</h4>
              <Code part={diff.before} />
            </>
          )}
          <h4>Arquivo recebido</h4>
          <Code part={diff.after} />
        </section>
      </div>
    </Modal>
  )
}
