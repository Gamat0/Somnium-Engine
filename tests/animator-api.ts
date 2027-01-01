// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { clone, entity, part, project, validate } from '../engine/model'
import type { Entity, Project } from '../engine/model'
import { world } from './managed'

type Graph = NonNullable<Entity['stateMachine']>
type Transition = Graph['transitions'][number]
const condition = (variable: string, value = 1): Transition['conditions'][number] => ({
  source: 'variable',
  variable,
  op: 'eq',
  value,
})
function clip(from: number, to = from, duration = 1, rotation = 0, pingpong = false) {
  return part('animator', {
    duration,
    auto: false,
    loop: !pingpong,
    pingpong,
    keys: [
      { track: 'x', time: 0, value: from, ease: 'linear' },
      { track: 'x', time: duration, value: to, ease: 'linear' },
      { track: 'ry', time: 0, value: rotation, ease: 'linear' },
    ],
  })
}
function graph(transitions: Transition[] = []): Graph {
  return {
    version: 1,
    enabled: true,
    initial: 'rest',
    transitions,
    states: [
      { id: 'rest', name: 'Parado', x: 0, y: 0, clip: clip(1, 1, 2, 350) },
      { id: 'run', name: 'Avançar "já"', x: 300, y: 0, clip: clip(3, 7, 1, 10) },
      { id: 'back', name: 'Recuar', x: 300, y: 240, clip: clip(9, 11, 0.5, 10, true) },
    ],
  }
}
function driver(code: string, stateMachine = graph()) {
  const p = project('Animator em C#', '3D')
  const owner = entity('Alvo', {
    stateMachine,
    components: [{ id: 'driver', script: 'test', enabled: true, values: {} }],
  })
  p.scripts = [{ id: 'test', name: 'Controle.cs', code }]
  p.scenes[0].entities.push(owner)
  return { p, owner }
}
function start(p: Project) {
  const errors: string[] = []
  const w = world(validate(p), p.start, {
    log: (message, error) => {
      if (error) errors.push(message)
    },
    sound() {},
    stopSound() {},
  })
  const step = (count = 1) => {
    for (let i = 0; i < count; i++) w.step()
    assert.deepEqual(errors, [])
  }
  return { w, step }
}
const near = (a: number, b: number) => assert.ok(Math.abs(a - b) < 1e-5, a + ' ≠ ' + b)

test('Animator C# · parâmetros locais, gatilho pendente, consumo por rota e prioridade sobre Game', () => {
  const g = graph([
    {
      id: 'blocked',
      from: '*',
      to: 'back',
      exit: 0,
      blend: 0,
      conditions: [condition('outro'), condition('bloqueio')],
    },
    {
      id: 'go',
      from: 'rest',
      to: 'run',
      exit: 0,
      blend: 0,
      conditions: [condition('salto'), condition('ritmo', 3.25), condition('vidas', -5), condition('livre')],
    },
  ])
  const { p, owner } = driver(
    `using Somnium;
public class Controle : SomniumBehaviour {
  void Update() {
    int n = Time.frameCount;
    var a = GetComponent<Animator>();
    if (n == 1) {
      Game.SetVariable("ritmo", 77);
      Game.SetVariable("salto", 1);
      Game.SetVariable("livre", 1);
      a.SetFloat("ritmo", 3.25f);
      a.SetInteger("vidas", -5);
      a.SetBool("livre", false);
      a.SetTrigger("salto");
      a.SetTrigger("outro");
    }
    if (n == 2) a.SetBool("livre", true);
    if (n == 3) a.Play("rest");
    if (n == 5) { a.SetTrigger("salto"); a.ResetTrigger("salto"); }
    if (n == 6) a.ClearParameter("salto");
    if (n == 7) { a.SetBool("livre", false); a.Play(); }
  }
  void LateUpdate() {
    var a = GetComponent<Animator>();
    var b = GameObject.Find("Irmão").GetComponent<Animator>();
    int n = Time.frameCount;
    if (a.GetFloat("ritmo") != 3.25f || a.GetInteger("vidas") != -5 || !a.GetBool("outro"))
      Debug.LogError("Um parâmetro persistente ou gatilho de outra rota foi perdido");
    if (b.GetFloat("ritmo") != 0 || b.GetBool("salto") || b.GetInteger("vidas") != 0)
      Debug.LogError("Vazamento de parâmetro entre instâncias");
    if (a.GetBool("salto") != (n == 1)) Debug.LogError("Consumo incorreto do gatilho");
    if (a.GetBool("livre") != (n > 1 && n < 7)) Debug.LogError("Valor persistente alterado");
    Game.SetVariable("quadro", n);
  }
}`,
    g,
  )
  const sibling = entity('Irmão', { stateMachine: clone(g) })
  p.scenes[0].entities.push(sibling)
  const before = JSON.stringify(p)
  const { w, step } = start(p)
  try {
    for (const x of [1, 3, 1, 1, 1, 3, 1]) {
      step()
      near(w.find(owner.id)!.position[0], x)
      near(w.find(sibling.id)!.position[0], 1)
    }
    assert.equal(w.variables.get('quadro'), 7)
    assert.equal(w.variables.get('ritmo'), 77)
    assert.equal(w.variables.get('salto'), 1)
    assert.equal(w.variables.has('vidas'), false)
    assert.equal(JSON.stringify(p), before)
  } finally {
    w.dispose()
  }
})

