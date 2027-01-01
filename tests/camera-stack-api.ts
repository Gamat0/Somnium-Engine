// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { entity, part, project, validate } from '../engine/model'
import { world } from './managed'

function stackScene(body: string) {
  const p = project('Pilha URP', '3D')
  const s = p.scenes[0]
  const main = s.entities[0]
  const hud = entity('HUD', { camera: part('camera', { pipelineData: 'urp', renderType: 'overlay' }) })
  const item = entity('Arma', {
    camera: part('camera', { pipelineData: 'urp', renderType: 'overlay', enabled: false, clearDepth: false }),
  })
  const rig = entity('Raiz')
  hud.parent = rig.id
  item.parent = rig.id
  main.parent = rig.id
  main.tag = 'MainCamera'
  main.camera!.pipelineData = 'urp'
  main.camera!.cameraStack = [hud.id, item.id]
  s.entities.push(
    hud,
    item,
    rig,
    entity('Rotina', { components: [{ id: 'probe', script: 'probe', enabled: true, values: {} }] }),
  )
  p.scripts = [
    {
      id: 'probe',
      name: 'Pilha.cs',
      code: `using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
public class Pilha : MonoBehaviour {
    Camera principal, hud, arma;
    List<Camera> pilha;
    int frame;
    void Awake() {
        principal = Camera.main;
        hud = GameObject.Find("HUD").GetComponent<Camera>();
        arma = GameObject.Find("Arma").GetComponent<Camera>();
        pilha = principal.GetUniversalAdditionalCameraData().cameraStack;
    }
    ${body}
}`,
    },
  ]
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      assert.ok(!error, line)
      if (line.includes(' · ')) log.push(line.split(' · ').at(-1)!)
    },
  })
  return {
    w,
    log,
    main,
    hud,
    item,
    stack: () => w.scene.entities.find((e) => e.id === main.id)!.camera!.cameraStack,
  }
}

test('URP · cameraStack usa List<Camera> estável, ordem de inserção e câmeras desativadas', () => {
  const { w, log, hud, item, stack } = stackScene(`
    void Start(){
        var dados=arma.GetUniversalAdditionalCameraData();
        Debug.Log(Camera.allCamerasCount + ":" + arma.isActiveAndEnabled + ":" + dados.renderType + ":" + dados.clearDepth);
        Debug.Log(pilha[0].name + ":" + pilha[1].name + ":" + (dados.cameraStack == null));
        pilha.Remove(arma);
        pilha.Insert(0,arma);
        arma.enabled=true;
        dados.clearDepth=true;
        Debug.Log(Camera.allCamerasCount + ":" + arma.enabled + ":" + (principal.GetUniversalAdditionalCameraData().cameraStack == pilha));
    }
    void Update(){
        ++frame;
        if(frame == 2){
            hud.gameObject.SetActive(false);
            Debug.Log(Camera.allCamerasCount + ":" + hud.isActiveAndEnabled + ":" + pilha.Count);
            pilha.RemoveAt(0);
        }
        if(frame == 3) pilha.Clear();
        if(frame == 4){
            var nova = new GameObject("Nova").AddComponent<Camera>();
            nova.GetUniversalAdditionalCameraData().renderType=UnityEngine.Rendering.Universal.CameraRenderType.Overlay;
            pilha.Add(nova);
        }
    }`)
  try {
    w.step()
    assert.deepEqual(log, ['2:False:Overlay:False', 'HUD:Arma:True', '3:True:True'])
    assert.deepEqual(stack(), [item.id, hud.id])
    const lens = w.scene.entities.find((e) => e.id === item.id)!.camera!
    assert.equal(lens.enabled, true)
    assert.equal(lens.clearDepth, true)
    w.step()
    assert.equal(log.at(-1), '2:False:2')
    assert.deepEqual(stack(), [hud.id])
    w.step()
    assert.equal(stack(), undefined)
    w.step()
    const nova = w.scene.entities.find((e) => e.name === 'Nova')!
    assert.equal(nova.camera?.renderType, 'overlay')
    assert.deepEqual(stack(), [nova.id])
  } finally {
    w.dispose()
  }
})

