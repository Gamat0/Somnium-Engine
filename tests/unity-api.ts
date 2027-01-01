// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import { readFileSync } from 'node:fs'
import assert from 'node:assert/strict'
import { entity, part, project, scene, validate, vec } from '../engine/model'
import { createMaterial, assignMaterial } from '../engine/materials'
import { applySurfaceDelta, renderEntity } from '../engine/material-runtime'
import { portUnity, world } from './managed'

const scripts = [
  {
    id: 'pilot',
    name: 'Pilot.cs',
    code: `using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using System.Collections.Generic;
public class Pilot : MonoBehaviour {
    [SerializeField] private Transform mount;
    [SerializeField] private Projectile projectile;
    [Min(5), FormerlySerializedAs("speed")] public int force;
    static string comment = "UnityEngine.MonoBehaviour";
    class Sample { public int position = 9; }
    void Awake() {
        var list = new List<IShot>();
        GetComponentsInChildren(true, list);
        Debug.Log(comment + ":" + new Sample().position + ":" + force + ":" + list.Count);
        Debug.Log(mount.position.x + ":" + projectile.power + ":" + (projectile.owner == this));
        Debug.Log((GameObject.Find("Pilot/Mount") == mount.gameObject) + ":" +
            (GameObject.Find("Shot") == null) + ":" + (Camera.main != null));
        Debug.Log((mount.GetComponentInParent(typeof(Pilot)) == this) + ":" +
            (FindFirstObjectByType<Projectile>(FindObjectsInactive.Include) == projectile));
    }
    void Start() {
        projectile.power += force;
        Quaternion turn = mount.rotation;
        var other = UnityEngine.Object.Instantiate(projectile, mount.position, turn);
        other.gameObject.SetActive(true);
        other.transform.Translate(Vector3.up);
        Debug.Log(other.name + ":" + other.power + ":" + other.transform.position.y);
        Debug.Log((other.self == other.transform) + ":" + (other.owner == this));
        var child = new GameObject("New");
        child.transform.SetParent(mount, false);
        var boost = child.AddComponent<Boost>();
        Debug.Log((child.GetComponent<Light>() != null) + ":" + (boost.GetInstanceID() != other.GetInstanceID()));
        Destroy(boost);
        Debug.Log((boost == null) + ":" + (child.GetComponent<Boost>() == null));
        Destroy(other.gameObject, 0.02f);
    }
    void Update() {
        if (Time.frameCount == 4) {
            Debug.Log(FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length);
            Scene s = SceneManager.GetActiveScene();
            if (gameObject.scene == s && s.buildIndex == 0 && s.rootCount > 0 && SceneManager.sceneCountInBuildSettings == 2)
                SceneManager.LoadScene(s.buildIndex + 1);
        }
    }
}`,
  },
  {
    id: 'shot',
    name: 'Projectile.cs',
    code: `using UnityEngine;
public interface IShot {}
public class Projectile : MonoBehaviour, IShot {
    public Transform self;
    public Pilot owner;
    public int power;
    void Awake() { Debug.Log("Awake " + name); }
    void OnDestroy() { Debug.Log("Destroy " + name); }
}`,
  },
  {
    id: 'boost',
    name: 'Boost.cs',
    code: `using UnityEngine;
[RequireComponent(typeof(Light)), DisallowMultipleComponent]
public class Boost : MonoBehaviour { void Awake() { Debug.Log("Boost " + transform.position.x); } }`,
  },
  {
    id: 'init',
    name: 'Init.cs',
    code: `using U = UnityEngine;
[U.DefaultExecutionOrder(-2)]
public class Init : U.MonoBehaviour {
    void Awake() { U.Debug.Log("init"); }
}`,
  },
]

test('Unity · importação Roslyn preserva membros de usuário e recusa módulos ausentes', () => {
  const { analysis, converted } = portUnity(scripts)
  assert.deepEqual(
    analysis.diagnostics.filter((d) => d.severity === 'error'),
    [],
  )
  assert.equal(analysis.types.length, 4)
  const pilot = analysis.types.find((t) => t.name === 'Pilot')!
  assert.deepEqual(
    pilot.fields.map((f) => f.kind),
    ['GameObject', 'GameObject', 'int'],
  )
  assert.equal(pilot.fields[2].min, 5)
  assert.deepEqual(Reflect.get(pilot.fields[2], 'aliases'), ['speed'])
  assert.match(converted[0].code, /mount\.worldRotation/)
  assert.match(converted[0].code, /new Sample\(\)\.position/)
  assert.match(converted[0].code, /"UnityEngine.MonoBehaviour"/)
  assert.equal(
    portUnity([
      {
        id: 'x',
        name: 'Bad.cs',
        code: 'using UnityEngine; public class Bad : MonoBehaviour { void Start(){ UnityEditor.Selection.Clear(); } }',
      },
    ]).analysis.ok,
    false,
  )
})

