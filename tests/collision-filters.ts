// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { CollisionFilters, filterCapacity } from '../engine/collision-filters'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity, Project } from '../engine/model'
import type { World } from '../engine/world'

test('Física · pares ignorados têm capacidade própria e sobrevivem à reordenação dos corpos', () => {
  const filters = new CollisionFilters()
  const packet = new Uint32Array(filterCapacity)
  const bodies = Array.from({ length: 8192 }, (_, i) => ({ id: String(i) }) as Entity)
  for (let i = 0; i < 256; ++i)
    for (let j = 8064; j < 8192; ++j) assert.equal(filters.pair(String(i), String(j), 1), 1)
  assert.equal(filters.pair('8191', '255', 1), 1)
  assert.equal(filters.pair('256', '8191', 1), -1)
  assert.equal(filters.pair('8191', '256'), 0)
  filters.pack(bodies, 2, packet)
  assert.equal(packet[0], filterCapacity)
  assert.equal(packet.at(-1), (255 << 13) | 8191)
  filters.pack(bodies.reverse(), 2, packet)
  assert.equal(packet[0], filterCapacity)
  assert.equal(packet.at(-1), (127 << 13) | 8191)
  filters.forget('8191')
  assert.equal(filters.pair('0', '8191'), 0)
  assert.equal(filters.pair('0', '8190'), 1)
  assert.equal(filters.pair('256', '8191', 1), 1)
  filters.pack(bodies, 2, packet)
  assert.equal(packet[0], filterCapacity - 255)
  filters.clear()
  filters.pack(bodies, 2, packet)
  assert.equal(packet[0], 0)
})

