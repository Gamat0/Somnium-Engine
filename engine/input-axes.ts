// SPDX-License-Identifier: MIT
import { z } from 'zod'
import { padButtons } from './input-actions'

// Os números dos dispositivos começam em 1. Zero permite qualquer controle.
const printable = (limit: number) =>
  z
    .string()
    .max(limit)
    .regex(/^[^\x00-\x1f\x7f]*$/)
const button = printable(64)
const speed = z.number().min(0).max(10000)
export const inputAxisSchema = z
  .object({
    name: printable(64)
      .min(1)
      .refine((s) => s.trim() === s),
    descriptiveName: printable(128),
    descriptiveNegativeName: printable(128),
    type: z.enum(['buttons', 'mouse', 'joystick']),
    negativeButton: button,
    positiveButton: button,
    altNegativeButton: button,
    altPositiveButton: button,
    gravity: speed,
    sensitivity: speed,
    dead: z.number().min(0).max(1),
    snap: z.boolean(),
    invert: z.boolean(),
    axis: z.int().min(0).max(27),
    joyNum: z.int().min(0).max(8),
  })
  .refine((a) => a.type !== 'mouse' || a.axis <= 3, { path: ['axis'] })
export type InputAxis = z.infer<typeof inputAxisSchema>

export function newAxis(name: string, type: InputAxis['type'] = 'buttons'): InputAxis {
  return {
    name,
    type,
    descriptiveName: '',
    descriptiveNegativeName: '',
    negativeButton: '',
    positiveButton: '',
    altNegativeButton: '',
    altPositiveButton: '',
    gravity: type === 'buttons' ? 3 : 0,
    sensitivity: type === 'buttons' ? 3 : type === 'mouse' ? 0.1 : 1,
    dead: type === 'buttons' ? 0.001 : type === 'joystick' ? 0.19 : 0,
    snap: type === 'buttons',
    invert: false,
    axis: 0,
    joyNum: 0,
  }
}

export const presetAxes: InputAxis[] = [
  {
    ...newAxis('Horizontal'),
    negativeButton: 'KeyA',
    positiveButton: 'KeyD',
    altNegativeButton: 'ArrowLeft',
    altPositiveButton: 'ArrowRight',
  },
  {
    ...newAxis('Vertical'),
    negativeButton: 'KeyS',
    positiveButton: 'KeyW',
    altNegativeButton: 'ArrowDown',
    altPositiveButton: 'ArrowUp',
  },
  newAxis('Horizontal', 'joystick'),
  { ...newAxis('Vertical', 'joystick'), axis: 1, invert: true },
  newAxis('Mouse X', 'mouse'),
  { ...newAxis('Mouse Y', 'mouse'), axis: 1 },
  { ...newAxis('Mouse ScrollWheel', 'mouse'), axis: 2 },
  ...[
    ['Fire1', 'Mouse0', 'ControlLeft'],
    ['Fire2', 'Mouse2', 'AltLeft'],
    ['Fire3', 'Mouse1', 'ShiftLeft'],
    ['Jump', 'Space', 'pad:jump'],
    ['Submit', 'Enter', 'JoystickButton0'],
    ['Cancel', 'Escape', 'JoystickButton1'],
  ].map(([name, positiveButton, altPositiveButton]) => ({
    ...newAxis(name),
    positiveButton,
    altPositiveButton,
    gravity: 1000,
    sensitivity: 1000,
    snap: false,
  })),
]

const keyNames = new Map(
  Object.entries({
    left: 'ArrowLeft',
    right: 'ArrowRight',
    up: 'ArrowUp',
    down: 'ArrowDown',
    leftarrow: 'ArrowLeft',
    rightarrow: 'ArrowRight',
    uparrow: 'ArrowUp',
    downarrow: 'ArrowDown',
    return: 'Enter',
    enter: 'Enter',
    space: 'Space',
    backspace: 'Backspace',
    escape: 'Escape',
    tab: 'Tab',
    'left shift': 'ShiftLeft',
    'right shift': 'ShiftRight',
    'left alt': 'AltLeft',
    'right alt': 'AltRight',
    'left ctrl': 'ControlLeft',
    'right ctrl': 'ControlRight',
    'left control': 'ControlLeft',
    'right control': 'ControlRight',
    'left cmd': 'MetaLeft',
    'right cmd': 'MetaRight',
    'left windows': 'MetaLeft',
    'right windows': 'MetaRight',
    insert: 'Insert',
    delete: 'Delete',
    home: 'Home',
    end: 'End',
    'page up': 'PageUp',
    'page down': 'PageDown',
    'caps lock': 'CapsLock',
    'num lock': 'NumLock',
    'scroll lock': 'ScrollLock',
    pause: 'Pause',
    'print screen': 'PrintScreen',
    ';': 'Semicolon',
    "'": 'Quote',
    '[': 'BracketLeft',
    ']': 'BracketRight',
    ',': 'Comma',
    '.': 'Period',
    '/': 'Slash',
    '\\': 'Backslash',
    '-': 'Minus',
    '=': 'Equal',
    '\u0060': 'Backquote',
    '[+]': 'NumpadAdd',
    '[-]': 'NumpadSubtract',
    '[*]': 'NumpadMultiply',
    '[/]': 'NumpadDivide',
    '[.]': 'NumpadDecimal',
    '[enter]': 'NumpadEnter',
    '[equals]': 'NumpadEqual',
  }),
)

