// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { portUnity } from './managed'

test('C# · o Inspetor identifica eventos e destinos sem instanciar o script', () => {
  const { analysis } = portUnity([
    {
      id: 'signals',
      name: 'Beacon.cs',
      code: `using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
namespace Island
{
    public sealed class Hit { public class Info {} }
    public class Output<T> : UnityEvent<T, GameObject> {}
    public sealed class Collected : Output<int> {}
    public abstract class AbstractEvent : UnityEvent {}
    public abstract class Base<T> : MonoBehaviour
    {
        [SerializeField] private UnityEvent<T> inherited = new();
        public UnityEvent<string> renamed = new();
        public virtual void React(T amount) {}
        public virtual void Notify() {}
        public void ResetLamp() {}
        public void React(double value) {}
        [Obsolete] public void Retired() {}
    }
    public class Beacon : Base<int>
    {
        static Beacon() { throw new Exception("Não executar na compilação"); }
        public int count = 1;
        [Header("Farol"), Tooltip("Ao coletar"), FormerlySerializedAs("score"), FormerlySerializedAs("points")]
        [SerializeField] private Collected changed = new();
        public readonly UnityEvent ready = new();
        public new UnityEvent<bool> renamed = new();
        public UnityEvent<Vector3, float, Hit.Info> hit = new();
        public UnityEvent<Color, double, string, Transform> paint = new();
        public UnityEvent<List<Hit>, int?[]> custom = new();
        public static UnityEvent global = new();
        [HideInInspector] public UnityEvent hidden = new();
        [NonSerialized] public UnityEvent temporary = new();
        [Obsolete] public UnityEvent old = new();
        public AbstractEvent unbound;
        private UnityEvent internalEvent = new();
        public event Action External;

        public override void React(int amount) {}
        public override async void Notify() { await System.Threading.Tasks.Task.Yield(); }
        public void React(string text) {}
        public void Paint(Color color, double seconds, string label, Transform target) {}
        public void HitAt(Vector3 point, float power, Hit.Info info) {}
        public void Accept(List<Hit> hits, int?[] ids) {}
        public bool Lit { get; set; }
        public string Label { get; private set; }
        public int StartCount { get; init; }
        [Obsolete] public int OldProperty { get; set; }
        public int this[int i] { get => i; set {} }
        private void Private() {}
        public static void Global() {}
        public void Generic<T>(T value) {}
        public int Result() => 1;
        public async void Later() { await System.Threading.Tasks.Task.Yield(); }
        public void ByRef(ref int value) {}
        public void ByOut(out int value) { value = 0; }
        public void ByIn(in int value) {}
        public void BySpan(Span<int> values) {}
        public void TooMany(int a, int b, int c, int d, int e) {}
    }
}`,
    },
  ])
  assert.deepEqual(
    analysis.diagnostics.filter((d) => d.severity === 'error'),
    [],
  )
  const type = analysis.types.find((t) => t.name === 'Island.Beacon')!
  assert.deepEqual(
    type.fields.map((f) => f.name),
    ['count'],
  )
  assert.deepEqual(
    type.events?.find((e) => e.name === 'changed'),
    {
      name: 'changed',
      parameters: ['int', 'GameObject'],
      aliases: ['score', 'points'],
      tooltip: 'Ao coletar',
      header: 'Farol',
    },
  )
  assert.equal(type.events?.length, 7)
  assert.deepEqual(type.hiddenEvents, ['hidden'])
  assert.deepEqual(Object.fromEntries(type.events!.map((e) => [e.name, e.parameters])), {
    changed: ['int', 'GameObject'],
    ready: [],
    renamed: ['bool'],
    hit: ['Vector3', 'float', 'Island.Hit.Info'],
    paint: ['Color', 'double', 'string', 'Transform'],
    custom: ['System.Collections.Generic.List<Island.Hit>', 'int?[]'],
    inherited: ['int'],
  })
  assert.deepEqual(
    type.methods?.map((m) => m.name + '(' + m.parameters.join(', ') + ')').sort(),
    [
      'React(int)',
      'React(string)',
      'React(double)',
      'ResetLamp()',
      'Paint(Color, double, string, Transform)',
      'HitAt(Vector3, float, Island.Hit.Info)',
      'Accept(System.Collections.Generic.List<Island.Hit>, int?[])',
      'set_Lit(bool)',
    ].sort(),
  )
  const catalog = analysis.nativeMethods!
  assert.deepEqual(catalog.$AudioSource, [
    { name: 'Play', parameters: [] },
    { name: 'Stop', parameters: [] },
  ])
  assert.deepEqual(catalog.$GameObject.find((m) => m.name === 'SetActive')?.parameters, ['bool'])
  assert.equal(
    catalog.$GameObject.some((m) => m.name === 'Destroy'),
    false,
  )
  assert.deepEqual(catalog.$Animator.find((m) => m.name === 'SetFloat')?.parameters, ['string', 'float'])
  assert.deepEqual(catalog.$Light.find((m) => m.name === 'set_color')?.parameters, ['Color'])
  assert.deepEqual(catalog.$Light.find((m) => m.name === 'set_shadowStrength')?.parameters, ['float'])
  for (const key of ['$HingeJoint', '$HingeJoint2D'])
    assert.deepEqual(catalog[key].find((m) => m.name === 'set_useMotor')?.parameters, ['bool'])
  assert.deepEqual(catalog.$UIElement.find((m) => m.name === 'set_text')?.parameters, ['string'])
  assert.deepEqual(
    catalog.$Transform.filter((m) => m.name === 'Rotate').map((m) => m.parameters),
    [['Vector3'], ['float', 'float', 'float']],
  )
})
