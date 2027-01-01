// SPDX-License-Identifier: MIT
import { ArrowUp, ArrowDown, Plus, X } from 'lucide-react'
import type { Entity, Project } from '../engine/model'
import type { Edit } from './history'
import { Icon, Num, Select } from './ui'
import { editScreenPass, maxScreenPasses, passWarning } from './screen-passes'
import type { ScreenEdit, ScreenPass } from './screen-passes'

interface Props {
  p: Project
  e: Entity
  edit: (fn: Edit, group?: string) => void
}

export function ScreenPassControls({ p, e, edit }: Props) {
  if (!e.camera || e.camera.renderType === 'overlay') return null
  const passes = e.camera.screenPasses ?? []
  const options: [string, string][] = p.materials.filter((m) => m.graph).map((m) => [m.id, m.name])
  const apply = (action: ScreenEdit, group?: string) =>
    edit((s, p) => editScreenPass(s, p, e.id, action), group)
  return (
    <div className="camera-stack screen-passes">
      <strong>
        Passes de tela{' '}
        <span>
          {passes.length} / {maxScreenPasses}
        </span>
      </strong>
      {!!passes.length && e.camera.postProcessing === false && (
        <small>Ative o pós-processamento da Base para ver os passes no Jogo.</small>
      )}
      {passes.map((pass, index) => {
        const item = p.materials.find((m) => m.id === pass.material)
        const warning = passWarning(item)
        const set = (patch: Partial<ScreenPass>) =>
          apply(
            { op: 'set', index, patch },
            patch.intensity !== undefined ? e.id + '.intensity.' + index : undefined,
          )
        const title = 'passe ' + (index + 1)
        const intensity = pass.intensity ?? 1
        return (
          <div className="screen-pass" key={index}>
            <div className="stack-row">
              <label>
                <input
                  type="checkbox"
                  aria-label={'Ativar ' + title}
                  checked={pass.enabled !== false}
                  onChange={(ev) => set({ enabled: ev.target.checked })}
                />
                Passe {index + 1}
              </label>
              <Icon
                title={'Subir ' + title}
                icon={ArrowUp}
                disabled={!index}
                onClick={() => apply({ op: 'move', index, by: -1 })}
              />
              <Icon
                title={'Descer ' + title}
                icon={ArrowDown}
                disabled={index === passes.length - 1}
                onClick={() => apply({ op: 'move', index, by: 1 })}
              />
              <Icon title={'Retirar ' + title} icon={X} onClick={() => apply({ op: 'remove', index })} />
            </div>
            <Select
              label={'Material do ' + title}
              value={pass.material}
              options={warning ? [[pass.material, item?.name ?? 'Material ausente'], ...options] : options}
              change={(material) => set({ material })}
            />
            {warning && (
              <small className="screen-warning" role="status">
                {warning}
              </small>
            )}
            <div className="field">
              <span>Força</span>
              <span className="pass-force">
                <input
                  type="range"
                  aria-label={'Ajustar força do ' + title}
                  min={0}
                  max={1}
                  step={0.01}
                  value={intensity}
                  onChange={(ev) => set({ intensity: ev.target.valueAsNumber })}
                />
                <Num
                  label={'Força do ' + title}
                  min={0}
                  max={1}
                  step={0.01}
                  value={intensity}
                  change={(n) => set({ intensity: n })}
                />
              </span>
            </div>
          </div>
        )
      })}
      {passes.length < maxScreenPasses && (
        <>
          {!!options.length && (
            <Select
              label="Adicionar passe de tela"
              value=""
              options={[['', 'Adicionar passe de tela…'], ...options]}
              change={(material) => apply({ op: 'add', material })}
            />
          )}
          <button
            className="btn"
            type="button"
            title={
              p.materials.length >= 1000
                ? 'O projeto já tem 1.000 materiais.'
                : 'Cria um material com grafo e ativa o pós-processamento da Base.'
            }
            disabled={p.materials.length >= 1000}
            onClick={() => apply({ op: 'gray' })}
          >
            <Plus size={14} />
            Criar passe em tons de cinza
          </button>
        </>
      )}
    </div>
  )
}
