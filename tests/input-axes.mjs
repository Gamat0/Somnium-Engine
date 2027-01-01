// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'

export const axisProbe = `using UnityEngine;
public class LeituraDeEixos : MonoBehaviour
{
    bool enabledProbe;
    float early;
    void FixedUpdate() { early = Input.GetAxis("Remo"); }
    void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.F9)) enabledProbe = true;
        if (!enabledProbe) return;
        if (early != Input.GetAxis("Remo")) Debug.LogError("O eixo avançou entre fases.");
        if (Input.GetKeyDown(KeyCode.F10)) Input.ResetInputAxes();
        string keys = (Input.GetButton("Remo") ? "H" : "-") + (Input.GetButtonDown("Remo") ? "D" : "-")
            + (Input.GetButtonUp("Remo") ? "U" : "-");
        Debug.Log("AX " + Mathf.RoundToInt(1000 * Input.GetAxis("Remo")) + " " +
            Mathf.RoundToInt(1000 * Input.GetAxisRaw("Remo")) + " " + keys);
        if (Input.GetKey(KeyCode.F8)) {
            string[] names = Input.GetJoystickNames();
            if (names.Length != 2 || names[1] != "Azul" || !Input.GetKey(KeyCode.Joystick2Button0)
                || !Input.GetKey("joystick button 0") || !Input.GetButton("Jump")
                || !Input.GetMouseButton(1) || Input.GetMouseButton(2)
                || !Input.anyKey || !Input.mousePresent || Input.inputString != "ç"
                || Input.GetAxis("Mouse X") != 4 || Input.GetAxis("Mouse Y") != -2
                || Input.mouseScrollDelta.y != -2 || Input.GetAxis("Mouse ScrollWheel") != -0.2f
                || Input.GetAxis("Freio") != 0.75f || !Input.touchSupported || Input.touchCount != 2
                || Input.GetTouch(0).fingerId != 8 || Input.touches[0].position.y != 22)
                Debug.LogError("Dispositivos não conferem.");
            Input.multiTouchEnabled = false;
            if (Input.touchCount != 1) Debug.LogError("multitoque");
            Input.multiTouchEnabled = true;
        }
        if (Input.GetKey(KeyCode.F7) && (Input.inputString != "" || Input.GetAxisRaw("Mouse X") != 0 ||
            Input.mouseScrollDelta.y != 0 || Input.touchCount != 0))
            Debug.LogError("Evento transitório repetido.");
    }
}`
export function configureAxes(project, api) {
  const buttons = {
    ...api.newAxis('Remo'),
    negativeButton: 'a',
    positiveButton: 'd',
    altPositiveButton: 'right',
    gravity: 6,
    sensitivity: 3,
  }
  const stick = { ...api.newAxis('Remo', 'joystick'), joyNum: 2, invert: true }
  const brake = { ...api.newAxis('Freio', 'joystick'), joyNum: 2, axis: 4 }
  assert.equal(Object.hasOwn(api.validate(project), 'inputAxes'), false)
  for (const patch of [
    { name: '' },
    { name: ' abc' },
    { axis: 28 },
    { joyNum: -1 },
    { snap: 3 },
    { dead: 2 },
    { gravity: -1 },
    { type: 'mouse', axis: 4 },
    { type: 'abc' },
    { positiveButton: '\n' },
  ])
    assert.throws(() => api.validate({ ...project, inputAxes: [{ ...buttons, ...patch }] }))
  assert.throws(() => api.validate({ ...project, inputAxes: Array(257).fill(buttons) }))
  project.inputAxes = [buttons, stick, brake]
  project.scripts.push({ id: 'axis', name: 'LeituraDeEixos.cs', code: axisProbe })
}

export async function verifyAxes(tick, label) {
  const send = async (held, taps, lines, data = {}) => {
    const packet = {
      held,
      taps,
      steps: lines.length,
      pointer: [0, 0],
      pad: [0, 0],
      look: [0, 0],
      rightStick: [0, 0],
      clicks: [],
      language: 'pt-BR',
      ...data,
    }
    const reply = await tick(packet)
    assert.deepEqual(
      reply.events.filter((e) => e.error),
      [],
    )
    const log = reply.events
      .filter((e) => e.kind === 'log' && e.text.includes('AX '))
      .map((e) => e.text.split('AX ')[1])
    assert.deepEqual(log, lines, label)
  }
  await send(['F9', 'KeyD'], ['F9', 'KeyD'], ['50 1000 HD-', '100 1000 H--', '150 1000 H--'])
  await send(['ArrowRight'], ['ArrowRight'], ['200 1000 H--'])
  await send([], [], ['100 0 --U', '0 0 ---'])
  await send(['KeyD'], ['KeyD'], ['50 1000 HD-', '100 1000 H--'])
  await send(['KeyA'], ['KeyA'], ['-50 -1000 H--', '-100 -1000 H--'])
  await send(['F10'], ['F10'], ['0 0 ---'])
  const touch = { id: 8, x: 10, y: 22, dx: 0, dy: 0, dt: 0.01, phase: 0, pressure: 0.5, tapCount: 1 }
  const pad = { name: 'Azul', axes: [-0.625, 0, 0, 0, 0.75], buttons: [1] }
  await send(['F8', 'Mouse2'], ['F8', 'Mouse2'], ['625 625 HD-'], {
    scroll: [0, -2],
    mouseDelta: [40, -20],
    inputString: 'ç',
    touchSupported: true,
    touches: [touch, { ...touch, id: 9 }],
    gamepads: [{ ...pad, axes: [1], buttons: [], name: 'Um' }, pad],
  })
  await send(['F7'], ['F7'], ['0 0 --U'], { gamepads: [null, { ...pad, axes: [0.15], buttons: [] }] })
  await send([], ['KeyD'], ['0 0 -DU', '0 0 ---'])
  await send(['KeyA'], ['KeyA'], ['-50 -1000 HD-'])
  await send([], [], ['0 0 ---'], { resetAxes: true })
  await send(['KeyD', 'F10'], ['KeyD', 'F10'], ['0 0 ---'])
  await send(['KeyD'], [], ['50 1000 H--'])
  await send([], [], ['0 0 --U'])
  console.log(label + ' · eixos digitais, controles independentes, toque, texto e mouse OK')
}
