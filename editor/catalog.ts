import {
  Box,
  Camera,
  Component,
  CodeXml,
  Gamepad2,
  Grid2X2,
  Layers,
  Lightbulb,
  Monitor,
  Route,
  Shapes,
  Sparkles,
  SquareDashed,
  Timer,
  Volume2,
  Workflow,
  Type,
  Image,
  Mountain,
  Circle,
  Cylinder,
  Cone,
  Donut,
  Diamond,
  Square,
  MousePointer2,
  Clapperboard,
  UserRound,
  Package,
} from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { Entity, Shape, Component as Key, Mode, Vec } from '../engine/model'
import { entity } from '../engine/model'
import type { Catalog } from './scene-tools'
import { applyPatch } from './scene-tools'
declare const SOMNIUM_CATALOG: Catalog
export const componentNames: Record<Key, [string, LucideIcon]> = {
  behavior: ['Extensão', Component],
  mesh: ['Aparência', Shapes],
  collider: ['Física e colisão', SquareDashed],
  controller: ['Controle do jogador', Gamepad2],
  camera: ['Câmera', Camera],
  light: ['Luz', Lightbulb],
  sound: ['Áudio', Volume2],
  script: ['Script Lua', CodeXml],
  rules: ['Eventos', Workflow],
  animator: ['Animação', Clapperboard],
  particles: ['Partículas', Sparkles],
  agent: ['Navegação', Route],
  ui: ['Interface', Monitor],
  tiles: ['Mapa de blocos', Grid2X2],
  terrain: ['Terreno', Mountain],
}
export const shapeNames: Record<Shape, [string, LucideIcon]> = {
  box: ['Cubo', Box],
  sphere: ['Esfera', Circle],
  capsule: ['Cápsula', UserRound],
  cylinder: ['Cilindro', Cylinder],
  cone: ['Cone', Cone],
  torus: ['Anel', Donut],
  crystal: ['Cristal', Diamond],
  plane: ['Retângulo', Square],
  circle: ['Círculo', Circle],
  sprite: ['Sprite', Image],
  model: ['Modelo GLB', Package],
  terrain: ['Terreno', Mountain],
  text: ['Texto', Type],
}
export const createList = {
  Objetos: ['empty', 'player', 'camera', 'light', 'particles', 'sound'],
  'Arte 2D': ['sprite', 'global2d', 'spot2d', 'plane', 'circle', 'text', 'tiles'],
  'Formas 3D': [
    'box',
    'sphere',
    'cylinder',
    'cone',
    'torus',
    'capsule',
    'crystal',
    'ground',
    'model',
    'terrain',
  ],
  Interface: ['label', 'button', 'bar', 'image'],
}
export const createNames: Record<string, [string, LucideIcon]> = {
  ...componentNames,
  ...shapeNames,
  empty: ['Objeto vazio', Component],
  global2d: ['Luz global 2D', Lightbulb],
  spot2d: ['Luz local 2D', Lightbulb],
  player: ['Jogador', Gamepad2],
  ground: ['Chão', Layers],
  label: ['Rótulo', Type],
  button: ['Botão', MousePointer2],
  bar: ['Barra', Timer],
  image: ['Imagem', Image],
}
export function glyph(e: Entity) {
  return e.controller
    ? Gamepad2
    : e.camera
      ? Camera
      : e.light
        ? Lightbulb
        : e.ui
          ? Monitor
          : e.tiles
            ? Grid2X2
            : e.prefab
              ? Package
              : e.mesh
                ? shapeNames[e.mesh.shape][1]
                : e.sound
                  ? Volume2
                  : e.particles
                    ? Sparkles
                    : e.script
                      ? CodeXml
                      : Component
}
export function createObject(type: string, mode: Mode, pos?: Vec, catalog = SOMNIUM_CATALOG) {
  const recipe = catalog[mode][type]
  if (!recipe) throw Error('Objeto ausente no catálogo do editor · ' + type)
  const e = entity(createNames[type][0])
  applyPatch(e, structuredClone(recipe))
  if (pos) e.position = pos
  return e
}
