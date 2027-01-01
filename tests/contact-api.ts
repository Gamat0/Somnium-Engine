// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { readFileSync } from 'node:fs'
import { entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

test('Voo do manual · impulso no sprite, entrada e saída do sensor', () => {
  const code = readFileSync('docs/Corpos-CSharp-Windows.md', 'utf8').split('```csharp')[1].split('```')[0]
  const p = project('Voo', '2D')
  p.scripts = [{ id: 'flight', name: 'Voo.cs', code }]
  const scene = p.scenes[0]
  scene.gravity = 0
  scene.entities.push(
    entity('Asa', {
      position: vec(0, 0, 0),
      mesh: part('mesh', { shape: 'sprite' }),
      collider: part('collider', { type: 'dynamic', mass: 2 }),
      components: [{ id: 'drive', script: 'flight', enabled: true, values: {} }],
    }),
    entity('Zona', { position: vec(0, 0, 0), collider: part('collider', { sensor: true }) }),
  )
  const errors: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log: (s, bad) => {
      if (bad) errors.push(s)
    },
  })
  try {
    w.input.taps.add('Space')
    w.input.held.add('KeyA')
    w.step()
    const hero = w.scene.entities.find((e) => e.name === 'Asa')!
    assert.equal(hero.collider?.velocity[1], 3)
    assert.equal(hero.mesh?.color, '#ffa81f')
    assert.ok(hero.mesh?.spriteFlip)
    for (let i = 0; i < 30; i++) w.step()
    assert.equal(hero.mesh?.color, '#ffffff')
    assert.deepEqual(errors, [])
  } finally {
    w.dispose()
  }
})

function contact(mode: '2D' | '3D', code: string, sensor: boolean) {
  const flat = mode === '2D'
  const p = project('Contatos ' + mode, mode)
  p.scenes[0].gravity = 0
  p.scripts = [
    {
      id: 'test',
      name: 'Contato.cs',
      code: `
using Somnium;
public class Contato : SomniumBehaviour {
    void Check(bool ok, string key) {
        if (ok) return;
        Game.Lose(key);
        throw new System.Exception(key);
    }
    ${code}
}
`,
    },
  ]
  p.scenes[0].entities.push(
    entity('Corpo', {
      position: vec(0, 0, flat ? 7 : 0),
      mesh: part('mesh', { shape: flat ? 'sprite' : 'box' }),
      collider: part('collider', { type: 'dynamic', mass: 2 }),
      components: [{ id: 'body', script: 'test', enabled: true, values: {} }],
    }),
    entity('Alvo', {
      position: vec(0.8, 0, flat ? -5 : 0),
      collider: part('collider', { sensor, shape: 'sphere' }),
    }),
  )
  const errors: string[] = []
  const w = world(validate(p), p.start, {
    log: (s, bad) => {
      if (bad) errors.push(s)
    },
    sound() {},
    stopSound() {},
  })
  try {
    for (let i = 0; i < 8 && w.status === 'playing'; i++) w.step()
    assert.deepEqual(errors, [])
    assert.equal(w.status, 'won', w.result || 'Não completou a sequência de eventos.')
    return w.scene.entities.find((e) => e.name === 'Corpo')!
  } finally {
    w.dispose()
  }
}

