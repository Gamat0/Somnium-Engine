import type { Entity, Scene, ModelMotion, MaterialChanges } from './model'
import type { BodyMotion } from './body-interpolation'
import type { CursorMode, CursorSnapshot } from './cursor'
export type Call = (op: string, id: string, text: string, x: number, y: number, z: number) => string
export interface ManagedApi {
  Compile: (json: string) => string
  PortSources?: (json: string) => string
  CompileTools: (json: string) => string
  RunEditorCommand: (assembly: string, input: string) => string
  EditorTool: (command: string, json: string) => string
  MonitorScripts?: (json: string) => string
  Load: (dll: string) => void
  Reset: () => void
  Sync: (components: string) => void
  Remove: (obj: string) => void
  Tick: (dt: number, time: number, frame: number) => void
  Late: () => void
  Event: (target: string, kind: string, other: string) => void
}
import type { Devices } from './input-axes'
export interface Inputs extends Devices {
  cursorLock?: CursorMode | null
  held: string[]
  taps: string[]
  pointer: number[]
  pad: number[]
  look: number[]
  rightStick: number[]
  clicks: string[]
  steps: number
  language: string
}
export type PlayerEvent =
  | { kind: 'log'; text: string; error?: boolean }
  | { kind: 'save'; key: string; value: number }
  | { kind: 'sound'; source: Entity }
  | { kind: 'stop'; id?: string; loopsOnly?: boolean }

export interface RemoteFrame {
  cursor?: CursorSnapshot | null
  playerPrefs?: string
  motion?: BodyMotion[]
  scene?: Scene
  pose?: Float64Array
  changed?: Array<[number, string, string, string, string, number, ModelMotion?, MaterialChanges?]>
  score: number
  health: number
  time: number
  frame: number
  status: 'playing' | 'won' | 'lost'
  message: string
  result: string
  variables: Map<string, number>
  events: PlayerEvent[]
  duration: number
}
