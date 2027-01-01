// SPDX-License-Identifier: MIT
import { useEffect, useRef, useState } from 'react'
import { Copy, Plus, Trash2, Crosshair, Keyboard, Mouse, Gamepad2 } from 'lucide-react'
import type { Project } from '../engine/model'
import { Input, STEP } from '../engine/input'
import { axisName, newAxis, presetAxes } from '../engine/input-axes'
import type { InputAxis } from '../engine/input-axes'
import './input-settings.css'

const types = { buttons: 'Teclado ou botão', mouse: 'Movimento do mouse', joystick: 'Eixo de controle' }
const icons = { buttons: Keyboard, mouse: Mouse, joystick: Gamepad2 }
const mouse = ['X · Horizontal', 'Y · Vertical', 'Roda vertical', 'Roda horizontal']
const sticks = [
  'Analógico esquerdo X',
  'Analógico esquerdo Y',
  'Analógico direito X',
  'Analógico direito Y',
  'Gatilho esquerdo',
  'Gatilho direito',
]
const bindingLabels = {
  negativeButton: 'Botão negativo',
  positiveButton: 'Botão positivo',
  altNegativeButton: 'Alternativo negativo',
  altPositiveButton: 'Alternativo positivo',
}
type Binding = keyof typeof bindingLabels
const rows = Object.keys(bindingLabels) as Binding[]
const pair = { gravity: 'Gravidade', sensitivity: 'Sensibilidade', dead: 'Zona morta' }
const wrap = (n: number) => Math.max(-1, Math.min(1, n))
function Preview({ draft, name }: { draft: Project; name: string }) {
  const [focused, focus] = useState(false)
  const surface = useRef<HTMLButtonElement>(null)
  const [sample, show] = useState([0, 0])
  useEffect(() => {
    const btn = surface.current!
    if (!focused) {
      show([0, 0])
      return
    }
    const state = new Input(draft.input, draft.inputActions, draft.inputAxes)
    let handle = 0,
      last = performance.now(),
      acc = 0
    const events = new AbortController()
    const options = { signal: events.signal }
    btn.addEventListener(
      'keydown',
      (e) => {
        if (e.key === 'Tab' || e.key === 'Escape') return
        e.stopPropagation()
        e.preventDefault()
        if (!e.repeat) state.press(e.code)
      },
      options,
    )
    btn.addEventListener('keyup', (e) => state.release(e.code), options)
    btn.addEventListener(
      'pointermove',
      (e) => {
        state.mouseDelta[0] += e.movementX
        state.mouseDelta[1] -= e.movementY
      },
      options,
    )
    btn.addEventListener('pointerdown', (e) => state.press('Mouse' + e.button), options)
    window.addEventListener('pointerup', (e) => state.release('Mouse' + e.button), options)
    btn.addEventListener(
      'wheel',
      (e) => {
        const k = e.deltaMode === 1 ? 1 / 3 : e.deltaMode === 2 ? 1 : 0.01
        state.scroll[0] += e.deltaX * k
        state.scroll[1] -= e.deltaY * k
        e.preventDefault()
      },
      { ...options, passive: false },
    )
    window.addEventListener('blur', () => btn.blur(), options)
    function frame(time: number) {
      acc += Math.min(0.1, (time - last) * 0.001)
      last = time
      state.poll()
      let value: number[] | undefined
      while (acc >= STEP) {
        state.beginStep(STEP)
        value ??= [state.axis(name), state.axis(name, true)]
        state.finishStep()
        acc -= STEP
      }
      if (value) {
        const v = value
        show((old) => (old[0] === v[0] && old[1] === v[1] ? old : v))
      }
      handle = requestAnimationFrame(frame)
    }
    handle = requestAnimationFrame(frame)
    return () => {
      events.abort()
      cancelAnimationFrame(handle)
    }
  }, [draft, name, focused])
  return (
    <button
      type="button"
      className="axis-probe"
      ref={surface}
      aria-label="Testar eixo"
      onFocus={() => focus(true)}
      onBlur={() => focus(false)}
      onContextMenu={(e) => e.preventDefault()}
    >
      <span>
        <Crosshair size={14} />
        {focused ? 'Teste ativo · solte o foco para sair' : 'Clique aqui para testar o eixo'}
      </span>
      {sample.map((v, i) => (
        <span className="axis-value" key={i}>
          <code>{i ? 'GetAxisRaw' : 'GetAxis'}</code>
          <span className="axis-track">
            <i style={{ left: 50 + 50 * Math.min(0, wrap(v)) + '%', width: 50 * Math.abs(wrap(v)) + '%' }} />
          </span>
          <output aria-label={i ? 'Leitura bruta' : 'Leitura suavizada'}>{v.toFixed(3)}</output>
        </span>
      ))}
    </button>
  )
}