export function testCollisionFilters(world: (p: Project) => World) {
  function run(p: Project, root: Entity, code: string, unity = false) {
    root.components = [{ id: 'shot', script: 'filter', enabled: true, values: {} }]
    p.scenes[0].gravity = 0
    p.scenes[0].entities.push(root)
    p.scripts = [
      {
        id: 'filter',
        name: 'Filtro.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Filtro : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    void Check(bool ok, string reason) {
        if (ok) return;
        Game.Lose(reason);
        throw new System.Exception(reason);
    }
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      for (let i = 0; i < 8 && w.status === 'playing'; ++i) w.step()
      assert.equal(w.status, 'won', w.result || 'Sequência de contatos incompleta.')
      // A troca de cena preserva os IDs originais, mas descarta os filtros temporários.
      w.restart()
      const d = w.scene.mode === '2D' ? 2 : 3
      assert.equal(w.managedCall('collisionMask', '', '', d, 0, -1), '65535')
      for (const e of w.scene.entities)
        assert.equal(w.managedCall('ignoreCollision', e.id, root.id, d, -1, 0), '0')
    } finally {
      w.dispose()
    }
  }

  for (const mode of ['2D', '3D'] as const) {
    const flat = mode === '2D'
    const suffix = flat ? '2D' : ''
    const api = 'Physics' + suffix
    const collider = 'Collider' + suffix
    const otherApi = flat ? 'Physics' : 'Physics2D'
    test('Unity C# · filtros de par e camada antes da colisão contínua em ' + mode, () => {
      const p = project('Disparo ' + mode, mode)
      const target = (name: string, x: number, layer: number, sensor = false) =>
        entity(name, {
          position: vec(x, 0, 0),
          collider: part('collider', { size: vec(0.02, 1, 1), layer, sensor }),
        })
      p.scenes[0].entities.push(
        target('Fonte', -3, 1),
        target('Portal', -2, 1, true),
        target('Parede', 0, 2),
        target('Sensor', 1, 2, true),
        target('Destino', 4, 4),
      )
      const body = entity('Disparo', {
        position: vec(-5, 0, 0),
        collider: part('collider', {
          type: 'dynamic',
          size: vec(0.02, 0.02, 0.02),
          velocity: vec(1200, 0, 0),
          continuous: true,
        }),
      })
      run(
        p,
        body,
        `
    void Start() {
        var me = GetComponent<${collider}>();
        var source = GameObject.Find("Fonte").GetComponent<${collider}>();
        var gate = GameObject.Find("Portal").GetComponent<${collider}>();
        var wall = GameObject.Find("Parede").GetComponent<${collider}>();
        Check(!${api}.GetIgnoreCollision(me, source), "par inicial");
        ${api}.IgnoreCollision(me, source);
        ${api}.IgnoreCollision(source, me, ignore: true);
        ${api}.IgnoreCollision(gate, me);
        ${api}.IgnoreLayerCollision(layer1: 0, layer2: 1);
        Check(${api}.GetIgnoreCollision(source, me) && ${api}.GetIgnoreCollision(me, gate), "simetria");
        Check(!${api}.GetIgnoreCollision(me, wall), "par e camada independentes");
        Check(${api}.GetIgnoreLayerCollision(1, 0) && !${otherApi}.GetIgnoreLayerCollision(1, 0), "dimensão");
        Check(${flat ? 'Physics2D.OverlapPoint(new Vector2(-2, 0), 1) == gate && Physics2D.OverlapPoint(Vector2.zero, 2) == wall' : 'Physics.CheckSphere(new Vector3(-2, 0, 0), .1f, 1) && Physics.CheckSphere(Vector3.zero, .1f, 2)'}, "consulta independente");
    }
    void OnTriggerEnter${suffix}() { Game.Lose("gatilho bloqueado"); }
    void OnCollisionEnter${suffix}(Collision${suffix} hit) {
        Check(hit.gameObject.name == "Destino" && Mathf.Abs(transform.position.x - 3.98f) < .0001f, "destino");
        Game.Win();
    }`,
        true,
      )
    })

    test('C# · filtro no callback produz Exit, nova entrada e limpeza ao desativar em ' + mode, () => {
      const p = project('Sensor ' + mode, mode)
      p.scenes[0].entities.push(
        entity('Sensor', { collider: part('collider', { sensor: true, layer: 32768 }) }),
      )
      const body = entity('Ator', { collider: part('collider', { type: 'dynamic' }) })
      run(
        p,
        body,
        `
    int step;
    void OnTriggerStay${suffix}() { Game.Lose("permanência indevida"); }
    void OnTriggerEnter${suffix}(${collider} sensor) {
        var me = GetComponent<${collider}>();
        Check(!${api}.GetIgnoreCollision(me, sensor), "entrada");
        if (step == 0) {
            ${api}.IgnoreCollision(me, sensor);
            step = 1;
        } else if (step == 2) {
            ${api}.IgnoreLayerCollision(15, 0);
            step = 3;
        } else {
            Check(step == 4, "ordem");
            ${api}.IgnoreCollision(sensor, me);
            sensor.gameObject.SetActive(false);
            ${api}.IgnoreCollision(sensor, me);
            sensor.gameObject.SetActive(true);
            Check(!${api}.GetIgnoreCollision(me, sensor), "desativação");
            ${api}.IgnoreCollision(sensor, me);
            sensor.gameObject.Destroy();
            Check(!${api}.GetIgnoreCollision(me, sensor), "destruição");
            Game.Win();
        }
    }
    void OnTriggerExit${suffix}(${collider} sensor) {
        var me = GetComponent<${collider}>();
        if (step == 1) {
            Check(${api}.GetIgnoreCollision(sensor, me), "saída do par");
            ${api}.IgnoreCollision(sensor, me, false);
            step = 2;
        } else {
            Check(step == 3 && ${api}.GetIgnoreLayerCollision(0, 15), "saída por camada");
            ${api}.IgnoreLayerCollision(0, 15, false);
            step = 4;
        }
    }`,
      )
    })
  }

  test('Física 2D · máscara simétrica, duas linhas do mesmo mapa e limpeza por reinício', () => {
    const p = project('Mapa', '2D')
    p.scenes[0].entities.push(
      entity('Mapa', { tiles: part('tiles', { solid: true, data: { '0,0': '#ffffff', '0,1': '#ffffff' } }) }),
    )
    const body = entity('Zona', {
      position: vec(0, 0.5, 0),
      collider: part('collider', { sensor: true, layer: 2 }),
    })
    run(
      p,
      body,
      `
    Collider2D map, me;
    void Start() {
        map = GameObject.Find("Mapa").GetComponent<Collider2D>();
        me = GetComponent<Collider2D>();
        Physics2D.SetLayerCollisionMask(1, 0);
        Check(Physics2D.GetLayerCollisionMask(1) == 0 && Physics2D.GetIgnoreLayerCollision(1, 1), "mesma camada");
        Check(Physics2D.GetLayerCollisionMask(0) == 65533, "máscara inversa");
        Physics2D.SetLayerCollisionMask(1, -1);
        Check(Physics2D.GetLayerCollisionMask(0) == 65535, "restauração");
        Physics2D.IgnoreCollision(map, me);
    }
    void LateUpdate() {
        if (Time.frameCount == 1) Physics2D.IgnoreCollision(me, map, false);
    }
    void OnTriggerEnter2D(Collider2D other) {
        Check(Time.frameCount == 2 && other == map, "linhas do mapa");
        Physics2D.SetLayerCollisionMask(0, 0);
        Physics2D.IgnoreCollision(map, me);
        Game.Win();
    }`,
      true,
    )
  })
}