test('C# · tipos concretos 2D, impulso por massa e sensor com Enter, Stay, Exit', () => {
  const body = contact(
    '2D',
    `
    int etapa;
    Rigidbody2D rb;
    void Start(){
        rb = GetComponent<Rigidbody2D>();
        var caixa = GetComponent<BoxCollider2D>();
        Check(rb != null && rb == GetComponent<Rigidbody>() && caixa.attachedRigidbody == rb, "tipo");
        Check(GetComponent<BoxCollider>() == null && GetComponent<CircleCollider2D>() == null, "forma");
        Check(GetComponents<Rigidbody2D>().Length == 1 && GetComponents<Collider>().Length == 1 &&
            GetComponents<BoxCollider2D>()[0] == caixa,"identidade");
        caixa.size = new Vector2(1.1f,1.5f);
        caixa.offset = new Vector2(.05f,0);
        Check(caixa.bounds.size.y == 1.5f && caixa.bounds.center.x == .05f && caixa.bounds.size.z == 0,"limites");
        var disco=GameObject.Find("Alvo").GetComponent<CircleCollider2D>();
        disco.radius=.55f;
        Check(Physics2D.OverlapCircleAll(Vector2.zero,1).Length == 2 && disco.radius==.55f, "busca");
        Check(disco.ClosestPoint(new Vector2(2,0)).x > 1.3f,"ponto");
        rb.bodyType=RigidbodyType2D.Kinematic;
        rb.AddForce(Vector2.right,ForceMode2D.Impulse);
        Check(rb.linearVelocity==Vector2.zero,"cinemático");
        rb.bodyType=RigidbodyType2D.Dynamic;
        rb.mass=4;
        rb.gravityScale=.2f;
        rb.constraints=RigidbodyConstraints2D.FreezePositionY;
        rb.AddForce(Vector2.right*8,ForceMode2D.Impulse);
        Check(rb.velocity == new Vector2(2,0) && rb.gravityScale==.2f,"massa");
        rb.AddForce(Vector2.right*240);
        Check(Mathf.Approximately(rb.linearVelocity.x,3),"força");
        rb.MoveRotation(25);
        rb.linearVelocityX=0;
        var sprite=GetComponent<SpriteRenderer>();
        Check(sprite != null && GetComponent<MeshRenderer>() == null && sprite == GetComponent<Renderer>(),"sprite");
        sprite.flipX=true; sprite.flipY=true; sprite.flipY=false;
        sprite.material.color=Color.red;
        Check(sprite.flipX && !sprite.flipY && sprite.color.r==1 && sprite.color.g==0 && transform.localScale.x==1,"cor e inversão");
    }
    void OnTriggerEnter(Collider x){ Game.Lose("entrega duplicada"); }
    void OnTriggerEnter2D(Collider2D x) {
        Check(etapa==0 && x.name=="Alvo" && x is CircleCollider2D && x.isTrigger,"entrada");
        etapa++;
    }
    void OnTriggerStay2D(Collider2D x){
        Check(etapa==1 && x == x.GetComponent<Collider>(),"permanência");
        rb.MovePosition(new Vector2(-4,0));
        etapa++;
    }
    void OnTriggerExit2D(GameObject alvo){
        Check(etapa==2 && alvo.name=="Alvo" && transform.position.z==7,"saída");
        Game.Win();
    }`,
    true,
  )
  assert.equal(Math.fround(body.position[0]), -4)
  assert.deepEqual(body.position.slice(1), [0, 7])
  assert.equal(body.mesh?.spriteFlip, 1)
  assert.equal(body.rotation[2], 25)
  assert.equal(body.collider?.locks, 2)
})