// Nomes no formato do Input Manager e códigos físicos Somnium podem coexistir.
export function axisKey(value: string, joyNum = 0) {
  const code = value.trim()
  const lower = code.toLowerCase()
  const index = joyNum ? padButtons.findIndex((key) => key === code) : -1
  if (index >= 0) return 'Joystick' + joyNum + 'Button' + index
  if (/^[a-z]$/.test(lower)) return 'Key' + lower.toUpperCase()
  if (/^[0-9]$/.test(code)) return 'Digit' + code
  if (/^\[[0-9]\]$/.test(code)) return 'Numpad' + code[1]
  if (/^f\d{1,2}$/.test(lower)) return lower.toUpperCase()
  const mouse = /^mouse ([0-6])$/.exec(lower)
  if (mouse) return 'Mouse' + (mouse[1] === '1' ? '2' : mouse[1] === '2' ? '1' : mouse[1])
  const joy = /^joystick\s*([1-8]?)\s*button\s*(1?\d)$/.exec(lower)
  if (joy) return 'Joystick' + (joy[1] || joyNum || '') + 'Button' + joy[2]
  return keyNames.get(lower) ?? code
}

export function axisName(name: string) {
  switch (name) {
    case 'x':
    case 'X':
    case 'horizontal':
      return 'Horizontal'
    case 'y':
    case 'Y':
    case 'vertical':
      return 'Vertical'
    case 'jump':
      return 'Jump'
    case 'fire':
    case 'Fire':
      return 'Fire1'
    case 'Use':
    case 'Interact':
      return 'use'
    default:
      return name
  }
}

export interface PadSample {
  name: string
  axes: number[]
  buttons: number[]
}
export interface Devices {
  touchSupported?: boolean
  touches?: {
    id: number
    x: number
    y: number
    dx: number
    dy: number
    phase: number
    dt: number
    pressure: number
    tapCount: number
  }[]
  mouseDelta?: number[]
  scroll?: number[]
  gamepads?: (PadSample | null)[]
  inputString?: string
  resetAxes?: boolean
  mousePresent?: boolean
}
export function strongest(a: number, b: number) {
  return Math.abs(b) > Math.abs(a) ? b : a
}
const approach = (a: number, b: number, d: number) => a + Math.max(-d, Math.min(d, b - a))

export class VirtualAxis {
  value = 0
  raw = 0
  readonly negative: string[]
  readonly positive: string[]
  constructor(
    readonly definition: InputAxis,
    readonly preset = false,
  ) {
    const a = definition
    const key = (s: string) => axisKey(s, a.joyNum)
    this.negative = [a.negativeButton, a.altNegativeButton].filter(Boolean).map(key)
    this.positive = [a.positiveButton, a.altPositiveButton].filter(Boolean).map(key)
    // As direções e ações da Somnium são configuráveis também em projetos antigos.
    if (preset && a.type === 'buttons') {
      if (a.name === 'Horizontal') {
        this.negative = ['left']
        this.positive = ['right']
      }
      if (a.name === 'Vertical') {
        this.negative = ['down']
        this.positive = ['up']
      }
      if (a.name === 'Jump') this.positive = ['jump']
      if (a.name === 'Fire1') this.positive = ['fire', 'ControlLeft']
    }
  }
  update(dt: number, held: (code: string) => boolean, analog: (a: InputAxis) => number) {
    const a = this.definition
    const sign = a.invert ? -1 : 1
    if (a.type !== 'buttons') {
      const v = analog(a) * sign
      this.value = this.raw = Math.abs(v) <= a.dead ? 0 : a.type === 'mouse' ? v * a.sensitivity : v
      return
    }
    this.raw = sign * (+this.positive.some(held) - +this.negative.some(held))
    if (a.snap && this.value * this.raw < 0) this.value = 0
    this.value = approach(this.value, this.raw, dt * (this.raw ? a.sensitivity : a.gravity))
  }
}
