// SPDX-License-Identifier: MIT
import { useLayoutEffect, useRef, useState } from 'react'
import * as T from 'three'
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js'
import type { Asset, Entity, Mode, Vec } from '../engine/model'
import { geometry, free } from '../engine/stage'
import { textError } from './ui'

type Body = NonNullable<Entity['collider']>
type Mesh = NonNullable<Body['triangleMesh']>
type Props = {
  entity: Entity
  body: Body
  mode: Mode
  assets: Asset[]
  edit: (fn: (c: Body) => void) => void
}

function available(e: Entity, mode: Mode) {
  return (
    mode === '3D' &&
    e.collider?.type === 'static' &&
    !e.parent &&
    !e.terrain?.solid &&
    !e.tiles?.solid &&
    !!e.mesh &&
    !['terrain', 'text', 'sprite'].includes(e.mesh.shape)
  )
}

// A matriz do Transform do objeto não entra na cópia. O motor a aplica uma
// única vez, depois dos nós internos do modelo e antes dos contatos.
function collect(root: T.Object3D): Mesh {
  root.updateMatrixWorld(true)
  const vertices: Vec[] = [],
    indices: number[] = []
  const ids = new Map<string, number>()
  const a = new T.Vector3(),
    b = new T.Vector3(),
    n = new T.Vector3()
  let valid = false
  function append(p: T.Vector3) {
    if (!(Math.max(Math.abs(p.x), Math.abs(p.y), Math.abs(p.z)) <= 1e6))
      throw Error('A malha contém uma coordenada inválida ou além dos limites da cena.')
    const key = p.x + ',' + p.y + ',' + p.z
    const seen = ids.get(key)
    if (seen !== undefined) return seen
    if (vertices.length >= 65536)
      throw Error('O colisor excede 65.536 vértices únicos. Simplifique o modelo.')
    const i = vertices.length
    ids.set(key, i)
    vertices.push([p.x, p.y, p.z])
    return i
  }
  root.traverse((mesh) => {
    if (!(mesh instanceof T.Mesh)) return
    const index = mesh.geometry.index
    const points = mesh.geometry.getAttribute('position')
    if (!points) return
    const count = index?.count ?? points.count
    const instances = mesh instanceof T.InstancedMesh ? mesh.count : 1
    if (!count || !instances) return
    if (count % 3 !== 0) throw Error('A malha contém um triângulo incompleto.')
    if (indices.length + count * instances > 393216)
      throw Error('O colisor excede 131.072 triângulos. Simplifique o modelo.')
    const p = new T.Vector3(),
      local = new T.Matrix4()
    for (let instance = 0; instance < instances; instance++) {
      if (mesh instanceof T.InstancedMesh) {
        mesh.getMatrixAt(instance, local)
        local.premultiply(mesh.matrixWorld)
      } else local.copy(mesh.matrixWorld)
      for (let k = 0; k < count; k++) {
        const i = index ? index.getX(k) : k
        if (!Number.isInteger(i) || i < 0 || i >= points.count)
          throw Error('A malha contém um índice inválido.')
        mesh.getVertexPosition(i, p)
        p.applyMatrix4(local)
        // Preserve a ordem, inclusive a de faces sem área, para triangleIndex.
        indices.push(append(p))
        if (!valid) {
          if (k % 3 === 0) a.copy(p)
          else if (k % 3 === 1) b.subVectors(p, a)
          else {
            p.sub(a)
            valid = n.crossVectors(b, p).lengthSq() > 1e-24 * b.lengthSq() * p.lengthSq()
          }
        }
      }
    }
  })
  if (!valid) throw Error('A malha não contém triângulos com área.')
  return { vertices, indices }
}

