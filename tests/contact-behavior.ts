// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { entity, part, project, validate, vec } from '../engine/model'
import { world } from './managed'

function sample(flat: boolean, code: string, sensor = false, reverse = false) {
  const p = project('Contatos', flat ? '2D' : '3D')
  const scene = p.scenes[0]
  scene.gravity = 0
  p.scripts = [{ id: 'sample', name: 'ContactRecorder.cs', code }]
  const components = (id: string) => [{ id, script: 'sample', enabled: true, values: {} }]
  const moving = entity('moving', {
    position: vec(-1.01, 0, 0),
    components: components('a'),
    collider: part('collider', {
      type: 'dynamic',
      mass: 2,
      shape: 'sphere',
      // Bloqueia o giro de modo que todo o impulso tangencial altere a translação.
      rotationLocks: flat ? 4 : 7,
      velocity: vec(3, 1, 0),
      friction: 0.5,
    }),
  })
  const wall = entity('wall', {
    position: vec(),
    components: components('b'),
    collider: part('collider', { size: vec(1, 6, 6), layer: 4, sensor, friction: 0.5 }),
  })
  scene.entities.push(...(reverse ? [wall, moving] : [moving, wall]))
  const errors: string[] = []
  const values: Record<string, number> = {}
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(message, bad) {
      if (bad) errors.push(message)
      const pair = /RESULT (\S+) (\S+)/.exec(message)
      if (pair) values[pair[1]] = Number(pair[2])
    },
  })
  try {
    for (let i = 0; i < 3; i++) w.step()
    w.find('moving')!.collider!.velocity = vec(-4, 0, 0)
    for (let i = 0; i < 4; i++) w.step()
    assert.deepEqual(errors, [])
    return values
  } finally {
    w.dispose()
  }
}

test('C# · desativar a detecção mantém movimento e desativar eventos mantém a resposta física', () => {
  const probe = (sensor: boolean, detect: boolean) =>
    sample(
      false,
      `
using UnityEngine;
public class ContactRecorder : MonoBehaviour {
    Rigidbody rb;
    void Start(){
        if(name!="moving") return;
        rb=GetComponent<Rigidbody>();
        rb.detectCollisions=${detect};
        Physics.invokeCollisionCallbacks = false;
        Physics.generateOnTriggerStayEvents = false;
    }
    void OnTriggerEnter(Collider other) { Debug.Log("RESULT enter 1"); }
    void OnTriggerStay(Collider other) { Debug.Log("RESULT stay 1"); }
    void OnTriggerExit(Collider other) { Debug.Log("RESULT exit 1"); }
    void OnCollisionEnter(Collision hit) { Debug.Log("RESULT solid 1"); }
    void LateUpdate(){
        if(rb!=null && Time.frameCount==2) Debug.Log("RESULT speed "+rb.linearVelocity.x);
    }
}`,
      sensor,
    )
  const solid = probe(false, true)
  assert.deepEqual(Object.keys(solid), ['speed'])
  assert.ok(Math.abs(solid.speed - 0.096) < 0.0002)
  assert.deepEqual(probe(true, true), { enter: 1, speed: 3, exit: 1 })
  assert.deepEqual(probe(false, false), { speed: 3 })
  assert.deepEqual(probe(true, false), { speed: 3 })
})

