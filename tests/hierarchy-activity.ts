// SPDX-License-Identifier: MIT
import { test } from 'node:test'
import assert from 'node:assert/strict'
import { entity, part, project, validate } from '../engine/model'
import { world } from './managed'

test('Hierarquia · a busca parte da raiz consultada e respeita ramificações inativas', () => {
  const p = project('Atividade local', '3D')
  const root = entity('Raiz', {
    components: [{ id: 'inspect', script: 'inspect', enabled: true, values: {} }],
  })
  const off = entity('Ramo', { parent: root.id, active: false, mesh: part('mesh') })
  const child = entity('Folha', { parent: off.id, mesh: part('mesh', { enabled: false }) })
  const nested = entity('Oculto', { parent: off.id, active: false, mesh: part('mesh') })
  const leaf = entity('Fundo', { parent: nested.id, mesh: part('mesh') })
  const sibling = entity('Vizinho', { parent: root.id, mesh: part('mesh') })
  p.scenes[0].entities.push(root, off, child, nested, leaf, sibling)
  p.scripts = [
    {
      id: 'inspect',
      name: 'Inspecao.cs',
      code: `using Somnium;
public class Inspecao : SomniumBehaviour {
    string Ordem(Transform inicio, bool todos = false) {
        string nomes = "";
        foreach (var r in inicio.GetComponentsInChildren<Renderer>(todos))
            nomes += r.gameObject.name + "/";
        return nomes;
    }
    void Start() {
        var ramo = transform.GetChild(0);
        var oculto = ramo.GetChild(1);
        Debug.Log(Ordem(transform));
        Debug.Log(Ordem(ramo));
        Debug.Log(Ordem(oculto));
        Debug.Log(Ordem(transform, true));
        ramo.gameObject.SetActive(true);
        Debug.Log(Ordem(transform));
        Debug.Log(ramo.GetChild(0).GetComponentInChildren<Renderer>().enabled);
    }
}`,
    },
  ]
  const messages: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      if (error || line.includes(' · ')) messages.push(line.slice(line.indexOf(' · ') + 3))
    },
  })
  try {
    w.step()
    assert.deepEqual(messages, [
      'Vizinho/',
      'Ramo/Folha/',
      'Oculto/Fundo/',
      'Ramo/Folha/Oculto/Fundo/Vizinho/',
      'Ramo/Folha/Vizinho/',
      'False',
    ])
  } finally {
    w.dispose()
  }
})