export async function bakeCollider(entity: Entity, mode: Mode, asset?: Asset): Promise<Mesh> {
  if (!available(entity, mode))
    throw Error(
      'Escolha um objeto 3D na raiz com forma ou modelo, corpo estático e sem terreno ou mapa sólido.',
    )
  const source = entity.mesh!
  if (source.shape !== 'model') {
    const mesh = new T.Mesh(geometry(entity))
    try {
      return collect(mesh)
    } finally {
      free(mesh)
    }
  }
  if (asset?.kind !== 'model' || asset.id !== source.asset) throw Error('Escolha um modelo GLB do projeto.')
  const loader = new GLTFLoader(
    new T.LoadingManager().setURLModifier((url) => {
      if (!url.startsWith('blob:') && !url.startsWith('data:'))
        throw Error('O modelo precisa incorporar todos os arquivos no GLB.')
      return url
    }),
  )
  const bytes = Uint8Array.from(atob(asset.data.split(',')[1]), (x) => x.charCodeAt(0))
  const gltf = await loader.parseAsync(bytes.buffer, '')
  try {
    const clip =
      gltf.animations.find((_, i) => '#' + i === source.clip) ??
      gltf.animations.find((a) => a.name === source.clip) ??
      gltf.animations[0]
    if (clip) {
      const mixer = new T.AnimationMixer(gltf.scene)
      mixer.clipAction(clip).play()
      mixer.update(0)
    }
    return collect(gltf.scene)
  } finally {
    free(gltf.scene)
  }
}

export function MeshFields({ entity, mode, body, assets, edit }: Props) {
  const [busy, working] = useState(false)
  const [error, report] = useState('')
  const revision = useRef(0)
  const asset = entity.mesh?.shape === 'model' ? assets.find((a) => a.id === entity.mesh?.asset) : undefined
  const mesh = body.triangleMesh
  const canBake = available(entity, mode)
  // Uma leitura de GLB pode terminar depois de desfazer, selecionar outro objeto
  // ou substituir o arquivo. Nunca escreva esse resultado na seleção nova.
  useLayoutEffect(() => {
    report('')
    working(false)
    return () => {
      revision.current++
    }
  }, [entity, asset, mode])
  async function bake() {
    const id = ++revision.current
    report('')
    working(true)
    try {
      const data = await bakeCollider(entity, mode, asset)
      if (id === revision.current)
        edit((c) => {
          if (c?.type === 'static') c.triangleMesh = data
        })
    } catch (err) {
      if (id === revision.current) report('Falha ao gerar a malha. ' + textError(err))
    } finally {
      if (id === revision.current) working(false)
    }
  }
  if (!canBake && !mesh) return null
  return (
    <div className="physics-mesh">
      {mesh && (
        <small>
          {mesh.indices.length === 3
            ? '1 triângulo'
            : (mesh.indices.length / 3).toLocaleString('pt-BR') + ' triângulos'}{' '}
          · {mesh.vertices.length.toLocaleString('pt-BR')} vértices
        </small>
      )}
      <div>
        {canBake && (
          <button
            type="button"
            className="btn sub-btn"
            disabled={busy}
            onClick={bake}
            title="Copia os triângulos do objeto. Para modelos animados, usa o início do clipe."
          >
            {busy ? 'Lendo geometria…' : mesh ? 'Atualizar malha' : 'Gerar malha de colisão'}
          </button>
        )}
        {mesh && (
          <button
            type="button"
            className="btn sub-btn"
            title="Restaurar a forma anterior e liberar a escolha do tipo de corpo."
            onClick={() =>
              edit((c) => {
                delete c.triangleMesh
              })
            }
          >
            Remover malha
          </button>
        )}
      </div>
      {mesh && (
        <small>
          {canBake
            ? 'Cópia estática. Atualize ao alterar a geometria de origem.'
            : 'A cópia estática foi preservada. Selecione uma forma 3D ou um modelo para atualizar.'}
        </small>
      )}
      {error && (
        <small className="err" role="alert">
          {error}
        </small>
      )}
    </div>
  )
}
