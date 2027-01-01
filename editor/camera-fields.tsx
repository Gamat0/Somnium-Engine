// SPDX-License-Identifier: MIT
import { useState, type ReactNode } from 'react'
import type { Project, Scene, Entity } from '../engine/model'
import { CameraStackControls } from './camera-stack-controls'
import { ScreenPassControls } from './screen-pass-controls'
import type { Edit } from './history'
import { Field, Num, Select } from './ui'
import './camera-fields.css'

type Lens = NonNullable<Entity['camera']>
type Props = {
  p: Project
  s: Scene
  e: Entity
  edit: (fn: Edit, group?: string) => void
  select?: (id: string) => void
  field: (key: keyof Lens, value: unknown) => ReactNode
}
const convertAngle = (degrees: number, ratio: number) =>
  (Math.atan(Math.tan((degrees * Math.PI) / 360) * ratio) * 360) / Math.PI

function Group({ name, children }: { name: string; children: ReactNode }) {
  return (
    <details className="camera-section" open>
      <summary>{name}</summary>
      {children}
    </details>
  )
}

export function CameraFields({ p, s, e, edit, field, select }: Props) {
  const [axis, setAxis] = useState('vertical')
  if (!e.camera) return null
  const lens = e.camera
  const overlay = lens.renderType === 'overlay'
  const ratio = axis === 'horizontal' ? p.width / p.height : 1
  const near = lens.nearClip ?? 0.01
  const far = lens.farClip ?? 5000
  const minFar = Math.max(0.01, near + Math.max(0.001, near * 1e-6))
  const maxNear = Math.min(999999, far - 0.001, far / 1.000001)
  const post = lens.postProcessing !== false
  function update(change: (camera: Lens) => void, key?: keyof Lens) {
    edit(
      (scene) => {
        const camera = scene.entities.find((o) => o.id === e.id)?.camera
        if (camera) change(camera)
      },
      key ? e.id + '.camera.' + key : undefined,
    )
  }
  const projection = (
    <>
      <Group name="Projeção">
        {field('projection', lens.projection)}
        {lens.projection === 'orthographic' ? (
          <Field
            label="Tamanho"
            title="Metade da altura visível em unidades do mundo · Camera.orthographicSize"
          >
            <Num
              label="Tamanho ortográfico"
              value={lens.size / 2}
              min={0.05}
              max={5000}
              change={(v) =>
                update((c) => {
                  c.size = 2 * v
                }, 'size')
              }
            />
          </Field>
        ) : (
          <>
            <Field label="Eixo do FOV" title="O ângulo horizontal usa a proporção da resolução de saída.">
              <Select
                label="Eixo do FOV"
                value={axis}
                change={setAxis}
                options={[
                  ['vertical', 'Vertical'],
                  ['horizontal', 'Horizontal'],
                ]}
              />
            </Field>
            <Field label="Campo de visão" title="Ângulo em graus no eixo escolhido">
              <Num
                key={axis}
                label="Campo de visão"
                value={convertAngle(lens.fov, ratio)}
                min={convertAngle(5, ratio)}
                max={convertAngle(165, ratio)}
                step={0.1}
                change={(v) =>
                  update((c) => {
                    c.fov = Math.max(5, Math.min(165, +convertAngle(v, 1 / ratio).toFixed(6)))
                  }, 'fov')
                }
              />
            </Field>
          </>
        )}
        <Field label="Corte próximo">
          <Num
            label="Corte próximo"
            value={near}
            min={0.001}
            max={maxNear}
            step={0.01}
            change={(v) =>
              update((c) => {
                c.nearClip = v
              }, 'nearClip')
            }
          />
        </Field>
        <Field label="Corte distante">
          <Num
            label="Corte distante"
            value={far}
            min={minFar}
            max={1e6}
            step={1}
            change={(v) =>
              update((c) => {
                c.farClip = v
              }, 'farClip')
            }
          />
        </Field>
        {far < minFar && <small className="err">O corte distante precisa ser maior que o próximo.</small>}
        {(near !== 0.3 || far !== 1000) && (
          <button
            type="button"
            className="btn sub-btn"
            onClick={() =>
              update((c) => {
                c.nearClip = 0.3
                c.farClip = 1000
              })
            }
          >
            Restaurar planos de corte
          </button>
        )}
      </Group>
      <Group name="Renderização">
        {field('cullingMask', lens.cullingMask ?? 65535)}
        {field('renderShadows', lens.renderShadows ?? true)}
        {!overlay && field('postProcessing', post)}
        {!overlay && post && field('fxaa', lens.fxaa ?? false)}
      </Group>
    </>
  )
  return (
    <>
      <CameraStackControls
        s={s}
        e={e}
        edit={edit}
        select={select}
        layerNames={p.layerNames}
        projection={projection}
      />
      {!overlay && (
        <>
          <Group name="Ambiente">
            {field('backgroundColor', lens.backgroundColor ?? s.background)}
            {lens.backgroundColor !== undefined && (
              <button
                type="button"
                className="btn sub-btn"
                onClick={() =>
                  update((c) => {
                    delete c.backgroundColor
                  })
                }
              >
                Usar o fundo da cena
              </button>
            )}
            {post && field('volumeMask', lens.volumeMask ?? 65535)}
            {post && field('volumeAnchor', lens.volumeAnchor ?? '')}
          </Group>
          {post && <ScreenPassControls p={p} e={e} edit={edit} />}
          <Group name="Saída">
            <div className="camera-resolution">
              Resolução{' '}
              <span>
                {p.width} × {p.height}
              </span>
            </div>
            {e.id === s.camera && <small>Câmera principal</small>}
          </Group>
          <Group name="Acompanhamento">
            {field('follow', lens.follow)}
            {lens.follow && field('offset', lens.offset)}
            {lens.follow && field('smoothing', lens.smoothing)}
          </Group>
        </>
      )}
    </>
  )
}