test('Unity · C# original executa em projeto Somnium, instancia hierarquia e muda de cena por índice', () => {
  const p = project('Unity', '3D')
  p.scripts = scripts
  const pilot = entity('Pilot', { position: vec(10, 0, 0) })
  const mount = entity('Mount', { position: vec(3, 1, 0), parent: pilot.id })
  const shot = entity('Shot', { active: false, parent: pilot.id })
  pilot.components = [
    { id: 'a', enabled: true, script: 'pilot', values: { mount: mount.id, projectile: shot.id, speed: 2 } },
    { id: 'b', enabled: true, script: 'init', values: {} },
  ]
  shot.components = [
    { id: 'c', enabled: true, script: 'shot', values: { owner: pilot.id, self: shot.id, power: 12 } },
  ]
  p.scenes[0].entities.push(pilot, mount, shot)
  p.scenes.push(scene('Next', '3D'))
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) log.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  assert.deepEqual(log, [
    'init',
    'UnityEngine.MonoBehaviour:9:5:1',
    '13:12:True',
    'True:True:True',
    'True:True',
  ])
  w.step()
  assert.deepEqual(log.slice(5), [
    'Awake Shot(Clone)',
    'Shot(Clone):17:2',
    'True:True',
    'Boost 13',
    'True:True',
    'True:True',
  ])
  assert.equal(w.find('New')?.parent, mount.id)
  assert.equal(w.find('Shot(Clone)')?.position[0], 13)
  w.step()
  w.step()
  assert.equal(log.at(-1), 'Destroy Shot(Clone)')
  w.step()
  assert.equal(w.scene.name, 'Next')
  assert.equal(log.at(-1), '0')
  assert.equal(
    p.scenes[0].entities.some((e) => e.name === 'New'),
    false,
  )
  w.dispose()
})

test('Unity · projeção de câmera com pai, ponteiro em pixels, lente e raios físicos', () => {
  const p = project('Câmera', '3D')
  p.width = 1600
  p.height = 800
  const base = p.scenes[0]
  const parent = entity('Tripé', { position: vec(10, 0, 0), rotation: vec(0, 90, 0) })
  const lens = entity('Lente', {
    parent: parent.id,
    camera: part('camera'),
    tag: 'MainCamera',
    components: [{ id: 'run', enabled: true, script: 'scope', values: {} }],
  })
  base.camera = lens.id
  base.entities = [lens, parent, entity('Alvo', { collider: part('collider') })]
  p.scripts = [
    {
      id: 'scope',
      name: 'Scope.cs',
      code: `using UnityEngine;
public class Scope : MonoBehaviour {
    void Start() {
        Camera c = Camera.main;
        c.orthographic = false;
        c.fieldOfView = 90;
        Vector2 mouse = Input.mousePosition;
        Debug.Log(mouse.x + ":" + mouse.y + ":" + Screen.width + ":" + Screen.height);
        Vector3 sample = new Vector3(0, 5, -10);
        Vector3 screen = c.WorldToScreenPoint(sample);
        Debug.Log((Vector3.Distance(screen, new Vector3(1200, 600, 10)) < .001f) + ":" +
            (Vector3.Distance(c.ScreenToWorldPoint(screen), sample) < .001f));
        Ray ray = c.ScreenPointToRay(mouse);
        Debug.Log(Vector3.Cross(ray.direction, sample - ray.origin).magnitude < .001f);
        Ray center = c.ViewportPointToRay(new Vector3(.5f, .5f));
        if (Physics.Raycast(center, out var hit, 25)) Debug.Log(hit.transform.name);
        c.orthographicSize = 4;
        c.orthographic = true;
        c.cullingMask = 42;
        ray = c.ScreenPointToRay(Input.mousePosition);
        Debug.Log(Vector3.Distance(ray.GetPoint(10 - c.nearClipPlane), new Vector3(0, 2, -4)) < .001f);
    }
}`,
    },
  ]
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) log.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  w.input.pointer = [0.5, 0.5]
  w.step()
  assert.deepEqual(log, ['1200:600:1600:800', 'True:True', 'True', 'Alvo', 'True'])
  assert.equal(w.camera?.camera?.cullingMask, 42)
  assert.equal(w.camera?.camera?.size, 8)
  assert.equal(w.camera?.camera?.fov, 90)
  assert.equal(w.camera?.camera?.projection, 'orthographic')
  w.dispose()
})