test('URP · a pilha rejeita lotes inválidos, restaura a lista e remove câmeras promovidas ou destruídas', () => {
  const { w, log, hud, item, stack } = stackScene(`
    void Update(){
        ++frame;
        if(frame==1) pilha.Add(hud);
        if(frame==2) { Debug.Log(pilha.Count); pilha[1]=principal; }
        if(frame==3) pilha.Add(null);
        if(frame==4) {
            for(int i=0;i<7;i++){
                var c=new GameObject().AddComponent<Camera>();
                c.GetUniversalAdditionalCameraData().renderType=CameraRenderType.Overlay;
                pilha.Add(c);
            }
        }
        if(frame==5){
            hud.GetUniversalAdditionalCameraData().renderType=CameraRenderType.Base;
            Debug.Log(pilha.Count+":"+pilha[0].name);
        }
        if(frame==6) Destroy(arma.gameObject);
        if(frame==7) Debug.Log("restantes "+pilha.Count);
    }`)
  try {
    for (let i = 0; i < 4; i++) {
      w.step()
      assert.deepEqual(stack(), [hud.id, item.id])
    }
    assert.equal(log.filter((s) => s.startsWith('Pilha inválida')).length, 4)
    assert.ok(log.includes('2'))
    w.step()
    assert.deepEqual(stack(), [item.id])
    assert.equal(log.at(-1), '1:Arma')
    w.step()
    w.step()
    assert.equal(log.at(-1), 'restantes 0')
    assert.equal(stack()?.length ?? 0, 0)
  } finally {
    w.dispose()
  }
})

test('URP · Instantiate remapeia a pilha editada no mesmo quadro antes de copiar e a cópia é independente', () => {
  const { w, log, hud, item, main, stack } = stackScene(`
    void Start(){
        pilha.Reverse();
        var copy=Instantiate(GameObject.Find("Raiz"));
        var arr=copy.GetComponentsInChildren<Camera>();
        foreach(var lens in arr){
            var data=lens.GetUniversalAdditionalCameraData();
            if(data.renderType!=CameraRenderType.Base) continue;
            Debug.Log(data.cameraStack[0].name+":"+(data.cameraStack[0]!=arma)+":"+(data.cameraStack[1]!=hud));
            data.cameraStack.RemoveAt(1);
        }
    }`)
  try {
    w.step()
    assert.deepEqual(log, ['Arma:True:True'])
    assert.deepEqual(stack(), [item.id, hud.id])
    const copy = w.scene.entities.find((e) => e.camera?.cameraStack && e.id !== main.id)!
    const near = w.scene.entities.find((e) => e.name === 'Arma' && e.id !== item.id)!
    assert.deepEqual(copy.camera!.cameraStack, [near.id])
  } finally {
    w.dispose()
  }
})

