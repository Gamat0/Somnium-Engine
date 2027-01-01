// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { entity, project, validate } from '../engine/model'
import { portUnity, world } from './managed'

test('Cores · Inspetor resolve a paleta da API sem avaliar propriedades de jogos', () => {
  const { analysis } = portUnity([
    {
      id: 'palette',
      name: 'Paleta.cs',
      code: `using UnityEngine;
using Ink = UnityEngine.Color;
using static UnityEngine.Color;

public static class Outra {
    public static Color yellow => throw new System.InvalidOperationException();
}
public class Paleta : MonoBehaviour {
    public Color sol = Color.yellow;
    public Color ceu = Ink.cornflowerBlue;
    public Color sombra = softBlue;
    public Color neutra = Color.grey;
    public Color transparente = Color.clear;
    public Color flor = Color.purple;
    public Color bytes = new Color32(255, 128, 0, 0);
    public Color vetor = new Vector4(.25f, .5f, .75f);
    public Color opaca = new(.25f, .5f, .75f);
    public Color outra = Outra.yellow;
}`,
    },
  ])
  assert.equal(analysis.ok, true, JSON.stringify(analysis.diagnostics))
  const fields = Object.fromEntries(analysis.types[0].fields.map((f) => [f.name, f.initial]))
  assert.equal(fields.sol, '#ffeb04')
  assert.equal(fields.ceu, '#6495ed')
  assert.equal(fields.sombra, '#30aebf')
  assert.equal(fields.neutra, '#808080')
  assert.deepEqual(fields.transparente, [0, 0, 0, 0])
  assert.equal(fields.flor, '#a020f0')
  assert.ok(Array.isArray(fields.bytes))
  assert.deepEqual(
    fields.bytes.map((v) => Math.round(v * 255)),
    [255, 128, 0, 0],
  )
  assert.deepEqual(fields.vetor, [0.25, 0.5, 0.75, 0])
  assert.deepEqual(fields.opaca, [0.25, 0.5, 0.75, 1])
  assert.equal(fields.outra, null)
})

test('Cores · conversões, paleta, HTML, bytes e HDR em um MonoBehaviour', () => {
  const p = project('Tintas', '3D')
  p.scripts = [
    {
      id: 'tints',
      name: 'Tintas.cs',
      code: `using UnityEngine;
public class Tintas : MonoBehaviour {
    void Start() {
        ColorUtility.TryParseHtmlString("yellow", out var html);
        Debug.Log(ColorUtility.ToHtmlStringRGB(Color.yellow) + "/" + ColorUtility.ToHtmlStringRGB(html));
        ColorUtility.TryParseHtmlString("#A53C", out var shortHtml);
        Debug.Log(ColorUtility.ToHtmlStringRGBA(shortHtml) + "/" + ColorUtility.TryParseHtmlString("#F70X", out _));
        Color32 c = new Color(-1, .5f, 2, .125f);
        c[0] = 19;
        Debug.Log(c.ToString("X2") + "/" + c[3]);
        var off = new Color32(0,0,0,0);
        var on = new Color32(255,255,255,255);
        Debug.Log(Color32.Lerp(off, on, .5f).r + "/" + Color32.Lerp(off, on, 2f).g);
        Debug.Log(Color.Lerp(a: Color.red, b: Color.blue, t: .25f).ToString("F2"));
        var hdr = Color.HSVToRGB(H: .25f, S: .5f, V: 2f);
        Debug.Log(hdr.ToString("F1") + "/" + Color.HSVToRGB(.25f,.5f,2f,false).ToString("F1"));
        Color.RGBToHSV(hdr, out float h, out float s, out float v);
        Vector4 vector = hdr;
        vector.w = .375f;
        Color result = vector;
        Debug.Log((new Vector3(h,s,v) == new Vector3(.25f,.5f,2f)) + "/" +
            (result.gamma.linear == result) + "/" + result.linear.a);
        var close = new Color(.000001f,0,0);
        Debug.Log((Color.black == close) + "/" + Color.black.Equals(close));
        try { c[4] = 44; } catch (System.IndexOutOfRangeException) { Debug.Log("limite"); }
    }
}`,
    },
  ]
  p.scenes[0].entities.push(
    entity('Tintas', { components: [{ id: 'paint', script: 'tints', enabled: true, values: {} }] }),
  )
  const log: string[] = []
  const w = world(validate(p), p.start, {
    sound() {},
    stopSound() {},
    log(line, error) {
      assert.ok(!error, line)
      if (line.includes(' · ')) log.push(line.split(' · ').at(-1)!)
    },
  })
  try {
    w.step()
    assert.deepEqual(log, [
      'FFEB04/FFFF00',
      'AA5533CC/False',
      'RGBA(13, 80, FF, 20)/32',
      '127/255',
      'RGBA(0.75, 0.00, 0.25, 1.00)',
      'RGBA(1.5, 2.0, 1.0, 1.0)/RGBA(1.0, 1.0, 1.0, 1.0)',
      'True/True/0.375',
      'True/False',
      'limite',
    ])
  } finally {
    w.dispose()
  }
})
