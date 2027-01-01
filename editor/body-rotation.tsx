// SPDX-License-Identifier: MIT
import { useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { Box, Circle, Cylinder, Orbit, SquareDashed, Triangle, X } from 'lucide-react'
import { defaultMaxLinearVelocity, effectiveMass, shapeCode } from '../engine/body-access'
import type { Entity, Mode, Project, Scene, Vec } from '../engine/model'
import { JointFields } from './physics-joint'
import { MeshFields } from './physics-mesh'
import { InspectorVector } from './inspector-controls'
import { Field, Icon, Num, Select } from './ui'
import './body-rotation.css'

type Body = NonNullable<Entity['collider']>
type EditBody = (fn: (c: Body) => void, group?: string) => void
type Props = {
  body: Body
  mode: Mode
  entity: Entity
  edit: EditBody
  scene: Scene
  assets: Project['assets']
}
const rad = Math.PI / 180
const axes = ['x', 'y', 'z'] as const
const combine: [NonNullable<Body['frictionCombine']>, string][] = [
  ['default', 'Padrão'],
  ['average', 'Média'],
  ['minimum', 'Mínimo'],
  ['multiply', 'Produto'],
  ['maximum', 'Máximo'],
  ['mean', 'Média geométrica'],
]

function Toggle({
  label,
  title,
  checked,
  change,
}: {
  label: string
  title: string
  checked: boolean
  change: (value: boolean) => void
}) {
  return (
    <Field label={label} title={title}>
      <input type="checkbox" checked={checked} onChange={(ev) => change(ev.target.checked)} />
    </Field>
  )
}

function Group({ label, children, open = true }: { label: string; children: ReactNode; open?: boolean }) {
  return (
    <details open={open} className="physics-group">
      <summary>{label}</summary>
      <div>{children}</div>
    </details>
  )
}

function AxisLocks({ body, mode, edit }: Props) {
  const flat = mode === '2D'
  function row(key: 'locks' | 'rotationLocks') {
    const linear = key === 'locks'
    const title = linear ? 'Travar posição' : 'Travar rotação'
    const tip = linear
      ? 'Freeze Position · Eixos do mundo'
      : flat
        ? 'Freeze Rotation · Eixo Z do mundo'
        : 'Freeze Rotation · Eixos principais de inércia do corpo'
    return (
      <div className="field" role="group" aria-label={title} title={tip}>
        <span>{title}</span>
        <div className="physics-axes">
          {axes.map((axis, i) => {
            if (flat && (linear ? i === 2 : i !== 2)) return null
            const bit = 1 << i
            return (
              <label key={axis} className={'axis' + i} style={{ gridColumn: i + 1 }}>
                <input
                  type="checkbox"
                  aria-label={title + ' ' + axis.toUpperCase()}
                  checked={!!((body[key] ?? 0) & bit)}
                  onChange={() =>
                    edit((c) => {
                      c[key] = (c[key] ?? 0) ^ bit
                    })
                  }
                />
                <b>{axis.toUpperCase()}</b>
              </label>
            )
          })}
        </div>
      </div>
    )
  }
  return (
    <Group label="Restrições">
      {row('locks')}
      {(flat || body.type === 'dynamic') && row('rotationLocks')}
    </Group>
  )
}

function MassProperties({ body, mode, entity: { scale }, edit }: Props) {
  const flat = mode === '2D'
  const tensor = body.inertiaTensor
  return (
    <>
      <Toggle
        label="Centro de massa automático"
        title="Automatic Center of Mass · Usa o deslocamento e a escala do colisor. Sensores usam a origem."
        checked={!body.centerOfMass}
        change={(auto) =>
          edit((c) => {
            if (auto) delete c.centerOfMass
            else
              c.centerOfMass = c.offset.map((n, i) =>
                c.sensor || (flat && i === 2) ? 0 : Math.max(-1e6, Math.min(1e6, n * scale[i])),
              ) as Vec
          })
        }
      />
      {body.centerOfMass && (
        <InspectorVector
          label="Centro de massa"
          title="Center of Mass · Coordenadas locais do pivô de rotação"
          value={body.centerOfMass.slice(0, flat ? 2 : 3)}
          change={(v, dragged, i) =>
            edit(
              (c) => {
                c.centerOfMass = [v[0], v[1], v[2] ?? c.centerOfMass![2]]
              },
              dragged ? undefined : 'centerOfMass.' + i,
            )
          }
        />
      )}
      {body.type === 'dynamic' && (
        <>
          <Toggle
            label="Inércia automática"
            title="Automatic Tensor · Calcula a inércia pela forma, tamanho e massa."
            checked={!tensor}
            change={(auto) =>
              edit((c) => {
                if (auto) {
                  delete c.inertiaTensor
                  delete c.inertiaTensorRotation
                } else c.inertiaTensor = flat ? [0, 0, 1] : [1, 1, 1]
              })
            }
          />
          {tensor &&
            (flat ? (
              <Field label="Inércia Z (kg·m²)" title="Momento de inércia em torno do eixo Z">
                <Num
                  value={tensor[2]}
                  min={0.000001}
                  max={1e12}
                  step={0.01}
                  change={(v) =>
                    edit((c) => {
                      c.inertiaTensor![2] = v
                    }, 'inertiaTensor.2')
                  }
                />
              </Field>
            ) : (
              <div className="physics-tensor">
                <InspectorVector
                  label="Tensor (kg·m²)"
                  value={tensor}
                  min={0}
                  max={1e12}
                  title="Inertia Tensor · Zero impede a resposta ao torque no eixo principal."
                  change={(v, dragged, i) =>
                    edit(
                      (c) => {
                        c.inertiaTensor = v
                      },
                      dragged ? undefined : 'inertiaTensor.' + i,
                    )
                  }
                />
                <InspectorVector
                  label="Eixos do tensor (°)"
                  value={body.inertiaTensorRotation ?? [0, 0, 0]}
                  step={1}
                  title="Inertia Tensor Rotation · Rotação local dos eixos principais de inércia"
                  change={(v, dragged, i) =>
                    edit(
                      (c) => {
                        c.inertiaTensorRotation = v as Vec
                      },
                      dragged ? undefined : 'inertiaTensorRotation.' + i,
                    )
                  }
                />
              </div>
            ))}
        </>
      )}
    </>
  )
}

function Motion({ body, mode, edit }: Props) {
  const flat = mode === '2D'
  const limit = body.maxLinearVelocity ?? defaultMaxLinearVelocity
  const speed = (body.angularVelocity ?? [0, 0, 0]).map((n) => n / rad) as Vec
  function spin(value: number, i: number, dragged = false) {
    edit(
      (c) => {
        const angular = (c.angularVelocity ??= [0, 0, 0])
        angular[i] = value * rad
      },
      dragged ? undefined : 'angularVelocity.' + i,
    )
  }
  return (
    <Group label="Movimento inicial" open={false}>
      <InspectorVector
        label="Velocidade (m/s)"
        title="Velocidade linear inicial nos eixos do mundo"
        value={body.velocity.slice(0, flat ? 2 : 3)}
        change={(v, dragged, i) =>
          edit(
            (c) => {
              c.velocity = [v[0], v[1], v[2] ?? c.velocity[2]]
            },
            dragged ? undefined : 'velocity.' + i,
          )
        }
      />
      {flat ? (
        <Field label="Giro Z (°/s)" title="Velocidade angular inicial em graus por segundo">
          <Num value={speed[2]} min={-1e6 / rad} max={1e6 / rad} step={1} change={(n) => spin(n, 2)} />
        </Field>
      ) : (
        body.type === 'dynamic' && (
          <>
            <Toggle
              label="Limitar velocidade"
              title="Max Linear Velocity · Limita a velocidade total antes da simulação. Zero também é um limite válido."
              checked={limit < defaultMaxLinearVelocity}
              change={(enabled) =>
                edit((c) => {
                  if (enabled) c.maxLinearVelocity = 100
                  else delete c.maxLinearVelocity
                })
              }
            />
            {limit < defaultMaxLinearVelocity && (
              <Field label="Velocidade máx. (m/s)" title="Limite da velocidade linear em metros por segundo">
                <Num
                  value={limit}
                  min={0}
                  max={defaultMaxLinearVelocity}
                  change={(n) =>
                    edit((c) => {
                      c.maxLinearVelocity = n
                    }, 'maxLinearVelocity')
                  }
                />
              </Field>
            )}
            <InspectorVector
              label="Giro (°/s)"
              title="Velocidade angular inicial nos eixos do mundo"
              value={speed}
              min={-1e6 / rad}
              max={1e6 / rad}
              step={1}
              change={(v, dragged, i) => {
                if (i !== undefined) spin(v[i], i, dragged)
              }}
            />
            <Field
              label="Giro máx. (°/s)"
              title="Max Angular Velocity · Velocidade angular máxima em graus por segundo"
            >
              <Num
                value={(body.maxAngularVelocity ?? 50) / rad}
                min={0}
                max={1e6 / rad}
                step={1}
                change={(n) =>
                  edit((c) => {
                    c.maxAngularVelocity = n * rad
                  }, 'maxAngularVelocity')
                }
              />
            </Field>
          </>
        )
      )}
    </Group>
  )
}

function Detection({ body, edit, mode }: Props) {
  return (
    <Field
      label="Detecção de colisão"
      title="Collision Detection · A detecção contínua verifica o deslocamento e o giro entre passos."
    >
      <Select
        label="Detecção de colisão"
        value={
          body.continuous ? (mode === '3D' && body.speculative ? 'speculative' : 'continuous') : 'discrete'
        }
        options={[
          ['discrete', 'Discreta'],
          ['continuous', 'Contínua'],
          ...(mode === '3D' ? [['speculative', 'Contínua especulativa'] as [string, string]] : []),
        ]}
        change={(v) =>
          edit((c) => {
            c.continuous = v !== 'discrete'
            c.speculative = v === 'speculative'
          })
        }
      />
    </Field>
  )
}

function Simulation({ body, edit, mode }: Props) {
  if (body.triangleMesh) {
    return (
      <Field label="Tipo de corpo" title="Remova a malha de colisão para voltar ao corpo móvel.">
        <output>Estático</output>
      </Field>
    )
  }
  return (
    <>
      <Field
        label="Tipo de corpo"
        title="Body Type · Dinâmico responde a forças. Cinemático segue o movimento definido. Estático fica fixo."
      >
        <Select
          label="Tipo de corpo"
          value={body.type}
          options={[
            ['dynamic', 'Dinâmico'],
            ['kinematic', 'Cinemático'],
            ['static', 'Estático'],
          ]}
          change={(v) =>
            edit((c) => {
              // Como no editor Windows, só a promoção explícita cria a gravidade padrão.
              if (c.type === 'static' && v === 'dynamic' && c.gravity === 0) c.gravity = 1
              c.type = v as Body['type']
            })
          }
        />
      </Field>
      {mode === '2D' && (
        <Toggle
          label="Simulado"
          title="Simulated · Inclui o corpo, o colisor e as juntas na simulação 2D durante o jogo."
          checked={body.simulated ?? true}
          change={(v) =>
            edit((c) => {
              c.simulated = v
            })
          }
        />
      )}
    </>
  )
}

function Mass({ body, mode, entity, edit }: Props) {
  const flat = mode === '2D'
  return (
    <>
      {flat && (
        <Toggle
          label="Massa automática"
          title="Use Auto Mass · Calcula a massa pela forma e pela densidade do colisor e mantém o valor manual."
          checked={body.useAutoMass ?? false}
          change={(v) =>
            edit((c) => {
              c.useAutoMass = v
            })
          }
        />
      )}
      {flat && body.useAutoMass ? (
        <div className="field">
          <span>Massa (kg)</span>
          <output
            aria-label="Massa calculada"
            title="O valor manual é preservado. Sensores e densidade zero usam 1 kg."
          >
            {body.sensor || body.density === 0
              ? '1 kg · Sensor ou densidade zero'
              : effectiveMass(entity, mode).toLocaleString('pt-BR', { maximumSignificantDigits: 6 }) + ' kg'}
          </output>
        </div>
      ) : (
        <Field label="Massa (kg)" title="Mass · Massa do corpo em quilogramas">
          <Num
            value={body.mass}
            min={0.001}
            max={100000}
            change={(v) =>
              edit((c) => {
                c.mass = v
              }, 'mass')
            }
          />
        </Field>
      )}
    </>
  )
}

function Rigidbody(props: Props) {
  const { body, edit, mode } = props
  const flat = mode === '2D'
  const dynamic = body.type === 'dynamic'
  const gravity = useRef(1)
  const [editingFactor, focusFactor] = useState(false)
  return (
    <div className="physics-part">
      <details open>
        <summary>
          <Orbit size={14} />
          Corpo rígido
          <small>{flat ? 'Rigidbody2D' : 'Rigidbody'}</small>
        </summary>
        <div>
          {flat && <Simulation {...props} />}
          {dynamic && (
            <>
              <Mass {...props} />
              <Field
                label="Amortecimento linear"
                title="Linear Damping · Reduz a velocidade linear ao longo do tempo."
              >
                <Num
                  value={body.drag ?? 0}
                  min={0}
                  max={1000}
                  step={0.01}
                  change={(v) =>
                    edit((c) => {
                      c.drag = v
                    }, 'drag')
                  }
                />
              </Field>
              <Field
                label="Amortecimento angular"
                title="Angular Damping · Reduz a velocidade de giro ao longo do tempo."
              >
                <Num
                  value={body.angularDamping ?? 0.05}
                  min={0}
                  max={1000}
                  step={0.01}
                  change={(v) =>
                    edit((c) => {
                      c.angularDamping = v
                    }, 'angularDamping')
                  }
                />
              </Field>
            </>
          )}
          {!flat && <MassProperties {...props} />}
          {dynamic && !flat && (
            <Toggle
              label="Usar gravidade"
              title="Use Gravity · Aplica a gravidade da cena multiplicada pelo fator deste corpo."
              checked={body.gravity !== 0}
              change={(enabled) => {
                if (!enabled) gravity.current = body.gravity
                edit((c) => {
                  c.gravity = enabled ? gravity.current : 0
                })
              }}
            />
          )}
          {dynamic && (flat || body.gravity !== 0 || editingFactor) && (
            <div onFocus={() => focusFactor(true)} onBlur={() => focusFactor(false)}>
              <Field
                label="Fator de gravidade"
                title="Gravity Scale · Um valor negativo inverte a gravidade."
              >
                <Num
                  value={body.gravity}
                  change={(v) =>
                    edit((c) => {
                      c.gravity = v
                    }, 'gravity')
                  }
                />
              </Field>
            </div>
          )}
          {!flat && (
            <Toggle
              label="Cinemático"
              title="Is Kinematic · O corpo segue movimento definido sem responder a forças."
              checked={!dynamic}
              change={(checked) =>
                edit((c) => {
                  c.type = checked ? 'kinematic' : 'dynamic'
                })
              }
            />
          )}
          {flat && <Detection {...props} />}
          <Field
            label="Interpolação"
            title="Interpolate · Interpolar usa as duas últimas poses. Extrapolar prevê a próxima."
          >
            <Select
              label="Interpolação do corpo"
              value={body.interpolation ?? 'none'}
              options={[
                ['none', 'Nenhuma'],
                ['interpolate', 'Interpolar'],
                ['extrapolate', 'Extrapolar'],
              ]}
              change={(v) =>
                edit((c) => {
                  c.interpolation = v as Body['interpolation']
                })
              }
            />
          </Field>
          {!flat && <Detection {...props} />}
          {!flat && body.type === 'dynamic' && body.shape === 'box' && !body.continuous && (
            <Toggle
              label="Apoio sequencial da caixa"
              title="Contato com caixa estática sem atrito, quique, junta ou travas de posição. Desmarque para usar o apoio simétrico."
              checked={!!body.solverIterations}
              change={(on) =>
                edit((c) => {
                  c.solverIterations = on ? 6 : 0
                })
              }
            />
          )}
          <AxisLocks {...props} />
          <Motion {...props} />
          {flat && (
            <Group label="Centro de massa e inércia" open={false}>
              <MassProperties {...props} />
            </Group>
          )}
        </div>
      </details>
      {!flat && (
        <Icon
          title="Remover corpo e manter colisor"
          icon={X}
          size={14}
          onClick={() =>
            edit((c) => {
              c.type = 'static'
            })
          }
        />
      )}
    </div>
  )
}

function Dimensions({ body, mode, edit }: Props) {
  const flat = mode === '2D'
  const count = flat ? 2 : 3
  const capsule = body.shape === 'capsule'
  const axis = shapeCode(body, count) - 2
  const rounded = body.shape === 'sphere' || (capsule && !flat)
  const diameters = body.size
    .slice(0, count)
    .filter((_, i) => i !== axis)
    .map(Math.abs)
  // O núcleo escolhe o menor diâmetro transversal. Ler um vetor antigo não o normaliza.
  const radius = Math.min(...diameters) / 2
  const nonUniform = diameters.some((n) => n !== diameters[0])
  const size = (
    <InspectorVector
      label="Tamanho"
      title="Size · Dimensões do colisor antes da escala."
      value={body.size.slice(0, count)}
      min={0.001}
      change={(v, dragged, i) =>
        edit(
          (c) => {
            c.size = [v[0], v[1], v[2] ?? c.size[2]]
          },
          dragged ? undefined : 'size.' + i,
        )
      }
    />
  )
  return (
    <>
      <InspectorVector
        label={flat ? 'Deslocamento' : 'Centro'}
        title={
          flat
            ? 'Offset · Deslocamento em relação à origem.'
            : 'Center · Centro do colisor em relação à origem.'
        }
        value={body.offset.slice(0, count)}
        change={(v, dragged, i) =>
          edit(
            (c) => {
              c.offset = [v[0], v[1], v[2] ?? c.offset[2]]
            },
            dragged ? undefined : 'offset.' + i,
          )
        }
      />
      {body.triangleMesh ? null : rounded ? (
        <>
          <Field
            label="Raio"
            title="Radius · Editar o raio iguala os diâmetros locais. A física usa o menor diâmetro após a escala."
          >
            <Num
              value={radius}
              min={0.0005}
              max={500000}
              step={0.01}
              change={(v) =>
                edit((c) => {
                  for (let i = 0; i < count; i++) if (i !== axis) c.size[i] = v * 2
                }, 'radius')
              }
            />
          </Field>
          {capsule && (
            <Field label="Altura" title="Height · Altura total da cápsula, incluindo as extremidades.">
              <Num
                value={Math.abs(body.size[axis])}
                min={0.001}
                step={0.01}
                change={(v) =>
                  edit((c) => {
                    c.size[axis] = v
                  }, 'height')
                }
              />
            </Field>
          )}
          <Group label="Dimensões por eixo" open={false}>
            {nonUniform && <small>Os diâmetros locais diferem. Editar o raio iguala todos eles.</small>}
            {size}
          </Group>
        </>
      ) : (
        size
      )}
      {capsule && !body.triangleMesh && (
        <Field label="Direção" title="Direction · Eixo longitudinal da cápsula.">
          <Select
            value={axes[axis]}
            label="Direção"
            options={
              flat
                ? [
                    ['x', 'Horizontal (X)'],
                    ['y', 'Vertical (Y)'],
                  ]
                : [
                    ['x', 'Eixo X'],
                    ['y', 'Eixo Y'],
                    ['z', 'Eixo Z'],
                  ]
            }
            change={(v) =>
              edit((c) => {
                const next = v as NonNullable<Body['capsuleAxis']>
                // Em 3D a altura acompanha a direção. Em 2D o tamanho XY é independente.
                if (!flat) {
                  const to = axes.indexOf(next)
                  const height = c.size[axis]
                  c.size[axis] = c.size[to]
                  c.size[to] = height
                }
                c.capsuleAxis = next
              })
            }
          />
        </Field>
      )}
    </>
  )
}

function Material({ body, edit, mode }: Props) {
  function coefficient(
    key: 'friction' | 'staticFriction' | 'bounce',
    label: string,
    title: string,
    max: number,
  ) {
    const control = { value: body[key] ?? 0, min: 0, max, step: 0.05 }
    const change = (v: number) =>
      edit((c) => {
        c[key] = v
      }, key)
    return (
      <div className="field" title={title}>
        <span>{label}</span>
        <div className="physics-slider">
          <input
            type="range"
            aria-label={'Ajustar ' + label}
            {...control}
            onChange={(ev) => change(ev.target.valueAsNumber)}
          />
          <Num label={label} {...control} change={change} />
        </div>
      </div>
    )
  }
  return (
    <Group label="Material físico" open={false}>
      {coefficient('friction', 'Atrito', 'Friction · Resistência ao deslizamento durante o contato.', 4)}
      {mode === '3D' && (
        <Toggle
          label="Separar atrito estático"
          title="Use um valor próprio para o início do deslizamento. Desmarcado, acompanha o atrito dinâmico."
          checked={body.staticFriction !== undefined}
          change={(active) =>
            edit((c) => {
              if (active) c.staticFriction = c.friction ?? 0
              else delete c.staticFriction
            })
          }
        />
      )}
      {mode === '3D' &&
        body.staticFriction !== undefined &&
        coefficient('staticFriction', 'Atrito estático', 'Resistência para começar a deslizar.', 4)}
      {coefficient(
        'bounce',
        'Restituição',
        'Bounciness · Fração da velocidade recuperada após o impacto.',
        1,
      )}
      {(['frictionCombine', 'bounceCombine'] as const).map((k) => {
        const label = k === 'frictionCombine' ? 'Combinar atrito' : 'Combinar restituição'
        return (
          <Field
            label={label}
            key={k}
            title={k === 'frictionCombine' ? 'Friction Combine' : 'Bounce Combine'}
          >
            <Select
              label={label}
              value={body[k] ?? 'default'}
              options={combine}
              change={(v) =>
                edit((c) => {
                  c[k] = v as Body[typeof k]
                })
              }
            />
          </Field>
        )
      })}
    </Group>
  )
}

function ContactLayers({ body, edit }: Props) {
  return (
    <Group label="Camadas" open={false}>
      {(['layer', 'mask'] as const).map((k) => {
        const label = k === 'layer' ? 'Camada física' : 'Máscara'
        const title =
          k === 'layer'
            ? 'Grupos a que o colisor pertence. Selecione pelo menos um.'
            : 'Grupos que o colisor aceita para contato.'
        return (
          <div key={k} role="group" aria-label={title}>
            <Field label={label} title={title}>
              <Num
                value={body[k]}
                min={k === 'layer' ? 1 : 0}
                max={65535}
                step={1}
                change={(v) =>
                  edit((c) => {
                    c[k] = Math.round(v)
                  }, k)
                }
              />
            </Field>
            <div className="physics-bits">
              {Array.from({ length: 16 }, (_, i) => {
                const bit = 1 << i
                return (
                  <button
                    type="button"
                    key={i}
                    aria-label={label + ' ' + i}
                    aria-pressed={!!(body[k] & bit)}
                    disabled={k === 'layer' && body[k] === bit}
                    title={label + ' ' + i + ' · Valor ' + bit}
                    onClick={() =>
                      edit((c) => {
                        c[k] ^= bit
                      })
                    }
                  >
                    {i}
                  </button>
                )
              })}
            </div>
          </div>
        )
      })}
      <small>Os dois colisores precisam aceitar as camadas um do outro.</small>
    </Group>
  )
}

export function PhysicsFields(props: Props) {
  const { body, mode, edit } = props
  const flat = mode === '2D'
  const fixed = body.type === 'static' || !!body.triangleMesh
  const type = body.triangleMesh
    ? 'Mesh'
    : body.shape === 'box'
      ? 'Box'
      : body.shape === 'capsule'
        ? 'Capsule'
        : flat
          ? 'Circle'
          : 'Sphere'
  const Glyph = body.triangleMesh
    ? Triangle
    : body.shape === 'box'
      ? flat
        ? SquareDashed
        : Box
      : body.shape === 'capsule'
        ? Cylinder
        : Circle
  return (
    <div className="physics-fields">
      {!fixed && <Rigidbody {...props} />}
      <div className="physics-part">
        <details open>
          <summary>
            <Glyph size={14} />
            Colisor
            <small>{type + 'Collider' + (flat ? '2D' : '')}</small>
          </summary>
          <div>
            {fixed && <Simulation {...props} />}
            {fixed && !body.triangleMesh && <Detection {...props} />}
            {!body.triangleMesh && (
              <Field label="Forma" title="Collider · Geometria usada nas colisões.">
                <Select
                  label="Forma do colisor"
                  value={body.shape}
                  options={[
                    ['box', 'Caixa'],
                    ['sphere', flat ? 'Círculo' : 'Esfera'],
                    ['capsule', 'Cápsula'],
                  ]}
                  change={(v) =>
                    edit((c) => {
                      c.shape = v as Body['shape']
                    })
                  }
                />
              </Field>
            )}
            {((fixed && !flat) || body.triangleMesh) && <MeshFields {...props} />}
            {flat && body.type === 'dynamic' && body.useAutoMass && !body.sensor && (
              <Field
                label="Densidade (kg/m²)"
                title="Density · Massa por unidade de área para o cálculo automático."
              >
                <Num
                  value={body.density ?? 1}
                  min={0}
                  max={1e6}
                  change={(v) =>
                    edit((c) => {
                      c.density = v
                    }, 'density')
                  }
                />
              </Field>
            )}
            <Toggle
              label="Sensor"
              title="Is Trigger · Detecta entradas e saídas e permite a passagem dos outros corpos."
              checked={body.sensor}
              change={(value) =>
                edit((c) => {
                  c.sensor = value
                })
              }
            />
            {!body.sensor && <Material {...props} />}
            <Dimensions {...props} />
            <ContactLayers {...props} />
          </div>
        </details>
      </div>
      {!fixed && body.type === 'dynamic' && <JointFields {...props} />}
    </div>
  )
}