test('C# · coleções de contatos, filtros, cópias, sinais e estado de saída', () => {
  for (const flat of [true, false]) {
    const suffix = flat ? '2D' : ''
    const results = sample(
      flat,
      `
using System;
using System.Collections.Generic;
using UnityEngine;
public class ContactRecorder : MonoBehaviour {
    Collision${suffix} saved;
    void Check(bool ok,string key) { if (!ok) throw new Exception(key); }
    void OnCollisionEnter${suffix}(Collision${suffix} hit) {
        if (name!="moving") return;
        saved=hit;
        var shape=GetComponent<Collider${suffix}>();
        var body=GetComponent<Rigidbody${suffix}>();
        var first=hit.GetContact(0);
        var copy=hit.contacts;
        copy[0]=default;
        var points=new List<ContactPoint${suffix}> {default,default};
        var buffer = new ContactPoint${suffix}[2];
        buffer[1]=first;
        Check(hit.contacts[0].normal.x==-1 && hit.GetContact(0).normal.x==-1,"cópia");
        Check(hit.GetContacts(points)==1 && points.Count==1 && points[0].normal.x==-1,"lista");
        Check(hit.GetContacts(buffer)==1 && buffer[1].normal.x==-1 && hit.GetContacts(new ContactPoint${suffix}[0])==0,"cauda");
        bool failed=false;
        try { hit.GetContact(1); } catch(ArgumentOutOfRangeException) { failed=true; }
        Check(failed,"índice");
        ${
          flat
            ? `
        Check(first.enabled && first.collider==hit.collider && first.otherCollider==shape,"referências");
        Check(first.otherRigidbody==body && first.normalImpulse==6 && first.friction==.5f,"impulso 2D");
        Check(body.IsTouching(hit.collider) && shape.IsTouchingLayers(4) && !shape.IsTouchingLayers(1),"camadas");
        var filter=ContactFilter2D.noFilter;
        filter.SetNormalAngle(179,181);
        filter.SetDepth(-1,1);
        filter.SetLayerMask(4);
        var shapes=new List<Collider2D> {shape,shape};
        Check(body.GetContacts(filter,shapes)==1 && shapes.Count==1 && shapes[0]==hit.collider,"colisores");
        Check(Physics2D.GetContacts(shape,hit.collider,filter,points)==1 && points[0].collider==hit.collider,"par");
        Check(Physics2D.IsTouching(shape,hit.collider,filter) && body.IsTouching(filter),"toque");
        filter.SetNormalAngle(-1,1);
        Check(shape.GetContacts(filter,points)==0 && points.Count==0 && !shape.IsTouching(filter),"normal");
        filter.ClearNormalAngle();
        filter.SetDepth(1,2);
        Check(!body.IsTouching(filter) && Physics2D.GetContacts(shape,filter,buffer)==0,"Z");
        `
            : `
        Check(hit.thisGameObject==gameObject && hit.thisCollider==shape && hit.thisRigidbody==body,"origem");
        Check(first.thisCollider==shape && first.otherCollider==hit.collider,"destino");
        Check(Mathf.Abs(hit.impulse.x+5.04f)<.0002f && hit.impulse.y==0 && first.impulse.x==hit.impulse.x,"impulso 3D");
        `
        }
        Debug.Log("RESULT enter 1");
    }
    void OnCollisionExit${suffix}(Collision${suffix} hit) {
        if(name!="moving")return;
        Check(hit.contactCount==0 && saved.contactCount==1 && saved.GetContact(0).normal.x==-1,"fotografia");
        ${flat ? 'Check(!hit.otherCollider.IsTouching(hit.collider),"fim");' : ''}
        Debug.Log("RESULT exit 1");
    }
}`,
    )
    assert.deepEqual(results, { enter: 1, exit: 1 })
  }
})

