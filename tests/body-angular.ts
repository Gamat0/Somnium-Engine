// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, part, project, validate, vec } from '../engine/model'
import type { Entity, Project } from '../engine/model'
import type { World } from '../engine/world'

export function testBodyAngular(world: (p: Project) => World) {
  function run(
    mode: '2D' | '3D',
    code: string,
    props: Partial<Entity> = {},
    unity = true,
    steps = 1,
    movement: 'default' | 'legacy' = 'default',
  ) {
    const p = project('Rotação ' + mode, mode)
    if (movement === 'legacy') delete p.scenes[0].maxTranslationSpeed2D
    p.scenes[0].gravity = 0
    p.scenes[0].entities.push(
      entity('Rotor', {
        collider: part('collider', { type: 'dynamic' }),
        components: [{ id: 'rotor', script: 'spin', enabled: true, values: {} }],
        ...props,
      }),
    )
    p.scripts = [
      {
        id: 'spin',
        name: 'Giro.cs',
        code: `
using ${unity ? 'UnityEngine' : 'Somnium'};
public class Giro : ${unity ? 'MonoBehaviour' : 'SomniumBehaviour'} {
    Rigidbody${mode === '2D' ? '2D' : ''} rb;
    void Awake() { rb = GetComponent<Rigidbody${mode === '2D' ? '2D' : ''}>(); }
    void Check(bool ok, string context) {
        if (ok) return;
        Game.Lose(context);
        throw new System.Exception(context);
    }
    void Near(Vector3 value, Vector3 expected, string context) {
        Check(Vector3.Distance(value, expected) < .001f, context + " " + value + " esperado " + expected);
    }
    void Near(float value, float expected, string context) {
        Check(Mathf.Abs(value - expected) < .001f, context + " " + value + " esperado " + expected);
    }
    ${code}
}`,
      },
    ]
    const w = world(validate(p))
    try {
      for (let i = 0; i < steps && w.status === 'playing'; ++i) w.step()
      assert.equal(w.status, 'won', w.result || 'O ensaio de rotação não terminou.')
    } finally {
      w.dispose()
    }
  }

  test('Unity C# · quatro modos de torque 3D e leitura com durações diferentes', () => {
    run(
      '3D',
      `
    void Start() {
        Near(rb.inertiaTensor, Vector3.one / 6, "inércia do cubo");
        Near(rb.angularDamping, .05f, "amortecimento padrão");
        Near(rb.maxAngularVelocity, 50, "limite padrão");
        rb.angularDrag = 0;
        rb.maxAngularVelocity = 100;
        rb.mass = 2;
        rb.inertiaTensor = new Vector3(2, 3, 4);
        rb.AddTorque(new Vector3(2, 3, 4));
        rb.AddTorque(2, 3, 4, ForceMode.Acceleration);
        rb.AddTorque(torque: new Vector3(2, 3, 4), mode: ForceMode.Impulse);
        rb.AddTorque(2, 3, 4, ForceMode.VelocityChange);
        Near(rb.angularVelocity, Vector3.zero, "acúmulo até o passo");
        Near(rb.GetAccumulatedTorque(), new Vector3(366, 732, 1220), "torque total");
        Near(rb.GetAccumulatedTorque(step: 2 * Time.fixedDeltaTime), new Vector3(186, 372, 620), "passo duplo");
    }
    void LateUpdate() {
        var omega = new Vector3(3, 4, 5) * (1 + Time.fixedDeltaTime);
        Near(rb.angularVelocity, omega, "velocidade em rad/s");
        Near(rb.linearVelocity, Vector3.zero, "sem translação");
        Near(rb.GetAccumulatedTorque(), Vector3.zero, "acumulador consumido");
        var expected = Quaternion.AngleAxis(omega.magnitude * Mathf.Rad2Deg * Time.fixedDeltaTime, omega);
        Near(rb.rotation * Vector3.up, expected * Vector3.up, "integração da orientação");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · força fora do centro soma movimento linear e angular sem contar a massa duas vezes', () => {
    run(
      '3D',
      `
    void Start() {
        rb.position = new Vector3(-3, 8, 4);
        rb.mass = 2;
        rb.inertiaTensor = new Vector3(2, 3, 4);
        rb.angularDamping = 0;
        var pivot = rb.worldCenterOfMass;
        Near(pivot, rb.position, "centro");
        var p = pivot + Vector3.right;
        rb.AddForceAtPosition(force: Vector3.up * 2, position: p);
        rb.AddForceAtPosition(Vector3.up * 2, p, ForceMode.Acceleration);
        rb.AddForceAtPosition(Vector3.up * 2, p, ForceMode.Impulse);
        rb.AddForceAtPosition(Vector3.up * 2, p, ForceMode.VelocityChange);
        rb.AddForceAtPosition(Vector3.right * 2, pivot, ForceMode.Impulse);
        Near(rb.GetAccumulatedTorque(), new Vector3(0, 0, 610), "braço de alavanca");
    }
    void LateUpdate() {
        Near(rb.linearVelocity, new Vector3(1, 3.05f, 0), "translação");
        Near(rb.angularVelocity, new Vector3(0, 0, 2.5416667f), "rotação");
        Game.Win();
    }`,
    )
  })

  test('Somnium C# · tensor girado, torque local e velocidade de um ponto com centro deslocado', () => {
    run(
      '3D',
      `
    void Start() {
        rb.angularDamping = 0;
        rb.rotation = Quaternion.Euler(0, 0, 90);
        Near(rb.worldCenterOfMass - rb.position, new Vector3(0, 2, 0), "centro girado");
        rb.angularVelocity = new Vector3(0, 0, 2);
        rb.linearVelocity = Vector3.up;
        Near(rb.GetRelativePointVelocity(Vector3.right), new Vector3(2, 1, 0), "ponto local sem escala");
        Near(rb.GetPointVelocity(rb.worldCenterOfMass + Vector3.right), new Vector3(0, 3, 0), "ponto global");
        Near(rb.GetPointVelocity(rb.worldCenterOfMass), rb.linearVelocity, "velocidade no centro");
        rb.angularVelocity = Vector3.zero;
        rb.linearVelocity = Vector3.zero;
        rb.inertiaTensor = Vector3.one;
        rb.inertiaTensorRotation = Quaternion.Euler(0, 60, 0);
        rb.ResetInertiaTensor();
        Near(rb.inertiaTensor, new Vector3(25, 20, 13) / 12, "inércia geométrica");
        Near(rb.inertiaTensorRotation * Vector3.right, Vector3.right, "eixos restaurados");
        rb.inertiaTensor = new Vector3(2, 3, 4);
        rb.inertiaTensorRotation = Quaternion.Euler(0, 0, 90);
        Near(rb.inertiaTensorRotation * Vector3.right, Vector3.up, "tensor local");
        rb.AddRelativeTorque(Vector3.right * 3, ForceMode.Impulse);
        rb.AddRelativeTorque(0, -2, 0, ForceMode.Impulse);
        Near(rb.GetAccumulatedTorque(), new Vector3(120, 180, 0), "torque no mundo");
    }
    void LateUpdate() {
        Near(rb.angularVelocity, new Vector3(1, 1, 0), "eixos principais");
        Near(rb.worldCenterOfMass, new Vector3(7, 10, 9), "pivô 3D");
        Check(Vector3.Distance(rb.position, new Vector3(7, 8, 9)) > .01f, "origem em torno do pivô");
        Game.Win();
    }`,
      {
        position: vec(7, 8, 9),
        scale: vec(2, 3, 4),
        collider: part('collider', { type: 'dynamic', offset: vec(1, 0, 0) }),
      },
      false,
    )
  })

  test('Unity C# · centro de massa e inércia 3D podem ser fixados e restaurados separadamente', () => {
    run(
      '3D',
      `
    void Start() {
        Check(rb.automaticCenterOfMass && rb.automaticInertiaTensor, "valores automáticos iniciais");
        var center = new Vector3(2, -3, 0);
        var tensor = new Vector3(25, 20, 13) / 12;
        Near(rb.centerOfMass, center, "centro local com escala");
        Near(rb.inertiaTensor, tensor, "tensor inicial");
        rb.automaticCenterOfMass = false;
        rb.automaticInertiaTensor = false;
        transform.localScale = new Vector3(4, 3, 2);
        Near(rb.centerOfMass, center, "centro preservado após redimensionar");
        Near(rb.inertiaTensor, tensor, "tensor preservado após redimensionar");
        rb.automaticCenterOfMass = true;
        var resized = new Vector3(4, -3, 0);
        Near(rb.centerOfMass, resized, "centro recalculado");
        Check(rb.automaticCenterOfMass && !rb.automaticInertiaTensor, "tensor segue manual");
        Near(rb.inertiaTensor, tensor, "tensor independente");
        rb.automaticInertiaTensor = true;
        Near(rb.inertiaTensor, new Vector3(13, 20, 25) / 12, "tensor recalculado");
        rb.centerOfMass = Vector3.up;
        Check(!rb.automaticCenterOfMass && rb.automaticInertiaTensor, "centro manual");
        rb.inertiaTensor = Vector3.one;
        Check(!rb.automaticInertiaTensor, "tensor manual");
        rb.ResetCenterOfMass();
        Near(rb.centerOfMass, resized, "restauração do centro");
        Near(rb.inertiaTensor, Vector3.one, "preserva tensor manual");
        rb.ResetInertiaTensor();
        Check(rb.automaticCenterOfMass && rb.automaticInertiaTensor, "restaura os dois modos");
        Game.Win();
    }`,
      {
        scale: vec(2, 3, 4),
        collider: part('collider', { type: 'dynamic', offset: vec(1, -1, 0) }),
      },
    )
  })

  test('Unity C# · tensor de inércia acompanha a mudança de eixo de um cubo 3D', () => {
    run(
      '3D',
      `
    void Start() {
        rb.centerOfMass = Vector3.right;
        Near(rb.inertiaTensor, new Vector3(1, 7, 7) / 6, "eixos paralelos");
        rb.ResetCenterOfMass();
        Near(rb.inertiaTensor, Vector3.one / 6, "tensor no centro geométrico");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · centro de massa 3D manual orienta o pivô sem reaplicar a escala', () => {
    run(
      '3D',
      `
    void Start() {
        rb.rotation = Quaternion.Euler(0, 0, 90);
        rb.centerOfMass = new Vector3(1, -2, 3);
        Near(rb.worldCenterOfMass, new Vector3(9, 9, 12), "centro mundial");
        rb.angularDamping = 0;
        rb.angularVelocity = new Vector3(0, 0, 3);
        Near(rb.GetPointVelocity(rb.position), new Vector3(3, -6, 0), "velocidade da origem");
    }
    void LateUpdate() {
        Near(rb.centerOfMass, new Vector3(1, -2, 3), "deslocamento local constante");
        Near(rb.worldCenterOfMass, new Vector3(9, 9, 12), "pivô manual estável");
        Near(rb.linearVelocity, Vector3.zero, "centro em repouso");
        Check(rb.position.x > 7.04f && rb.position.y < 7.92f, "origem orbita o pivô");
        Game.Win();
    }`,
      { position: vec(7, 8, 9), scale: vec(2, 3, 4) },
    )
  })

  test('Unity C# · travas lineares e angulares independentes, amortecimento e interpolação 3D', () => {
    run(
      '3D',
      `
    void Start() {
        Check((int)RigidbodyConstraints.FreezeAll == 126, "bits");
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX;
        Check((int)rb.constraints == 24 && !rb.freezeRotation, "trava parcial");
        Near(rb.inertiaTensor.x, 0, "inércia travada");
        rb.freezeRotation = true;
        Check((int)rb.constraints == 120, "trava de todos os eixos");
        rb.freezeRotation = false;
        Check(rb.constraints == RigidbodyConstraints.FreezePositionZ, "trava linear preservada");
        rb.constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        Check(rb.interpolation == RigidbodyInterpolation.Interpolate, "interpolar");
        rb.interpolation = RigidbodyInterpolation.Extrapolate;
        Check(rb.interpolation == RigidbodyInterpolation.Extrapolate, "extrapolar");
        rb.angularDrag = 6;
        Near(rb.angularDamping, 6, "alias");
        rb.angularVelocity = new Vector3(1, 2, 4);
        rb.linearVelocity = new Vector3(1, 2, 3);
    }
    void LateUpdate() {
        Near(rb.linearVelocity, new Vector3(1, 2, 0), "posição Z");
        Near(rb.angularVelocity, new Vector3(0, 0, 3.6f), "amortecimento 3D");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · explosão fora do centro produz torque no ponto de aplicação', () => {
    run(
      '3D',
      `
    void Start() {
        rb.mass = 2;
        rb.angularDamping = 0;
        rb.AddExplosionForce(2, rb.position + new Vector3(-2, -1, 0), 10, 0, ForceMode.Impulse);
        Near(rb.GetAccumulatedTorque().z, 31.94732f, "torque da explosão");
    }
    void LateUpdate() {
        Near(rb.linearVelocity, new Vector3(.7986832f, .2662278f, 0), "força na superfície");
        Near(rb.angularVelocity, new Vector3(0, 0, 1.597366f), "giro da explosão");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · limite angular, inércia nula e impulso enfileirado no fim do quadro', () => {
    run(
      '3D',
      `
    void Start() {
        rb.angularDamping = 0;
        rb.maxAngularVelocity = 7;
        rb.inertiaTensor = new Vector3(0, 3, 4);
        rb.AddTorque(new Vector3(8, 0, 40), ForceMode.Impulse);
    }
    void LateUpdate() {
        Near(rb.GetAccumulatedTorque(), Vector3.zero, "consumo único");
        if (Time.frameCount == 1) {
            Near(rb.angularVelocity, new Vector3(0, 0, 7), "limite após impulso");
            rb.AddTorque(0, 0, -4, ForceMode.Impulse);
            Near(rb.GetAccumulatedTorque().z, -240, "novo acumulador");
        } else {
            Near(rb.angularVelocity, new Vector3(0, 0, 6), "impulso aplicado uma vez");
            if (Time.frameCount == 3) Game.Win();
        }
    }`,
      {},
      true,
      3,
    )
  })

  test('Unity C# · torque e força fora do centro exigem um corpo 3D ativo e dinâmico', () => {
    run(
      '3D',
      `
    void Start() {
        rb.isKinematic = true;
        rb.AddTorque(Vector3.one, ForceMode.VelocityChange);
        rb.AddForceAtPosition(Vector3.right, Vector3.up, ForceMode.Impulse);
        rb.isKinematic = false;
        gameObject.SetActive(false);
        rb.AddRelativeTorque(Vector3.one);
        rb.AddForceAtPosition(Vector3.up, Vector3.right, ForceMode.Impulse);
        gameObject.SetActive(true);
        Near(rb.GetAccumulatedTorque(), Vector3.zero, "sem torque pendente");
    }
    void LateUpdate() {
        Near(rb.linearVelocity, Vector3.zero, "sem impulso");
        Near(rb.angularVelocity, Vector3.zero, "sem rotação");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · corpo instanciado recebe o impulso em seu primeiro passo de física', () => {
    run(
      '3D',
      `
    Rigidbody fresh;
    void Start() {
        var obj = new GameObject("Rotor criado");
        obj.transform.position = new Vector3(6, 0, 0);
        fresh = obj.AddComponent<Rigidbody>();
        fresh.angularDamping = 0;
        fresh.inertiaTensor = Vector3.one;
        fresh.AddTorque(Vector3.up * 3, ForceMode.Impulse);
        rb.AddTorque(Vector3.right * 2, ForceMode.Impulse);
        gameObject.SetActive(false);
        gameObject.SetActive(true);
        Near(rb.GetAccumulatedTorque(), Vector3.zero, "desativar limpa o torque");
    }
    void LateUpdate() {
        if (Time.frameCount == 1) {
            Near(fresh.GetAccumulatedTorque(), Vector3.up * 180, "aguarda o primeiro passo");
        } else {
            Near(fresh.angularVelocity, Vector3.up * 3, "impulso de criação");
            Near(fresh.GetAccumulatedTorque(), Vector3.zero, "consumo na simulação");
            if (Time.frameCount == 3) Game.Win();
        }
    }`,
      {},
      true,
      3,
    )
  })

  test('Unity C# · impulso 2D imediato em graus/s, torque acumulado e amortecimento', () => {
    run(
      '2D',
      `
    void Start() {
        Near(rb.inertia, 1f / 6, "inércia do quadrado");
        rb.angularDamping = 6;
        rb.AddTorque(2);
        rb.AddTorque(torque: 3, mode: ForceMode2D.Force);
        Near(rb.totalTorque, 5, "acúmulo");
        rb.totalTorque = 0;
        Near(rb.totalTorque, 0, "limpeza");
        rb.AddTorque(.5f, ForceMode2D.Impulse);
        Near(rb.angularVelocity, 171.88734f, "impulso em graus/s");
        Near(rb.totalTorque, 0, "impulso imediato fora do acumulador");
    }
    void LateUpdate() {
        Near(rb.angularVelocity, 156.2612f, "amortecimento 2D");
        Near(rb.rotation, 2.604353f, "ângulo");
        Near(rb.totalTorque, 0, "passo consumido");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · alavanca, referencial local e inércia explícita 2D', () => {
    run(
      '2D',
      `
    void Start() {
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        Check(rb.interpolation == RigidbodyInterpolation2D.Interpolate, "interpolação plana");
        rb.mass = 2;
        rb.angularDrag = 0;
        rb.inertia = 4;
        rb.MovePositionAndRotation(new Vector2(5, 4), 90);
        Near(rb.worldCenterOfMass, rb.position, "centro XY");
        rb.angularVelocity = 180;
        rb.linearVelocity = new Vector2(1, 2);
        Near(rb.GetRelativePointVelocity(Vector2.right), new Vector2(1 - Mathf.PI, 2), "velocidade local");
        Near(rb.GetPointVelocity(rb.position + Vector2.right), new Vector2(1, 2 + Mathf.PI), "ponto global");
        rb.angularVelocity = 0;
        rb.linearVelocity = Vector2.zero;
        rb.AddForceAtPosition(Vector2.up * 4, rb.position + Vector2.right, ForceMode2D.Impulse);
        Near(rb.angularVelocity, Mathf.Rad2Deg, "impulso fora do centro");
        rb.totalTorque = 4;
    }
    void LateUpdate() {
        Near(rb.angularVelocity, (1 + Time.fixedDeltaTime) * Mathf.Rad2Deg, "torque contínuo");
        Near(rb.linearVelocity, Vector2.up * 2, "translação");
        Near(transform.position.z, 42, "plano Z");
        Game.Win();
    }`,
      { position: vec(0, 0, 42), scale: vec(2, 3, 4) },
      true,
      1,
      'legacy', // A alavanca é consultada antes do passo em uma cena nativa antiga.
    )
  })

  test('Unity C# · bloqueio de rotação 2D e proteção dos corpos estáticos e cinemáticos', () => {
    run(
      '2D',
      `
    void Start() {
        rb.bodyType = RigidbodyType2D.Static;
        rb.AddTorque(3, ForceMode2D.Impulse);
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.AddForceAtPosition(Vector2.right, Vector2.up, ForceMode2D.Impulse);
        Near(rb.angularVelocity, 0, "sem giro cinemático");
        Near(rb.linearVelocity, Vector2.zero, "sem impulso cinemático");
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.constraints = RigidbodyConstraints2D.FreezeAll;
        Check((int)rb.constraints == 7 && rb.freezeRotation, "trava total");
        Near(rb.inertia, 0, "inércia travada");
        rb.freezeRotation = false;
        Check(rb.constraints == RigidbodyConstraints2D.FreezePosition, "preserva XY");
        rb.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
        rb.AddForceAtPosition(new Vector2(1, 2), rb.position + Vector2.right, ForceMode2D.Impulse);
    }
    void LateUpdate() {
        Near(rb.angularVelocity, 0, "giro bloqueado");
        Near(rb.linearVelocity, new Vector2(0, 2), "apenas Y livre");
        Game.Win();
    }`,
    )
  })

  test('Unity C# · centro de massa manual 2D gira no plano sem alterar a profundidade', () => {
    run(
      '2D',
      `
    void Start() {
        Near(rb.centerOfMass, new Vector2(2, 0), "centro automático 2D");
        rb.rotation = 90;
        float inertia = rb.inertia;
        rb.centerOfMass = new Vector2(-1, 2);
        Near(rb.inertia, inertia, "inércia 2D preservada");
        Near(rb.worldCenterOfMass, new Vector2(8, 19), "centro mundial manual");
        rb.angularDamping = 0;
        rb.angularVelocity = 90;
        Near(rb.GetRelativePointVelocity(rb.centerOfMass), Vector2.zero, "velocidade no pivô manual");
    }
    void LateUpdate() {
        Near(rb.centerOfMass, new Vector2(-1, 2), "centro local 2D");
        Near(rb.worldCenterOfMass, new Vector2(8, 19), "pivô manual 2D");
        Check(rb.position.x < 9.98f && rb.position.y > 20.04f, "origem gira em XY");
        Near(transform.position.z, -7, "profundidade preservada");
        Game.Win();
    }`,
      {
        position: vec(10, 20, -7),
        scale: vec(2, 3, 4),
        collider: part('collider', { type: 'dynamic', offset: vec(1, 0, 0) }),
      },
    )
  })

  test('Unity C# · centro de massa 2D fica imóvel durante rotação pura com escala e deslocamento', () => {
    run(
      '2D',
      `
    Vector2 pivot;
    void Start() {
        rb.angularDamping = 0;
        rb.rotation = 90;
        rb.angularVelocity = 90;
        pivot = rb.worldCenterOfMass;
        Near(pivot, new Vector2(10, 22), "pivô inicial");
        Near(rb.GetRelativePointVelocity(Vector2.right), Vector2.right * (Mathf.PI / 2), "ponto no braço");
    }
    void LateUpdate() {
        Near(rb.worldCenterOfMass, pivot, "pivô 2D");
        Near(rb.linearVelocity, Vector2.zero, "centro em repouso");
        Check(rb.position.x > 10.05f && transform.position.z == -7, "origem em torno do pivô");
        Game.Win();
    }`,
      {
        position: vec(10, 20, -7),
        scale: vec(2, 3, 4),
        collider: part('collider', { type: 'dynamic', offset: vec(1, 0, 0) }),
      },
    )
  })

  test('Unity C# · velocidade angular 2D em graus preserva a conversão de precisão simples', () => {
    run(
      '2D',
      `
    void RoundTrip(float input, float expected) {
        rb.angularVelocity = input;
        Check(rb.angularVelocity == expected, "velocidade " + input);
    }
    void Start() {
        RoundTrip(0, 0);
        RoundTrip(Mathf.PI, Mathf.PI);
        RoundTrip(30, 30.000002f);
        RoundTrip(-30, -30.000002f);
        RoundTrip(480, 480.00003f);
        RoundTrip(-480, -480.00003f);
        RoundTrip(720, 720);
        Game.Win();
    }`,
    )
  })
}