test('Unity · mesmo script duas vezes, cópia no Awake, referências, ativação e destruição seletiva', () => {
  const p = project('Duplicatas', '3D')
  const guard = entity('Guarda')
  const source = entity('Fonte', { active: false })
  const socket = entity('Encaixe', { parent: source.id })
  p.scripts = [
    {
      id: 'guard',
      name: 'Guard.cs',
      code: `using UnityEngine;
public class Guard : MonoBehaviour {
    public Pin first;
    public Light lamp;
    private Pin copy;
    private Pin[] source;
    void Awake() {
        source = first.GetComponents<Pin>();
        Debug.Log((first == source[0]) + ":" + source.Length + ":" +
            (lamp == first.GetComponent<Light>()) + ":" + (source[1].owner == this));
        Debug.Log(source[0].number + ":" + source[0].enabled + ":" + source[1].number +
            ":" + source[1].enabled + ":" + (source[1].sibling == first));
        source[1].number = 9;
        copy = Instantiate(source[1]);
        var pair = copy.GetComponents<Pin>();
        Debug.Log((pair[1] == copy) + ":" + (copy.sibling == pair[0]) + ":" +
            (copy.socket.parent == copy.transform) + ":" + (copy.socket != first.socket));
        copy.gameObject.SetActive(true);
        Destroy(pair[0]);
        Destroy(source[0]);
    }
    void Start() {
        Debug.Log((first == null) + ":" + (copy.sibling == null) + ":" + (source[1].sibling == null)
          + ":" + copy.GetComponents<Pin>().Length + ":" + source[1].GetComponents<Pin>().Length);
    }
    void Update() {
        if (Time.frameCount == 2) copy.gameObject.SetActive(false);
        if (Time.frameCount == 3) copy.gameObject.SetActive(true);
        if (Time.frameCount == 4) Destroy(copy, .01f);
        if (Time.frameCount == 6) Debug.Log((copy == null) + ":" + (source[1] != null));
    }
}`,
    },
    {
      id: 'pin',
      name: 'Pin.cs',
      code: `using UnityEngine;
using System.Collections;
[RequireComponent(typeof(Light))]
public class Pin : MonoBehaviour {
    public Transform socket;
    public Pin sibling;
    public Guard owner;
    public int number;
    void Awake() { Debug.Log("awake " + number + " " + enabled); }
    void OnEnable() { Debug.Log("on " + number); }
    IEnumerator Start() {
        Debug.Log("start " + number);
        try { yield return new WaitForSeconds(.5f); Debug.Log("unexpected"); }
        finally { Debug.Log("cancel " + number); }
    }
    void OnDisable() { Debug.Log("off " + number); }
    void OnDestroy() { Debug.Log("destroy " + number); }
}`,
    },
  ]
  guard.components = [
    { id: 'guard', enabled: true, script: 'guard', values: { first: source.id, lamp: source.id } },
  ]
  source.components = [1, 2].map((n) => ({
    id: 'pin' + n,
    enabled: n === 2,
    script: 'pin',
    values: { number: n, socket: socket.id, owner: guard.id, sibling: source.id },
  }))
  p.scenes[0].entities.push(guard, source, socket)
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) log.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  assert.deepEqual(log, [
    'True:2:True:True',
    '1:False:2:True:True',
    'True:True:True:True',
    'awake 1 False',
    'awake 9 True',
    'destroy 1',
    'on 9',
  ])
  for (let i = 0; i < 40; i++) w.step()
  assert.deepEqual(log.slice(7), [
    'True:True:True:1:1',
    'start 9',
    'cancel 9',
    'off 9',
    'on 9',
    'off 9',
    'destroy 9',
    'True:True',
  ])
  assert.equal(w.find('Fonte')?.components?.length, 1)
  assert.equal(w.find('Fonte(Clone)')?.components?.length, 0)
  w.dispose()
})