test('Animator C# · nome e ID, tempo normalizado, mistura, interrupção e ciclo de ida e volta', () => {
  const { p, owner } = driver(String.raw`using Somnium;
public class Controle : SomniumBehaviour {
  AnimatorStateInfo first;
  void Update() {
    var a = GetComponent<Animator>();
    switch (Time.frameCount) {
      case 1:
        a.Play("Parado", 0, .25f);
        first = a.GetCurrentAnimatorStateInfo(0);
        if (a.layerCount != 1 || !first.isValid || !first.IsName("Parado") || !first.IsName("rest") ||
            first.normalizedTime != .25f || first.length != 2 || !first.loop || first.pingPong)
          Debug.LogError("Estado de entrada inválido");
        if (!a.HasState("run") || !a.HasState(0, "Avançar \"já\"") || a.HasState("ausente") ||
            a.HasState(3, "run") || a.GetCurrentAnimatorStateInfo(2).isValid) Debug.LogError("Consulta inválida");
        a.Play("ausente");
        a.Play("run", 3);
        break;
      case 2: a.CrossFade("Avançar \"já\"", .1f, 0, .5f); break;
      case 15: a.Play("back", normalizedTime: .75f); break;
      case 31: a.CrossFadeInFixedTime("run", .2f, 0, .5f, .5f); break;
      case 32: a.CrossFadeInFixedTime("rest", .2f); break;
      case 45: a.Play("run", normalizedTime: 1.25f); break;
      case 46: a.Play(); break;
    }
  }
  void LateUpdate() {
    var a = GetComponent<Animator>();
    var info = a.GetCurrentAnimatorStateInfo();
    if (info.id == "run" && (!info.IsName("Avançar \"já\"") || info.name != "Avançar \"já\""))
      Debug.LogError("Nome com acentos ou aspas");
    if (info.IsName("back") && (!info.pingPong || info.loop || info.length != 1)) Debug.LogError("Ciclo incorreto");
    if (!first.IsName("rest") || first.normalizedTime != .25f) Debug.LogError("O retrato anterior mudou");
    Game.SetVariable("mistura", a.IsInTransition(0) ? 1 : 0);
    Game.SetVariable("tempo", info.normalizedTime);
  }
}`)
  const { w, step } = start(p)
  try {
    const actor = w.find(owner.id)!
    const pose = (steps: number, x: number, blending: number, normalized: number) => {
      step(steps)
      near(actor.position[0], x)
      assert.equal(w.variables.get('mistura'), blending)
      near(w.variables.get('tempo')!, normalized)
    }
    pose(1, 1, 0, 0.25)
    pose(1, 1, 1, 0.5)
    pose(6, 3.2, 1, 0.6)
    near(actor.rotation[1], 360)
    pose(6, 5.8, 0, 0.7)
    near(actor.rotation[1], 10)
    pose(1, 10, 0, 0.75)
    pose(15, 9, 0, 1)
    pose(1, 7, 1, 0.5)
    pose(1, 7, 1, 0)
    pose(6, 4, 1, 0.05)
    pose(6, 1, 0, 0.1)
    pose(1, 4, 0, 1.25)
    pose(1, 1, 0, 0)
  } finally {
    w.dispose()
  }
})

