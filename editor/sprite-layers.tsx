// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { Field } from './ui'

export function SpriteLayers({ value, change }: { value?: number[]; change: (ids?: number[]) => void }) {
  const [draft, edit] = useState<string>()
  const text = draft ?? value?.join(', ') ?? ''
  const parts = text.trim() ? text.split(',').map((p) => p.trim()) : []
  const ids = [...new Set(parts.map(Number))]
  const valid =
    ids.length <= 256 &&
    parts.every((p) => /^-?\d+$/.test(p) && Number(p) >= -2147483648 && Number(p) <= 2147483647)
  function apply() {
    if (draft === undefined || !valid) return
    if (value?.join() !== ids.join()) change(ids)
    edit(undefined)
  }
  return (
    <>
      <Field label="Todas as camadas" title="Afeta somente sprites com Receber luz 2D ligado.">
        <input
          type="checkbox"
          checked={value === undefined}
          onChange={(ev) => {
            edit(undefined)
            change(ev.target.checked ? undefined : [0])
          }}
        />
      </Field>
      {value !== undefined && (
        <>
          <Field
            label="IDs de ordenação"
            title="Separe os IDs por vírgulas. Uma lista vazia não ilumina nenhum sprite."
          >
            <input
              value={text}
              placeholder="Nenhuma camada"
              maxLength={3600}
              aria-invalid={!valid}
              onChange={(ev) => edit(ev.target.value)}
              onBlur={apply}
              onKeyDown={(ev) => {
                if (ev.key === 'Enter') ev.currentTarget.blur()
                if (ev.key === 'Escape') edit(undefined)
              }}
            />
          </Field>
          {!valid && (
            <small className="err" role="alert">
              Use até 256 IDs inteiros de 32 bits separados por vírgulas. A lista anterior foi mantida.
            </small>
          )}
        </>
      )}
    </>
  )
}
