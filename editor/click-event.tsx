// SPDX-License-Identifier: MIT
import { useMemo } from 'react'
import { MousePointerClick } from 'lucide-react'
import { id } from '../engine/model'
import type { CSharpSource, Entity, Project } from '../engine/model'
import type { Edit } from './history'

const code = (name: string) => `using Somnium;
using Somnium.Events;

public class ${name} : SomniumBehaviour
{
    public UnityEvent aoClicar = new();

    void OnClick() => aoClicar.Invoke();
}
`

function clickScript(files: CSharpSource[]) {
  const taken = new Set(files.map((file) => file.name.toLowerCase()))
  const matches = new Set<string>()
  let existing: CSharpSource | undefined
  for (const file of files) {
    if (!file.code.includes('EventoDeClique')) continue
    const source = file.code.replaceAll('\r\n', '\n')
    // A classe pode ter sido declarada num arquivo com outro nome.
    for (const match of source.matchAll(
      /\b(?:class|struct|interface|enum|record)\s+@?(EventoDeClique\d*)\b/g,
    )) {
      const type = match[1]
      taken.add(type.toLowerCase() + '.cs')
      if (source !== code(type)) continue
      existing ??= file
      matches.add(file.id)
    }
  }
  let name = 'EventoDeClique'
  for (let i = 2; taken.has(name.toLowerCase() + '.cs'); i++) name = 'EventoDeClique' + i
  return { name, existing, matches }
}

export function ClickEventAction({ p, e, edit }: { p: Project; e: Entity; edit: (fn: Edit) => void }) {
  const { name, existing, matches } = useMemo(() => clickScript(p.scripts), [p.scripts])
  if (e.ui?.type !== 'button' || e.components?.some((part) => matches.has(part.script))) return null
  const reason =
    (e.components?.length ?? 0) >= 64
      ? 'Este objeto já tem 64 componentes C#.'
      : !existing && p.scripts.length >= 512
        ? 'O projeto já tem 512 scripts C#.'
        : ''
  const attach = () =>
    edit((scene, project) => {
      const target = scene.entities.find((o) => o.id === e.id)
      if (reason || target?.ui?.type !== 'button') return
      const file = existing ?? { id: id(), name: name + '.cs', code: code(name) }
      if (!existing) project.scripts.push(file)
      target.components ??= []
      target.components.push({ id: id(), script: file.id, enabled: true, values: {} })
    })
  return (
    <>
      <button
        type="button"
        className="btn sub-btn"
        disabled={!!reason}
        onClick={attach}
        title={
          reason ||
          (existing ? 'Usar ' + existing.name : 'Criar ' + name + '.cs') +
            ' e configurar Ao Clicar no Inspetor'
        }
      >
        <MousePointerClick />
        Adicionar evento de clique (C#)
      </button>
      {reason && <small>{reason}</small>}
    </>
  )
}