for (const mode of ['2D', '3D'] as const) {
  const flat = mode === '2D',
    suffix = flat ? '2D' : '',
    vecType = 'Vector' + mode[0]
  test('C# · projétil ' + mode + ' cruza gatilho em um passo e sai no seguinte', () => {
    const body = contact(
      mode,
      `
    int etapa;
    void Start() {
        var rb = GetComponent<Rigidbody${suffix}>();
        var box = GetComponent<BoxCollider${suffix}>();
        Check(rb.collisionDetectionMode == CollisionDetectionMode${suffix}.Discrete, "inicial");
        ${suffix === '' ? 'rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; Check(rb.collisionDetectionMode == CollisionDetectionMode.ContinuousSpeculative, "especulativa");' : ''}
        rb.collisionDetectionMode = CollisionDetectionMode${suffix}.Continuous;
        box.friction = .25f;
        box.bounciness = .7f;
        box.frictionCombine = PhysicsMaterialCombine.Multiply;
        box.bounceCombine = PhysicsMaterialCombine.Average;
        Check(box.friction == .25f && box.bounciness == .7f &&
            box.frictionCombine == PhysicsMaterialCombine.Multiply &&
            box.bounceCombine == PhysicsMaterialCombine.Average &&
            rb.collisionDetectionMode == CollisionDetectionMode${suffix}.Continuous, "material");
        box.size = ${vecType}.one * .02f;
        rb.velocity = ${vecType}.right * 1200;
    }
    void OnTriggerEnter${suffix}(Collider${suffix} other) {
        Check(etapa == 0 && other.name == "Alvo" && transform.position.x > 19, "passagem");
        etapa = 1;
    }
    void OnTriggerStay${suffix}() { Game.Lose("permanência indevida"); }
    void OnTriggerExit${suffix}() { Check(etapa == 1, "saída"); Game.Win(); }`,
      true,
    )
    assert.equal(body.collider?.continuous, true)
    assert.equal(body.collider?.velocity[0], 1200)
  })
  test(
    'C# · contato sólido ' + mode + ', velocidade antes da resolução, mudança de sensor em contato',
    () => {
      contact(
        mode,
        `
    int etapa;
    Rigidbody${suffix} corpo;
    void Start(){
        corpo=GetComponent<Rigidbody${suffix}>();
        corpo.useGravity=false;
        corpo.drag=0;
        ${
          flat
            ? 'corpo.AddForce(Vector2.right*4, ForceMode2D.Impulse);'
            : `
        var mesh=GetComponent<MeshRenderer>();
        Check(mesh.material==mesh.material && GetComponent<SpriteRenderer>()==null,"material");
        var alvo=GameObject.Find("Alvo").GetComponent<SphereCollider>();
        alvo.center=Vector3.zero; alvo.radius=.5f;
        Check(GetComponent<BoxCollider>().size==Vector3.one && alvo.bounds.size==Vector3.one,"formas");
        corpo.AddForce(Vector3.right*4, ForceMode.Impulse);
        corpo.AddForce(0,60,0,ForceMode.Acceleration);
        corpo.AddRelativeForce(Vector3.down,ForceMode.VelocityChange);
        corpo.constraints=RigidbodyConstraints.FreezePositionZ;
        Check(Mathf.Abs(corpo.velocity.y)<.0001f && corpo.constraints==RigidbodyConstraints.FreezePositionZ,"eixos");`
        }
    }
    void OnCollisionEnter${suffix}(Collision${suffix} hit){
        Check(etapa==0 && hit.collider.name=="Alvo" && hit.relativeVelocity.x==2,"entrada sólida");
        ${flat ? 'Check(hit.otherCollider == GetComponent<BoxCollider2D>() && hit.otherRigidbody==corpo,"par");' : ''}
        etapa++;
        corpo.position=${vecType}.zero;
        corpo.velocity=${vecType}.zero;
    }
    void OnCollisionStay${suffix}(){
        Check(etapa==1,"permanência sólida");
        GetComponent<Collider${suffix}>().isTrigger=true;
        corpo.MovePosition(${vecType}.zero);
        etapa++;
    }
    void OnCollisionExit${suffix}(GameObject outro){
        Check(etapa==2 && outro.name=="Alvo","saída sólida");
        etapa++;
    }
    void OnTriggerEnter(Collider outro) {
        Check(etapa==3 && !outro.isTrigger && GetComponent<Collider>().isTrigger,"sensor");
        etapa++;
    }
    void OnTriggerStay() {
        Check(etapa==4,"permanência genérica");
        etapa++;
        corpo.MovePosition(${vecType}.left*3);
    }
    void OnTriggerExit(){ Check(etapa==5,"saída do sensor"); Game.Win(); }`,
        false,
      )
    },
  )
}

test('Vagalumes · duas arrancadas, oito luzes coletadas e final do script 2D convertido', () => {
  const p = validate(JSON.parse(readFileSync('art/observatory.json', 'utf8')))
  const scene = p.scenes.find((s) => s.name === 'Vagalumes')!
  const w = world(p, scene.id)
  const fly = (steps: number, dir: string, flap = false) => {
    w.input.held.clear()
    if (dir) w.input.held.add(dir)
    if (flap) w.input.taps.add('Space')
    for (let i = 0; i < steps; i++) w.step()
  }
  try {
    const star = w.scene.entities.find((e) => e.name === 'Estrela 5')!
    const collected = () => w.scene.entities.filter((e) => e.collider?.sensor && !e.active).length
    fly(19, '')
    fly(89, 'ArrowLeft')
    assert.equal(collected(), 4)
    assert.equal(star.mesh?.spriteFlip, 1)
    fly(45, '', true)
    fly(175, 'ArrowRight', true)
    assert.equal(collected(), 8)
    assert.deepEqual(star.position, [0, 0, 0])
    assert.deepEqual(star.scale, [3, 3, 1])
    assert.equal(star.collider?.gravity, 0)
    assert.equal(star.mesh?.spriteFlip, 0)
  } finally {
    w.dispose()
  }
})
