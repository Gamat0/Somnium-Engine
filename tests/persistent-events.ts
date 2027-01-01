// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { capturePrefab, copyObjects, insertPrefab } from '../editor/prefab-ops'
import { entity, instantiate, part, project, validate } from '../engine/model'
import type { EventBinding } from '../engine/model'
import { world } from './managed'

function sample(mode: '2D' | '3D') {
  const p = project('Interruptor', mode)
  p.scripts.push(
    {
      id: 'sender',
      name: 'Emitter.cs',
      code: `using Somnium;
using Somnium.Events;
public class Emitter : SomniumBehaviour {
    public UnityEvent loaded;
    public readonly UnityEvent<bool> toggled = new();
    [SerializeField] UnityEvent<string,int,float,bool> status = new();
    [HideInInspector] public UnityEvent preserved = new();
    void Awake() {
        loaded.AddListener(() => Debug.Log("fim"));
        loaded.Invoke();
        toggled.Invoke(false);
        status.Invoke("valor", 3, 2f, true);
        preserved.Invoke();
    }
}`,
    },
    {
      id: 'receiver',
      name: 'Receiver.cs',
      code: `using Somnium;
public class Receiver : SomniumBehaviour {
    public string prefix;
    public void Set(bool value) { Debug.Log(prefix + (value ? "+" : "-")); }
    public void Set(int value) { Debug.Log(prefix + value); }
    public void Set(string text) { Debug.Log(prefix + text); }
    public void Set(GameObject obj) { Debug.Log(prefix + obj.name); }
    public void Report(string name, int count, float k, bool enabled) {
        if (k == 2 && enabled) Debug.Log(prefix + name + count);
    }
    public void Print() { Debug.Log(prefix + "OK"); }
}`,
    },
  )
  const target = entity('Painel', {
    id: 'panel',
    active: false,
    ui: part('ui'),
    light: part('light'),
    components: ['primeiro', 'segundo'].map((id) => ({
      id,
      enabled: true,
      script: 'receiver',
      values: { prefix: id + '/' },
    })),
  })
  const call = (
    method: string,
    mode: EventBinding['mode'],
    arg?: EventBinding['argument'],
    component = 'segundo',
  ): EventBinding => ({
    target: target.id,
    component,
    method,
    mode,
    state: 'RuntimeOnly',
    ...(arg === undefined ? {} : { argument: arg }),
  })
  const sender = entity('Controle', {
    id: 'control',
    components: [
      {
        id: 'segundo',
        enabled: true,
        script: 'sender',
        values: {},
        events: {
          loaded: [
            call('Print', 'void'),
            { ...call('Set', 'int', 0), state: 'Off' },
            call('Set', 'int', 2147483647),
            call('Set', 'string', 'control'),
            call('Set', 'GameObject', 'control'),
            call('set_text', 'string', 'Iniciado', '$UIElement'),
            call('set_intensity', 'float', 7.25, '$Light'),
            call('SetActive', 'bool', true, '$GameObject'),
            { ...call('Set', 'bool', true, 'primeiro'), state: 'EditorAndRuntime' },
            { ...call('Print', 'void'), target: 'ausente' },
            call('Inexistente', 'void'),
          ],
          toggled: [call('Set', 'dynamic'), call('set_enabled', 'dynamic', undefined, '$Light')],
          status: [call('Report', 'dynamic')],
          preserved: [call('Set', 'string', 'oculto')],
        },
      },
    ],
  })
  target.parent = sender.id
  p.scenes[0].entities.push(sender, target)
  return { p, target, sender }
}

test('Inspetor · projeto salvo, reaberto e executado com vínculos fixos e dinâmicos', () => {
  for (const mode of ['2D', '3D'] as const) {
    const { p, sender, target } = sample(mode)
    const saved = validate(JSON.parse(JSON.stringify(p)))
    assert.deepEqual(saved.scenes[0].entities.find((o) => o.id === sender.id)?.components, sender.components)
    const messages: string[] = []
    const errors: string[] = []
    const w = world(saved, saved.start, {
      sound() {},
      stopSound() {},
      log(text, error) {
        if (error) errors.push(text)
        else if (!text.startsWith('Cena carregada')) messages.push(text.split(' · ').at(-1)!)
      },
    })
    try {
      w.step()
      w.step()
      assert.deepEqual(errors, [])
      assert.deepEqual(messages, [
        'segundo/OK',
        'segundo/2147483647',
        'segundo/control',
        'segundo/Controle',
        'primeiro/+',
        'fim',
        'segundo/-',
        'segundo/valor3',
        'segundo/oculto',
      ])
      const result = w.find(target.id)!
      assert.equal(result.ui?.text, 'Iniciado')
      assert.equal(result.light?.power, 7.25)
      assert.equal(result.light?.enabled, false)
      assert.equal(result.active, true)
      assert.equal(target.active, false)
    } finally {
      w.dispose()
    }
  }
})