test('Unity · blocos de material, precedência, cópia e restauração no quadro exibido', () => {
  const p = project('Sobrescritas', '3D')
  const mesh = part('mesh', { color: '#82a7c1', alphaMode: 'blend', metalness: 0.5 })
  const base = createMaterial(p, mesh, 'Compartilhado')
  const twin = part('mesh')
  assignMaterial(twin, base)
  const a = entity('A', {
    mesh,
    components: [{ id: 'owner', script: 'highlight', enabled: true, values: {} }],
  })
  const b = entity('B', { mesh: twin })
  p.scenes[0].entities.push(a, b)
  p.scripts = [
    {
      id: 'highlight',
      name: 'Highlight.cs',
      code: `using UnityEngine;
public class Highlight : MonoBehaviour {
    private Renderer target;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    int tint = Shader.PropertyToID("_BaseColor");
    int texture = Shader.PropertyToID("_BaseColorMap");
    int frame;
    void Start() {
        target = GetComponent<MeshRenderer>();
        block.SetColor(tint, new Color(1, .5f, 0, .25f));
        block.SetVector("_EmissiveColor", new Vector4(0, 0, 3, 1));
        block.SetFloat("_Glossiness", .75f);
        block.SetFloat("_Metallic", .125f);
        block.SetFloat("_AlphaCutoff", .125f);
        block.SetVector("_BaseMap_ST", new Vector4(2, 3, -.25f, .5f));
        block.SetInteger("_Custom", 16777217);
        target.SetPropertyBlock(block);
        block.Clear();
        block.SetColor("_Color", Color.red);
        GetComponent<Renderer>().GetPropertyBlock(block);
        Debug.Log(target.HasPropertyBlock() + ":" + block.HasProperty("_Color") + ":" +
            block.HasColor(tint) + ":" + block.GetColor("_BaseColor").g + ":" +
            block.GetFloat(Shader.PropertyToID("_Metallic")) + ":" + block.GetInteger("_Custom"));
        Debug.Log(target.material.GetFloat("_Metallic") + ":" + target.material.mainTextureScale.x);
        GameObject.Find("B").GetComponent<Renderer>().GetPropertyBlock(block);
        Debug.Log(block.isEmpty + ":" + block.HasVector(tint) + ":" + block.GetFloat("_Metallic"));
    }
    void Update() {
        var m = target.material;
        switch (++frame) {
        case 1:
            m.color = Color.green;
            m.SetFloat("_Metallic", .75f);
            m.SetFloat("_Cutoff", .5f);
            m.SetTextureOffset(texture, new Vector2(.25f, -.75f));
            m.mainTextureScale = new Vector2(4, 2);
            Debug.Log(m.GetTextureScale("_UnlitColorMap").x + ":" + m.mainTextureOffset.y + ":" +
                m.GetVector("_MainTex_ST").w + ":" + m.GetFloat("_AlphaClipThreshold"));
            break;
        case 2:
            block.Clear();
            block.SetFloat("_NormalScale", 2);
            target.SetPropertyBlock(block, 0);
            block.SetFloat("_NormalScale", 3);
            target.GetPropertyBlock(block, 0);
            Debug.Log(block.GetFloat("_NormalScale") + ":" + block.HasColor(tint));
            break;
        case 3:
            target.SetPropertyBlock(null, 0);
            target.GetPropertyBlock(block);
            block.SetColor(tint, Color.blue);
            break;
        case 4:
            target.SetPropertyBlock(null);
            target.GetPropertyBlock(block);
            Debug.Log(block.isEmpty + ":" + target.HasPropertyBlock());
            break;
        }
    }
}`,
    },
  ]
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) log.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  try {
    w.step()
    assert.deepEqual(log, [
      'True:False:True:0.5:0.125:16777217',
      '0.5:1',
      'True:False:0',
      '4:-0.75:-0.75:0.5',
    ])
    const actor = w.find('A')!
    const visible = renderEntity(actor)
    assert.equal(visible.mesh!.color, '#ff8000')
    assert.equal(visible.mesh!.opacity, 0.25)
    assert.equal(visible.mesh!.emission, '#0000ff')
    assert.equal(visible.mesh!.emissionIntensity, 3)
    assert.equal(visible.mesh!.roughness, 0.25)
    assert.equal(visible.mesh!.metalness, 0.125)
    assert.equal(visible.mesh!.alphaCut, 0.125)
    assert.equal(visible.mesh!.tile, 2)
    assert.equal(visible.mesh!.tileY, 3)
    assert.deepEqual(visible.mesh!.offsetUV, [-0.25, -2.5])
    assert.equal(actor.mesh!.color, '#00ff00')
    assert.equal(actor.mesh!.metalness, 0.75)
    assert.equal(renderEntity(w.find('B')!).mesh!.color, '#82a7c1')
    assert.equal(renderEntity(w.find('B')!).mesh!.metalness, 0.5)
    assert.equal(base.metalness, 0.5)
    // Um quadro incremental do Worker ou do Player precisa remover também os opcionais.
    const transferred = <T>(value: T): T => JSON.parse(JSON.stringify(value))
    const display = transferred(visible.mesh!)
    function next() {
      w.step()
      const item = renderEntity(actor)
      const surface = transferred(item.materialChanges!)
      applySurfaceDelta(display, surface)
      display.color = item.mesh!.color
      display.opacity = item.mesh!.opacity
      assert.deepEqual(display, transferred(item.mesh))
    }
    next()
    assert.equal(log.at(-1), '2:False')
    assert.equal(display.normalScale, 2)
    assert.equal(display.color, '#00ff00')
    assert.equal(display.emissionIntensity, undefined)
    assert.equal(display.alphaCut, 0.5)
    assert.deepEqual(display.offsetUV, [0.25, -0.25])
    next()
    assert.equal(display.normalScale, undefined)
    assert.equal(display.color, '#ff8000')
    next()
    assert.equal(log.at(-1), 'True:False')
    assert.deepEqual(display, transferred(actor.mesh))
    assert.equal(display.metalness, 0.75)
    assert.equal(display.tile, 4)
    assert.equal(display.tileY, 2)
    assert.equal(display.emissionIntensity, undefined)
  } finally {
    w.dispose()
  }
})