test('Física · repouso, gravidade e limiar de quique por mundo, sem alterar o projeto', () => {
  for (const mode of ['2D', '3D'] as const) {
    const p = project('Repouso', mode)
    const scene = p.scenes[0]
    scene.gravity = -9
    scene.entities.push(
      entity('bola', {
        position: vec(-1.01, 0, 0),
        collider: part('collider', {
          shape: 'sphere',
          mass: 2,
          type: 'dynamic',
          gravity: 1,
          bounce: 1,
          velocity: vec(1, 0, 0),
        }),
      }),
      entity('parede', { position: vec(), collider: part('collider', { size: vec(1, 5, 5) }) }),
    )
    const a = world(validate(p)),
      b = world(validate(p))
    const d = mode === '2D' ? '2' : '3'
    try {
      const x = a.find('bola')!,
        id = x.id
      const call = (op: string) => a.managedCall(op, id, '', 0, 0, 0)
      assert.equal(a.managedCall('gravity', '', d, 0, 0, 0), '0,-9,0')
      a.managedCall('setGravity', '', d, 0, 0, 0)
      a.managedCall('setBounceThreshold', '', d, 1.1, 0, 0)
      b.managedCall('setBounceThreshold', '', d, 1, 0, 0)
      a.step()
      b.step()
      assert.equal(x.collider!.velocity[0], 0)
      assert.equal(b.find('bola')!.collider!.velocity[0], -1)
      assert.ok(b.find('bola')!.collider!.velocity[1] < 0)
      x.position = vec(-4, 0, 0)
      a.managedCall('setGravity', '', d, 10, -2, 12)
      call('bodySleep')
      for (let i = 0; i < 30; i++) a.step()
      assert.equal(call('bodySleeping'), '1')
      assert.deepEqual(x.position, [-4, 0, 0])
      x.collider!.offset = vec(0.1, 0.2, 0.3)
      call('bodySleep')
      for (let i = 0; i < 8; i++) a.step()
      assert.equal(call('bodySleeping'), '1', 'o centro deslocado não deve acordar um corpo imóvel')
      assert.deepEqual(x.collider!.velocity, [0, 0, 0])
      x.collider!.velocity[0] = 2
      a.step()
      assert.equal(call('bodySleeping'), '0')
      assert.ok(x.collider!.velocity[0] > 2)
      assert.equal(x.collider!.velocity[2] !== 0, mode === '3D')
      assert.equal(scene.gravity, -9)
      assert.equal(scene.entities.at(-2)!.collider!.velocity[0], 1)
    } finally {
      a.dispose()
      b.dispose()
    }
  }
})

test('C# · contato de alta velocidade no terreno e na parede fina por CCD', () => {
  for (const terrain of [true, false]) {
    const p = project('Contato contínuo', '3D')
    const scene = p.scenes[0]
    scene.gravity = 0
    scene.entities.push(
      terrain
        ? entity('Alvo', {
            scale: vec(8, 1, 8),
            mesh: part('mesh', { shape: 'terrain' }),
            terrain: part('terrain', { detail: 2, heights: Array(9).fill(0), solid: true }),
          })
        : entity('Alvo', { collider: part('collider', { size: vec(8, 0.01, 8) }) }),
      entity('Corpo', {
        position: vec(1, 4, 1),
        components: [{ id: 'probe', script: 'ccd', enabled: true, values: {} }],
        collider: part('collider', {
          type: 'dynamic',
          gravity: 0,
          shape: 'sphere',
          mass: 2,
          continuous: true,
          velocity: vec(0, -1200, 0),
          bounce: 1,
        }),
      }),
    )
    p.scripts = [
      {
        id: 'ccd',
        name: 'Sonda.cs',
        code: `
using Somnium;
public class Sonda : SomniumBehaviour {
    void FixedUpdate() { Physics.bounceThreshold=1300; }
    void OnCollisionEnter(Collision hit) {
        var p = hit.GetContact(0);
        if(hit.contactCount!=1 || hit.gameObject.name!="Alvo" || p.normal.y<.999f ||
           Mathf.Abs(p.point.y)>.01f || Mathf.Abs(hit.impulse.y-2400)>.1f ||
           hit.relativeVelocity.y!=-1200 || p.otherCollider!=hit.collider) Game.Lose("contato");
        else Game.Win();
    }
}`,
      },
    ]
    const w = world(validate(p))
    try {
      w.step()
      assert.equal(w.status, 'won', (terrain ? 'terreno' : 'parede') + ' ' + w.result)
      assert.equal(w.find('Corpo')!.collider!.velocity[1], 0)
    } finally {
      w.dispose()
    }
  }
})