export function AxesSettings({ draft, change }: { draft: Project; change: (items: InputAxis[]) => void }) {
  const axes = draft.inputAxes ?? []
  const [sel, choose] = useState(0)
  const [capture, setCapture] = useState<Binding | null>(null)
  const index = Math.min(sel, Math.max(0, axes.length - 1))
  const a = axes[index]
  const patch = (data: Partial<InputAxis>) =>
    change(axes.map((row, i) => (i === index ? { ...row, ...data } : row)))
  const append = (items: InputAxis[]) => {
    if (items.length + axes.length > 256) return
    choose(axes.length)
    change([...axes, ...items])
  }
  useEffect(() => {
    if (!capture) return
    const accept = (key: string) => {
      patch({ [capture]: key })
      setCapture(null)
    }
    const abort = new AbortController()
    const opts = { signal: abort.signal, capture: true }
    window.addEventListener(
      'keydown',
      (e) => {
        e.preventDefault()
        e.stopPropagation()
        if (e.key === 'Escape') setCapture(null)
        else if (!e.repeat) accept(e.code)
      },
      opts,
    )
    window.addEventListener(
      'pointerdown',
      (e) => {
        e.stopPropagation()
        e.preventDefault()
        accept('Mouse' + e.button)
      },
      opts,
    )
    window.addEventListener('blur', () => setCapture(null), opts)
    return () => abort.abort()
  })
  return (
    <div className="axis-layout">
      <div className="axis-list">
        <div className="axis-top">
          <b>Eixos · {axes.length}/256</b>
          <button
            className="btn"
            disabled={axes.length >= 256}
            onClick={() => append([newAxis('Novo eixo')])}
          >
            <Plus size={14} />
            Novo eixo
          </button>
        </div>
        <select
          aria-label="Adicionar predefinição"
          value=""
          onChange={(e) => {
            append(presetAxes.filter((option) => option.name === e.target.value).map((item) => ({ ...item })))
          }}
        >
          <option value="" disabled>
            Adicionar predefinição…
          </option>
          {Array.from(new Set(presetAxes.map((r) => r.name))).map((name) => (
            <option
              key={name}
              disabled={axes.length + presetAxes.filter((a) => a.name === name).length > 256}
            >
              {name}
            </option>
          ))}
        </select>
        <div className="axis-options">
          {axes.map((item, i) => {
            const Icon = icons[item.type]
            return (
              <button
                key={i}
                aria-pressed={index === i}
                onClick={() => choose(i)}
                title={item.name + ' · ' + types[item.type]}
              >
                <Icon size={15} />
                <span>{item.name || 'Sem nome'}</span>
                <small>{i + 1}</small>
              </button>
            )
          })}
        </div>
        <small>
          Sem personalização, os eixos padrão continuam disponíveis. Entradas de mesmo nome usam o sinal de
          maior intensidade.
        </small>
      </div>
      {a ? (
        <div className="axis-edit">
          <div className="axis-top">
            <b>Configurar eixo</b>
            <button className="btn" disabled={axes.length >= 256} onClick={() => append([{ ...a }])}>
              <Copy size={14} />
              Duplicar
            </button>
            <button
              className="btn"
              onClick={() => {
                change(axes.filter((_, i) => i !== index))
                choose(Math.max(0, index - 1))
              }}
            >
              <Trash2 size={14} />
              Excluir
            </button>
          </div>
          <div className="axis-grid">
            <label>
              Nome do eixo
              <input maxLength={64} value={a.name} onChange={(e) => patch({ name: e.target.value })} />
            </label>
            <label>
              Tipo de entrada
              <select
                aria-label="Tipo de entrada"
                value={a.type}
                onChange={(ev) => {
                  const init = newAxis(a.name, ev.target.value as InputAxis['type'])
                  patch({
                    type: init.type,
                    axis: 0,
                    snap: init.snap,
                    gravity: init.gravity,
                    dead: init.dead,
                    sensitivity: init.sensitivity,
                  })
                }}
              >
                {Object.entries(types).map(([value, label]) => (
                  <option value={value} key={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
            {a.type === 'buttons' ? (
              rows.map((key) => (
                <label key={key}>
                  {bindingLabels[key]}
                  <span className="axis-bind">
                    <input
                      aria-label={bindingLabels[key]}
                      maxLength={64}
                      value={a[key]}
                      onChange={(e) => patch({ [key]: e.target.value })}
                    />
                    <button
                      title={'Capturar · ' + bindingLabels[key]}
                      aria-label={'Capturar · ' + bindingLabels[key]}
                      onClick={() => setCapture(key)}
                    >
                      <Crosshair size={14} />
                    </button>
                  </span>
                </label>
              ))
            ) : (
              <label>
                Canal
                <select aria-label="Canal" value={a.axis} onChange={(e) => patch({ axis: +e.target.value })}>
                  {Array.from({ length: a.type === 'mouse' ? 4 : 28 }, (_, i) => (
                    <option key={i} value={i}>
                      {i} · {(a.type === 'mouse' ? mouse : sticks)[i] ?? 'Eixo ' + (i + 1)}
                    </option>
                  ))}
                </select>
              </label>
            )}
            {a.type !== 'mouse' && (
              <label>
                Controle
                <select
                  aria-label="Controle"
                  value={a.joyNum}
                  onChange={(e) => patch({ joyNum: +e.target.value })}
                >
                  {Array.from({ length: 9 }, (_, i) => (
                    <option key={i} value={i}>
                      {i ? 'Controle ' + i : 'Todos os controles'}
                    </option>
                  ))}
                </select>
              </label>
            )}
            {(Object.keys(pair) as (keyof typeof pair)[])
              .filter(
                (key) => a.type === 'buttons' || (a.type === 'mouse' ? key !== 'gravity' : key === 'dead'),
              )
              .map((key) => (
                <label key={key}>
                  {pair[key]}
                  <input
                    type="number"
                    min={0}
                    max={key === 'dead' ? 1 : 10000}
                    step="any"
                    value={a[key]}
                    onChange={(e) => patch({ [key]: e.target.valueAsNumber || 0 })}
                  />
                </label>
              ))}
            <div className="axis-flags">
              <label>
                <input
                  type="checkbox"
                  checked={a.invert}
                  onChange={(e) => patch({ invert: e.target.checked })}
                />{' '}
                Inverter
              </label>
              {a.type === 'buttons' && (
                <label>
                  <input
                    type="checkbox"
                    checked={a.snap}
                    onChange={(e) => patch({ snap: e.target.checked })}
                  />{' '}
                  Zerar ao inverter
                </label>
              )}
            </div>
          </div>
          {capture ? (
            <b role="status">Pressione uma tecla ou botão do mouse. Esc cancela.</b>
          ) : (
            <small>
              {a.type === 'buttons'
                ? 'Use a mira para capturar, ou digite um código como KeyD, left shift ou joystick button 0.'
                : a.type === 'mouse'
                  ? 'A sensibilidade multiplica o deslocamento do mouse ou os passos da roda.'
                  : 'Um movimento na zona morta vale zero.'}
            </small>
          )}
          <details>
            <summary>Descrições dos sentidos</summary>
            <div className="axis-grid">
              <label>
                Descrição negativa
                <input
                  maxLength={128}
                  value={a.descriptiveNegativeName}
                  onChange={(e) => patch({ descriptiveNegativeName: e.target.value })}
                />
              </label>
              <label>
                Descrição positiva
                <input
                  maxLength={128}
                  value={a.descriptiveName}
                  onChange={(e) => patch({ descriptiveName: e.target.value })}
                />
              </label>
            </div>
          </details>
          <Preview draft={draft} name={axisName(a.name)} />
        </div>
      ) : (
        <div className="axis-empty">
          <Gamepad2 size={36} />
          <strong>Configure o primeiro eixo</strong>
          <span>Comece com dois controles para o mesmo movimento, ou crie um eixo com um nome próprio.</span>
          <button
            className="btn primary"
            onClick={() => append(presetAxes.filter((a) => a.name === 'Horizontal').map((a) => ({ ...a })))}
          >
            Configurar Horizontal
          </button>
          <code>Input.GetAxis("Horizontal")</code>
        </div>
      )}
    </div>
  )
}