test('Câmera · matrizes seguem a hierarquia e o viewport, ignorando a escala da lente', () => {
  const { w, log } = stackScene(`
    void Verificar(bool ok, string motivo) {
        if(!ok) throw new System.Exception(motivo);
    }
    void Testar(bool ortho) {
        var c = principal;
        c.orthographic = ortho;
        var view = c.worldToCameraMatrix;
        var inverse = c.cameraToWorldMatrix;
        var projection = c.projectionMatrix;
        var clip = c.cullingMatrix;
        Verificar(clip == projection * view && projection == c.nonJitteredProjectionMatrix, "produto");
        var centro = c.transform.position + c.transform.forward * 4;
        var mundo = centro + c.transform.right * c.aspect + c.transform.up * 2;
        var local = view.MultiplyPoint3x4(mundo);
        Verificar(Vector3.Distance(local, new Vector3(c.aspect,2,-4)) < .0001f, "espaço da câmera");
        Verificar(Vector3.Distance(inverse.MultiplyPoint3x4(local),mundo) < .0001f, "inversa");
        Verificar(Vector3.Distance(inverse.MultiplyVector(Vector3.forward),c.transform.forward) < .0001f, "direção");
        var viewport = c.WorldToViewportPoint(mundo);
        var ndc = clip.MultiplyPoint(mundo);
        var esperado = new Vector3(viewport.x * 2 - 1, viewport.y * 2 - 1, ortho ? .375f : .84375f);
        Verificar(Vector3.Distance(ndc,esperado) < .0001f, "divisão por W");
        Verificar(Mathf.Abs(projection.MultiplyPoint(Vector3.forward).z) < .0001f, "corte próximo");
        Verificar(Mathf.Abs(projection.MultiplyPoint(Vector3.forward * 9).z - 1) < .0001f, "corte distante");
        var lente = GeometryUtility.CalculateFrustumPlanes(c);
        var matriz = GeometryUtility.CalculateFrustumPlanes(clip);
        Verificar(matriz.Length == 6, "quantidade de planos");
        for(int i=0;i<6;i++) {
            Verificar(Vector3.Distance(lente[i].normal,matriz[i].normal) < .0001f, "normal " + i);
            Verificar(Mathf.Abs(lente[i].distance - matriz[i].distance) < .0001f, "distância " + i);
        }
        var caixa = new Bounds(centro, Vector3.one);
        Verificar(GeometryUtility.TestPlanesAABB(matriz,caixa), "centro visível");
        caixa.center = c.transform.position - c.transform.forward;
        Verificar(!GeometryUtility.TestPlanesAABB(matriz,caixa), "atrás da câmera");
        Debug.Log(ortho ? "ortográfica" : "perspectiva");
    }
    void Start() {
        var raiz = principal.transform.parent;
        raiz.SetPositionAndRotation(new Vector3(2,1,-3), Quaternion.Euler(-17,24,9));
        raiz.localScale = new Vector3(2,.5f,3);
        principal.transform.localPosition = new Vector3(1,-2,.25f);
        principal.transform.localRotation = Quaternion.Euler(9,15,-7);
        principal.transform.localScale = new Vector3(3,.25f,2);
        principal.nearClipPlane = 1;
        principal.farClipPlane = 9;
        principal.fieldOfView = 67;
        principal.orthographicSize = 3;
        Testar(false);
        raiz.position += Vector3.right;
        Testar(true);
    }`)
  try {
    w.step()
    assert.deepEqual(log, ['perspectiva', 'ortográfica'])
  } finally {
    w.dispose()
  }
})

test('Câmera · planos de matriz assimétrica, validação do vetor e cantos monoculares parciais', () => {
  const { w, log } = stackScene(`
    void Start() {
        var p = Matrix4x4.Ortho(-2,6,-3,5,1,9);
        var centro = new Vector3(0,0,-4);
        var planos = new Plane[6];
        GeometryUtility.CalculateFrustumPlanes(p, planos);
        for(int i=0;i<6;i++) Debug.Log(Mathf.RoundToInt(planos[i].GetDistanceToPoint(centro)*100));
        try { GeometryUtility.CalculateFrustumPlanes(p, null); }
        catch (System.ArgumentNullException) { Debug.Log("nulo"); }
        try { GeometryUtility.CalculateFrustumPlanes(p, new Plane[7]); }
        catch (System.ArgumentException) { Debug.Log("tamanho"); }
        principal.orthographic = false;
        principal.fieldOfView = 90;
        var cantos = new Vector3[5];
        cantos[4] = Vector3.one;
        principal.CalculateFrustumCorners(new Rect(.125f,.25f,.5f,.625f),4,Camera.MonoOrStereoscopicEye.Mono,cantos);
        for(int i=0;i<4;i++) {
            Debug.Log(Mathf.RoundToInt(cantos[i].x/principal.aspect) + "," +
                Mathf.RoundToInt(cantos[i].y) + "," + Mathf.RoundToInt(cantos[i].z));
        }
        Debug.Log(cantos[4] == Vector3.one);
    }`)
  try {
    w.step()
    assert.deepEqual(log, [
      '200',
      '600',
      '300',
      '500',
      '300',
      '500',
      'nulo',
      'tamanho',
      '-3,-2,-4',
      '-3,3,-4',
      '1,3,-4',
      '1,-2,-4',
      'True',
    ])
  } finally {
    w.dispose()
  }
})