test('Unity · exemplos do guia compilam e executam no projeto', () => {
  const guide = readFileSync('docs/API-Unity-Windows.md', 'utf8')
  const p = project('Exemplos', '3D')
  p.scripts = [...guide.matchAll(/^```csharp\r?\n([\s\S]*?)^```/gm)].map(([, code]) => {
    const declaration = /public class (\w+)/.exec(code)
    const id = declaration?.[1] ?? 'Acabamento'
    if (!declaration)
      code = 'using UnityEngine; public class Acabamento : MonoBehaviour { void Start() {\n' + code + '\n} }'
    return { id, name: id + '.cs', code }
  })
  assert.deepEqual(
    p.scripts.map((s) => s.id),
    ['Disparador', 'Seletor', 'GradeDaSala', 'Acabamento', 'Destaque'],
  )
  const launch = entity('Saída', { position: vec(0, 0, 2), mesh: part('mesh') })
  const model = entity('Tiro', { active: false, mesh: part('mesh') })
  launch.components = p.scripts.map(({ id }) => ({
    id,
    script: id,
    enabled: true,
    values: { saida: launch.id, modelo: model.id },
  }))
  p.scenes[0].entities.push(launch, model)
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line) {
      log.push(line)
    },
  })
  w.input.press('Space')
  w.step()
  assert.ok(log.some((line) => line.endsWith('Grade da sala com 4 de 12 células ocupadas.')))
  assert.equal(w.find('Tiro(Clone)')?.active, true)
  const surface = w.find('Saída')!.mesh!
  assert.ok(Math.abs(surface.metalness - 0.1) < 0.0001)
  assert.ok(Math.abs(surface.roughness - 0.15) < 0.0001)
  assert.ok(Math.abs(surface.emissionIntensity! - 2.8) < 0.0001)
  assert.equal(w.find('Tiro(Clone)')?.mesh?.emission, '#000000')
  w.input.release('Space')
  const current = w.find('Saída')!
  w.input.press('KeyH')
  w.step()
  assert.equal(renderEntity(current).mesh!.color, '#00ffff')
  assert.notEqual(current.mesh!.color, '#00ffff')
  w.input.release('KeyH')
  w.step()
  w.input.press('KeyH')
  w.step()
  w.input.release('KeyH')
  assert.equal(renderEntity(current).mesh!.color, current.mesh!.color)
  for (let i = 0; i < 125; i++) w.step()
  assert.equal(w.find('Tiro(Clone)'), undefined)
  w.dispose()
})