test('Inspetor · duplicação e prefab remapeiam IDs de componentes e argumentos sem alterar texto', () => {
  const { p, sender, target } = sample('3D')
  const source = [sender, target]
  const { file } = capturePrefab(p, p.scenes[0], sender)
  for (const [a, b] of [instantiate(source), copyObjects(p, source), file.entities, insertPrefab(p, file)]) {
    assert.notEqual(a.id, sender.id)
    assert.notEqual(b.id, target.id)
    const calls = a.components![0].events!.loaded
    assert.equal(calls[0].target, b.id)
    assert.equal(calls[0].component, b.components![1].id)
    assert.equal(calls[3].argument, 'control')
    assert.equal(calls[4].argument, a.id)
    assert.equal(calls[5].component, '$UIElement')
    assert.equal(calls[8].component, b.components![0].id)
    assert.notEqual(calls[0].component, a.components![0].id)
  }
  const [single] = instantiate([sender])
  assert.equal(single.components![0].events!.loaded[0].target, target.id)
  assert.equal(single.components![0].events!.loaded[0].component, 'segundo')
  const [detached] = instantiate([sender], false)
  assert.equal(detached.components![0].events!.loaded[0].target, '')
})

test('Instantiate em C# · um vínculo no clone resolve o filho e o argumento da cópia já na primeira chamada', () => {
  const p = project('Cópias', '3D')
  p.scripts.push(
    {
      id: 'holder',
      name: 'Holder.cs',
      code: `using Somnium;
using Somnium.Events;
public class Holder : SomniumBehaviour {
    public UnityEvent ready = new();
}`,
    },
    {
      id: 'display',
      name: 'Panel.cs',
      code: `using Somnium;
public class Panel : SomniumBehaviour {
    public void Show(GameObject root) {
        GetComponent<UIElement>().text = root.name;
        gameObject.name = "Cópia ligada";
    }
}`,
    },
    {
      id: 'copy',
      name: 'CopyTest.cs',
      code: `using Somnium;
public class CopyTest : SomniumBehaviour {
    public GameObject model;
    void Start() {
        var copy = Instantiate(model);
        copy.SetActive(true);
        copy.GetComponent<Holder>().ready.Invoke();
    }
}`,
    },
  )
  const child = entity('Legenda', {
    ui: part('ui', { text: 'Original' }),
    components: [{ id: 'panel', script: 'display', enabled: true, values: {} }],
  })
  const root = entity('Modelo', {
    id: 'template',
    active: false,
    components: [
      {
        id: 'source',
        script: 'holder',
        enabled: true,
        values: {},
        events: {
          ready: [
            {
              target: child.id,
              component: 'panel',
              method: 'Show',
              mode: 'GameObject',
              state: 'RuntimeOnly',
              argument: 'template',
            },
          ],
        },
      },
    ],
  })
  child.parent = root.id
  p.scenes[0].entities.push(
    root,
    child,
    entity('Montagem', {
      components: [{ id: 'factory', script: 'copy', enabled: true, values: { model: root.id } }],
    }),
  )
  const errors: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(text, error) {
      if (error) errors.push(text)
    },
  })
  try {
    w.step()
    w.step()
    assert.deepEqual(errors, [])
    assert.equal(w.find(child.id)?.name, 'Legenda')
    assert.equal(w.find(child.id)?.ui?.text, 'Original')
    assert.equal(w.find('Cópia ligada')?.ui?.text, 'Modelo(Clone)')
    assert.equal(w.find('Cópia ligada')?.parent, w.find('Modelo(Clone)')?.id)
  } finally {
    w.dispose()
  }
})

test('Inspetor · rejeita argumentos e estados inválidos sem exigir eventos de projetos antigos', () => {
  const { p, sender } = sample('2D')
  const part = sender.components![0]
  const calls = part.events!.loaded
  calls[2].argument = 2147483648
  assert.throws(() => validate(p))
  calls[2].argument = -2147483648
  validate(p)
  calls[1].state = 'Ativo' as EventBinding['state']
  assert.throws(() => validate(p))
  calls[1].state = 'RuntimeOnly'
  calls[1].argument = '25'
  assert.throws(() => validate(p))
  calls[1].argument = 25
  part.events!.loaded = Array.from({ length: 257 }, () => calls[0])
  assert.throws(() => validate(p))
  delete part.events
  assert.equal(
    validate(p).scenes[0].entities.find((o) => o.id === sender.id)?.components![0].events,
    undefined,
  )
})
