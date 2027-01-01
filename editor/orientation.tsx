// SPDX-License-Identifier: MIT
import { useState } from 'react'
import { ChevronDown } from 'lucide-react'
import type { Popup } from './menu'
import { Vector3 } from 'three'
import type { Quaternion } from 'three'
import type { Vec } from '../engine/model'

const axes: [string, string, Vec, string][] = [
  ['X', 'Direita', [1, 0, 0], '#ef5955'],
  ['Y', 'Superior', [0, 1, 0], '#89d951'],
  ['Z', 'Frontal', [0, 0, 1], '#509ef9'],
  ['−X', 'Esquerda', [-1, 0, 0], '#e2e6eb'],
  ['−Y', 'Inferior', [0, -1, 0], '#e2e6eb'],
  ['−Z', 'Traseira', [0, 0, -1], '#e2e6eb'],
]
interface Props {
  popup: Popup
  direction: Quaternion
  align: (v: Vec) => void
  ortho: boolean
  toggle: () => void
}
export function Orientation({ direction, align, ortho, toggle, popup }: Props) {
  const [hover, set] = useState('')
  const inverse = direction.clone().invert()
  const xyz = axes.slice(0, 3).map(([, , v]) => new Vector3(...v).applyQuaternion(inverse))
  const points = (coords: Vector3[]) => coords.map((p) => 50 + p.x + ',' + (50 - p.y)).join(' ')
  const projections = axes
    .map(([label, name, axis, color], i) => {
      const normal = new Vector3(...axis).applyQuaternion(inverse)
      const a = xyz[(i + 1) % 3],
        b = xyz[(i + 2) % 3]
      const square = (radius: number, length: number) =>
        [
          [1, 1],
          [1, -1],
          [-1, -1],
          [-1, 1],
        ].map(([x, y]) =>
          normal
            .clone()
            .multiplyScalar(length)
            .addScaledVector(a, x * radius)
            .addScaledVector(b, y * radius),
        )
      const base = square(5.6, 13)
      const tip = normal.clone().multiplyScalar(i < 3 ? 35 : 32)
      const faces = base
        .map((p, j) => {
          const end = base[(j + 1) % 4]
          return {
            shape: points([p, end, tip]),
            depth: p.z + end.z,
            shade: (p.y + end.y) / 2 - 13 * normal.y,
          }
        })
        .sort((u, v) => u.depth - v.depth)
      return { label, name, axis, color, normal, base, faces, positive: i < 3, face: points(square(8, 8)) }
    })
    .sort((a, b) => a.normal.z - b.normal.z)
  const heads = projections.filter((p) => Math.abs(p.normal.z) < 0.91)
  const aligned = projections.find((p) => p.normal.z > 0.9999)
  const projection = ortho ? 'Ortográfica' : 'Perspectiva'
  const choose = (ev: React.MouseEvent) =>
    popup(ev, [
      ...axes.map(([label, name, axis]) => ({
        label: 'Vista ' + name.toLowerCase(),
        shortcut: label,
        checked: aligned?.name === name,
        action: () => align(axis),
      })),
      '-',
      {
        label: 'Perspectiva',
        checked: !ortho,
        action: () => {
          if (ortho) toggle()
        },
      },
      {
        label: 'Ortográfica',
        checked: ortho,
        action: () => {
          if (!ortho) toggle()
        },
      },
    ])
  // Quando o eixo aponta para a câmera, mantenha o rótulo fora do cubo.
  const radial = (v: Vector3, radius: number) => Math.max(radius, (radius - 12) / Math.hypot(v.x, v.y))
  const cones = (front: boolean) =>
    heads
      .filter((p) => p.normal.z >= 0 === front)
      .map(({ label, faces, color, base, normal }) => (
        <g key={label} fill={hover === label ? '#ffc35b' : color}>
          {faces.map((f, i) => (
            <polygon
              key={i}
              points={f.shape}
              style={{ filter: 'brightness(' + (1 + f.shade * 0.055) + ')' }}
            />
          ))}
          {normal.z < 0 && <polygon points={points(base)} style={{ filter: 'brightness(.66)' }} />}
        </g>
      ))
  return (
    <div className="axis-widget sn-orientation" role="group" aria-label="Orientação da vista">
      <svg viewBox="0 0 100 100" aria-hidden="true">
        {cones(false)}
        {projections
          .filter((p) => p.normal.z > 0)
          .map(({ label, normal, face }) => (
            <polygon
              key={label}
              points={face}
              stroke="#33394270"
              strokeWidth=".65"
              fill={
                hover === 'cube'
                  ? '#ffbd5b'
                  : normal.y > 0.4
                    ? '#fafafa'
                    : normal.x > 0.5
                      ? '#9fa5ac'
                      : '#d6dbe0'
              }
            />
          ))}
        {cones(true)}
        {heads
          .filter((h) => h.positive)
          .map(({ normal, label }) => (
            <text
              key={label}
              x={50 + normal.x * radial(normal, 43)}
              y={50 - normal.y * radial(normal, 43)}
              style={{ fill: hover === label ? '#ffcf74' : undefined }}
            >
              {label}
            </text>
          ))}
      </svg>
      {heads.map(({ label, name, axis, normal }) => (
        <button
          key={label}
          className="axis-direction"
          aria-label={'Vista ' + name.toLowerCase()}
          title={name + ' (' + label + ')'}
          onClick={() => align(axis)}
          onContextMenu={choose}
          onFocus={() => set(label)}
          onBlur={() => set('')}
          onPointerEnter={() => set(label)}
          onPointerLeave={() => set('')}
          style={{
            left: 50 + normal.x * radial(normal, 33) + '%',
            top: 50 - normal.y * radial(normal, 33) + '%',
          }}
        />
      ))}
      <button
        className="axis-toggle"
        title="Alternar projeção da vista"
        aria-pressed={ortho}
        aria-description={projection}
        onContextMenu={choose}
        onClick={toggle}
        onPointerEnter={() => set('cube')}
        onPointerLeave={() => set('')}
      />
      <div className="axis-caption">
        <button
          className="view-kind"
          aria-label="Alternar perspectiva e ortográfica"
          aria-pressed={ortho}
          title={projection + ' · Alternar perspectiva e ortográfica'}
          aria-description={(aligned ? 'Vista ' + aligned.name.toLowerCase() + ' · ' : '') + projection}
          onContextMenu={choose}
          onClick={toggle}
        >
          <i className={ortho ? 'parallel' : ''} />
          {aligned?.name ?? (ortho ? 'Orto' : 'Persp')}
        </button>
        <button className="axis-menu" title="Escolher vista por eixo" aria-haspopup="menu" onClick={choose}>
          <ChevronDown size={12} />
        </button>
      </div>
    </div>
  )
}
