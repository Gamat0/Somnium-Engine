// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { addHinge } from '../engine/hinge-api'
import { entity, part, project, validate, vec, type Entity, type Mode } from '../engine/model'
import { world } from './managed'

function run(mode: Mode, owner: Entity, code: string, other?: Entity) {
  const p = project('Dobradiça C#', mode)
  p.scenes[0].gravity = 0
  owner.components = [{ id: 'ensaio', script: 'prova', enabled: true, values: {} }]
  p.scenes[0].entities.push(owner)
  if (other) p.scenes[0].entities.push(other)
  p.scripts = [
    {
      id: 'prova',
      name: 'Prova.cs',
      code: `using UnityEngine;
public class Prova : MonoBehaviour {
    int step;
    void Check(bool pass, string label) {
        if (!pass) { Game.Lose(label); throw new System.Exception(label); }
    }
    void Near(float a, float b, string label) {
        Check(Mathf.Abs(a-b) < .002f, label + " " + a + " esperado " + b);
    }
    ${code}
}`,
    },
  ]
  const messages: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(msg, error) {
      if (error) messages.push(msg)
    },
  })
  try {
    for (let i = 0; i < 90 && w.status === 'playing'; ++i) w.step()
    assert.equal(w.status, 'won', messages.join('\n') || w.result || 'O ensaio não terminou')
  } finally {
    w.dispose()
  }
}

test('C# · dobradiça 2D, torque do motor e batentes nos dois sentidos sem travar a translação', () => {
  // Com Izz=1, o primeiro impulso alcança
  // 120°/s. Na retenção, o batente contrabalança 300 N·m do motor.
  const owner = entity('Braço', {
    rotation: vec(0, 0, 30),
    collider: part('collider', {
      type: 'dynamic',
      velocity: vec(3),
      angularDamping: 0,
      inertiaTensor: vec(1, 1, 1),
    }),
  })
  run(
    '2D',
    owner,
    `
    HingeJoint2D h;
    void Start() {
        Check(GetComponent<HingeJoint2D>() == null, "não existe antes de adicionar");
        h = gameObject.AddComponent<HingeJoint2D>();
        Check(GetComponent<Joint2D>() == h && GetComponent<AnchoredJoint2D>() == h &&
              GetComponents<HingeJoint2D>().Length == 1 && GetComponent<HingeJoint>() == null, "tipo da junta");
        Check(h.attachedRigidbody == GetComponent<Rigidbody2D>() && h.connectedBody == null, "donos");
        Near(h.referenceAngle, -30, "referência 2D");
        Check(h.useConnectedAnchor && !h.useMotor && !h.useLimits, "padrões");
        h.useConnectedAnchor = false;
        h.anchor = new Vector2(-1, 0);
        h.limits = new JointAngleLimits2D { min = -18, max = 30 };
        h.motor = new JointMotor2D { motorSpeed = 120, maxMotorTorque = 300 };
        Check(h.useLimits && h.useMotor && !h.useConnectedAnchor, "ativação 2D");
        bool rejected = false;
        try { h.GetMotorTorque(0); } catch (System.ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "intervalo inválido");
    }
    void LateUpdate() {
        ++step;
        float dt = Time.fixedDeltaTime;
        Near(transform.position.x, step * dt * 3, "liberdade linear");
        if (step == 1) {
            Near(h.jointSpeed, 120, "velocidade 2D");
            Near(h.attachedRigidbody.angularVelocity, -120, "velocidade do dono");
            Near(h.GetMotorTorque(dt), 120 * Mathf.Deg2Rad / dt, "torque inicial");
        }
        if (step == 19) {
            Near(h.jointAngle, 30, "limite superior");
            Near(h.GetMotorTorque(dt), 300, "torque superior");
            Near(h.GetMotorTorque(dt/2), 600, "meio intervalo");
            Check(h.limitState == JointLimitState2D.UpperLimit, "batente superior");
            h.motor = new JointMotor2D { motorSpeed = -120, maxMotorTorque = 300 };
        }
        if (step == 49) {
            Near(h.jointAngle, -18, "limite inferior");
            Near(h.jointSpeed, 0, "repouso");
            Near(h.GetMotorTorque(dt), -300, "torque inferior");
            Check(h.limitState == JointLimitState2D.LowerLimit, "batente inferior");
            h.useMotor = false;
            h.useLimits = false;
        }
        if (step == 50) {
            Near(h.GetMotorTorque(dt), 0, "motor desligado");
            Check(h.limitState == JointLimitState2D.Inactive, "batentes desligados");
            Game.Win();
        }
    }`,
  )
  assert.equal(owner.collider?.joint, undefined)
})

