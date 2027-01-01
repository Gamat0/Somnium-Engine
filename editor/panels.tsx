// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { Clapperboard, CodeXml, FolderOpen, MonitorCog, Search, SquareTerminal } from 'lucide-react'
import { Modal } from './ui'
import { createList, createNames } from './catalog'

export function CreateMenu({ create, close }: { create: (kind: string) => void; close: () => void }) {
  const [filter, query] = useState('')
  const matches = (k: string) => createNames[k][0].toLowerCase().includes(filter.toLowerCase())
  return (
    <Modal title="Adicionar objeto" close={close} wide="object-picker">
      <div className="search">
        <Search size={16} />
        <input
          autoFocus
          placeholder="Buscar objeto"
          value={filter}
          onChange={(e) => query(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              const k = Object.values(createList).flat().find(matches)
              if (k) create(k)
            }
          }}
        />
      </div>
      <div className="object-options">
        {Object.entries(createList).map(([label, items]) => {
          const list = items.filter(matches)
          return list.length ? (
            <div key={label}>
              <h3>{label}</h3>
              <div className="options">
                {list.map((k) => {
                  const [text, Glyph] = createNames[k]
                  return (
                    <button key={k} onClick={() => create(k)}>
                      <Glyph />
                      {text}
                    </button>
                  )
                })}
              </div>
            </div>
          ) : null
        })}
      </div>
    </Modal>
  )
}
export const tabs = {
  project: ['Projeto', FolderOpen],
  console: ['Console', SquareTerminal],
  animator: ['Animação', Clapperboard],
  csharp: ['C#', CodeXml],
  stats: ['Desempenho', MonitorCog],
  script: ['Lua', CodeXml],
} as const
export type Tab = keyof typeof tabs
export { Console, Profiler } from './diagnostics'
export type { Log } from './diagnostics'
export { Timeline } from './timeline'
export { trackLabels } from './timeline.model'
