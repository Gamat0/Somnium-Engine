// SPDX-License-Identifier: MIT
import type { Project } from './model'
import { Input } from './input'

// A rede transporta controles. A única cópia da simulação roda no anfitrião.
export interface Seat {
  slot: number
  name: string
  serial: number
  held: string[]
  taps: string[]
  pad: number[]
  pointer: number[]
  look: number[]
  rightStick: number[]
}

export interface Party {
  mode: 'local' | 'lan'
  shared: boolean
  seats: Seat[]
}

interface Member {
  name: string
  serial: number
  input: Input
}

export class Players {
  private members = new Map<number, Member>()
  private added = new Set<number>()
  private removed = new Set<number>()
  private mode = 'offline'
  private shared = false
  constructor(
    private project: Project,
    private controls: Input,
  ) {}
  update(room?: Party) {
    if (!room && this.mode === 'offline') return
    const next = new Map<number, Member>()
    this.mode = room?.mode ?? 'offline'
    this.shared = !!room?.shared
    for (const seat of room?.seats ?? []) {
      if (!Number.isInteger(seat.slot) || seat.slot < 0 || seat.slot >= 4 || next.has(seat.slot)) continue
      const old = this.members.get(seat.slot)
      const same = old?.serial === seat.serial
      const input = same
        ? old.input
        : new Input(this.project.input, this.project.inputActions, this.project.inputAxes)
      input.receive(seat)
      next.set(seat.slot, { input, serial: seat.serial, name: seat.name })
      if (!same) this.added.add(seat.slot)
    }
    for (const [slot, player] of this.members) {
      if (next.get(slot)?.serial !== player.serial) this.removed.add(slot)
    }
    this.members = next
  }
  beginStep(dt: number) {
    for (const member of this.members.values()) member.input.beginStep(dt)
  }
  resetInput() {
    for (const member of this.members.values()) member.input.reset()
  }
  finishStep() {
    if (this.mode === 'offline' && !this.removed.size) return
    this.added.clear()
    this.removed.clear()
    for (const member of this.members.values()) member.input.finishStep()
  }
  read(op: string, slot: number, text: string) {
    const online = this.mode !== 'offline'
    const member = this.members.get(slot)
    const input = !online && slot === 0 ? this.controls : member?.input
    const flag = (value: unknown) => (value ? '1' : '0')
    switch (op) {
      case 'mode':
        return this.mode
      case 'shared':
        return flag(this.shared)
      case 'count':
        return String(online ? this.members.size : 1)
      case 'active':
        return flag(input)
      case 'joined':
        return flag(this.added.has(slot))
      case 'left':
        return flag(this.removed.has(slot))
      case 'name':
        return member?.name ?? (!online && slot === 0 ? 'Jogador 1' : '')
      case 'held':
        return flag(input?.has(text))
      case 'down':
        return flag(input?.has(text, true))
      case 'up':
        return flag(input?.released(text))
      case 'axis':
      case 'axisRaw':
        return String(input?.axis(text, op === 'axisRaw') ?? 0)
      case 'pointer':
        return input?.pointer.join(',') ?? '0,0'
      case 'stick':
        return input?.rightStick.join(',') ?? '0,0'
      case 'look':
        return input?.look.join(',') ?? '0,0'
      default:
        return ''
    }
  }
}