test('Animator C# · prefab configurado antes de Start, reinício, clipe legado e prioridade do diretor', () => {
  const { p } = driver(`using Somnium;
public class Controle : SomniumBehaviour {
  void Update() {
    if (Time.frameCount != 1) return;
    var own = GetComponent<Animator>();
    if (own.GetInteger("fase") != 0) Debug.LogError("Parâmetro preservado ao reiniciar a cena");
    own.SetInteger("fase", 7);
    var hero = Game.Spawn("Modelo", Vector3.zero).GetComponent<Animator>();
    hero.SetBool("ativo", true);
    hero.Play("run", 0, .5f);
    if (!hero.GetBool("ativo") || !hero.GetCurrentAnimatorStateInfo().IsName("run")) Debug.LogError("Prefab");
    var legacy = GameObject.Find("Antigo").GetComponent<Animator>();
    if (legacy.GetCurrentAnimatorStateInfo().isValid || legacy.HasState("rest")) Debug.LogError("Clipe avulso");
    legacy.Play();
    var directed = GameObject.Find("Dirigido").GetComponent<Animator>();
    directed.CrossFade("run", .01f);
    if (directed.HasState("run") || directed.IsInTransition()) Debug.LogError("Controlador suspenso");
    Game.SetVariable("executou", 1);
  }
}`)
  p.prefabs.push({ id: 'model', name: 'Modelo', entities: [entity('Instância', { stateMachine: graph() })] })
  p.scenes[0].entities.push(
    entity('Antigo', { animator: clip(17) }),
    entity('Dirigido', {
      animator: { ...clip(27), auto: true },
      stateMachine: { ...graph(), enabled: false, suspendedByDirector: true },
    }),
  )
  const { w, step } = start(p)
  try {
    for (let repeat = 0; repeat < 2; repeat++) {
      if (repeat) w.restart()
      step(2)
      assert.equal(w.variables.get('executou'), 1)
      near(w.find('Instância')!.position[0], 5 + 4 / 60)
      near(w.find('Antigo')!.position[0], 17)
      near(w.find('Dirigido')!.position[0], 27)
    }
  } finally {
    w.dispose()
  }
})

test('Animator · nomes duplicados exigem ID e comandos desconhecidos preservam a pose', () => {
  const p = project('Identificadores', '2D')
  const g = graph()
  g.states[1].name = g.states[2].name = 'Repetido'
  const actor = entity('Alvo', { stateMachine: g })
  const { id } = actor
  p.scenes[0].entities.push(actor)
  const { w, step } = start(p)
  const call = (op: string, key: string) => w.managedCall(op, id, key, 0, 0, 0)
  try {
    step()
    assert.equal(call('animHas', 'Repetido'), '0')
    assert.equal(call('animPlay', 'Repetido'), '0')
    near(w.find(id)!.position[0], 1)
    assert.equal(call('animPlay', 'back'), '1')
    near(w.find(id)!.position[0], 9)
    assert.equal(call('animFade', 'ausente'), '0')
    near(w.find(id)!.position[0], 9)
  } finally {
    w.dispose()
  }
})

test('Animator C# · exemplo Pulso.cs do guia, retorno por ciclo e interrupção por tecla', () => {
  const guide = readFileSync('docs/Animator-CSharp-Windows.md', 'utf8')
  const code = guide.split('```csharp')[1]?.split('```')[0]
  assert.ok(code, 'O guia precisa incluir o código completo de Pulso.cs')
  const g = graph([
    { id: 'pulse', from: 'rest', to: 'run', exit: 0, blend: 0, conditions: [condition('pulso')] },
    {
      id: 'return',
      from: 'run',
      to: 'rest',
      exit: 0,
      blend: 0,
      conditions: [{ source: 'cycles', op: 'gte', value: 1, variable: '' }],
    },
  ])
  g.states[1].name = 'Movimento'
  const { p, owner } = driver(code, g)
  p.scripts[0].name = 'Pulso.cs'
  const { w, step } = start(p)
  try {
    const actor = w.find(owner.id)!
    const tap = (key: string) => {
      w.input.press(key)
      step()
      w.input.release(key)
    }
    step()
    near(actor.position[0], 1)
    tap('Space')
    near(actor.position[0], 3)
    step(60)
    near(actor.position[0], 1)
    tap('Space')
    near(actor.position[0], 3)
    tap('KeyR')
    step(5)
    assert.ok(actor.position[0] > 1 && actor.position[0] < 3)
    step(4)
    near(actor.position[0], 1)
  } finally {
    w.dispose()
  }
})