test('C# · dobradiça 3D serializada, alvo escalado e rotação em torno do pivô', () => {
  const owner = entity('Porta', {
    position: vec(1, 2.5),
    rotation: vec(0, 0, 90),
    scale: vec(2, 1, 1),
    collider: part('collider', {
      type: 'dynamic',
      angularDamping: 0,
      joint: {
        kind: 'hinge',
        target: '',
        anchor: vec(1, 2.5),
        distance: 0,
        stiffness: 0,
        damper: 0,
        connected: false,
      },
    }),
  })
  const target = entity('Eixo', {
    position: vec(-1, 0.5),
    rotation: vec(0, 0, 90),
    scale: vec(3, -2, 1),
    collider: part('collider', { offset: vec(0.1) }),
  })
  run(
    '3D',
    owner,
    `
    HingeJoint h;
    void Start() {
        h = GetComponent<HingeJoint>();
        Check(h != null && h == GetComponent<Joint>() && GetComponents<Joint>().Length == 1 &&
              GetComponent<HingeJoint2D>() == null, "identidade 3D");
        h.anchor = Vector3.left;
        h.autoConfigureConnectedAnchor = true;
        Near(h.connectedAnchor.x, 1, "âncora mundial X");
        Near(h.connectedAnchor.y, .5f, "âncora mundial Y");
        var b = GameObject.Find("Eixo").GetComponent<Rigidbody>();
        h.connectedBody = b;
        Check(h.connectedBody == b, "referência");
        Near(h.connectedAnchor.x, 0, "âncora local X");
        Near(h.connectedAnchor.y, 1, "âncora local Y");
        h.axis = new Vector3(0, 0, 2);
        Near(h.axis.z, 1, "eixo normalizado");
        h.limits = new JointLimits { min = -15, max = 25 };
        h.motor = new JointMotor { targetVelocity = 90, force = 300, freeSpin = true };
        Check(!h.useLimits && !h.useMotor && h.motor.freeSpin, "ativação explícita 3D");
        h.useLimits = h.useMotor = true;
        int rejected = 0;
        try { h.limits = new JointLimits { min = 30, max = 20 }; } catch (System.ArgumentException) { ++rejected; }
        try { h.motor = new JointMotor { force = -1 }; } catch (System.ArgumentException) { ++rejected; }
        try { h.axis = Vector3.zero; } catch (System.ArgumentException) { ++rejected; }
        try { h.connectedBody = GetComponent<Rigidbody>(); } catch (System.ArgumentException) { ++rejected; }
        Check(rejected == 4 && h.limits.max == 25 && h.motor.force == 300 && h.connectedBody == b, "escrita atômica");
    }
    void LateUpdate() {
        if (++step < 45) return;
        Near(h.angle, 25, "ângulo relativo");
        Near(h.velocity, 0, "velocidade relativa");
        Near(Vector3.Distance(transform.TransformPoint(h.anchor), h.connectedBody.transform.TransformPoint(h.connectedAnchor)), 0, "alinhamento");
        h.connectedBody = null;
        h.connectedAnchor = Vector3.zero;
        Check(!h.autoConfigureConnectedAnchor && h.connectedBody == null, "âncora manual");
        Game.Win();
    }`,
    target,
  )
  assert.equal(owner.collider!.joint!.target, '')
})

test('Dobradiça · criação automática e recusa sem alterar dono, junta ou dimensão incompatíveis', () => {
  const owner = entity('Novo')
  assert.equal(addHinge(owner, 'HingeJoint2D', '3D'), false)
  assert.equal(owner.collider?.joint, undefined)
  assert.equal(addHinge(owner, 'HingeJoint', '3D'), true)
  assert.equal(owner.collider?.type, 'dynamic')
  const first = owner.collider?.joint
  assert.equal(addHinge(owner, 'HingeJoint', '3D'), false)
  assert.equal(owner.collider?.joint, first)
  const mesh = entity('Malha', {
    collider: part('collider', {
      triangleMesh: { vertices: [vec(), vec(1), vec(0, 1)], indices: [0, 1, 2] },
    }),
  })
  assert.equal(addHinge(mesh, 'HingeJoint', '3D'), false)
  assert.equal(mesh.collider?.type, 'static')
})

test('C# · AddComponent em objeto sem corpo, duplicação recusada e motor desligado por padrão em 3D', () => {
  run(
    '3D',
    entity('Novo'),
    `
    HingeJoint h;
    void Start() {
        bool wrong = false, duplicate = false;
        try { gameObject.AddComponent<HingeJoint2D>(); } catch (System.NotSupportedException) { wrong = true; }
        Check(wrong && GetComponent<Rigidbody>() == null, "dimensão incompatível");
        h = gameObject.AddComponent<HingeJoint>();
        var rb = GetComponent<Rigidbody>();
        Check(rb != null && !rb.isKinematic, "corpo automático");
        rb.useGravity = false;
        rb.angularDamping = 0;
        rb.inertiaTensor = Vector3.one;
        h.axis = Vector3.up;
        h.motor = new JointMotor { targetVelocity = 60, force = 60 };
        try { gameObject.AddComponent<HingeJoint>(); } catch (System.NotSupportedException) { duplicate = true; }
        Check(duplicate && GetComponent<HingeJoint>() == h && !h.useMotor, "junta única");
    }
    void LateUpdate() {
        if (++step == 3) {
            Near(h.angle, 0, "motor inicialmente desligado");
            h.useMotor = true;
        }
        if (step == 10) {
            Near(h.velocity, 60, "motor ativado");
            Near(GetComponent<Rigidbody>().angularVelocity.y, Mathf.Deg2Rad * 60, "eixo Y");
            Game.Win();
        }
    }`,
  )
})
