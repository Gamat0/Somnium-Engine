// SPDX-License-Identifier: MIT
import { useEffect, useRef } from 'react'
import * as T from 'three'
import type { Entity } from '../engine/model'
import { terrain } from '../engine/stage'

export type TerrainTool = 'orbit' | 'raise' | 'lower' | 'smooth' | 'level' | 'layer' | 'hole'
type Props = {
  entity: Entity
  tool: TerrainTool
  radius: number
  top: boolean
  wire: boolean
  reset: number
  stroke: (x: number, z: number, reverse: boolean, gesture: number) => void
}

// A malha vem do mesmo caminho usado pela Cena e pelo Player, incluindo recortes e pintura.
export function TerrainPreview(props: Props) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const latest = useRef(props)
  latest.current = props
  const update = useRef<() => void>(() => {})
  useEffect(() => {
    const node = canvas.current!
    const renderer = new T.WebGLRenderer({ canvas: node, antialias: true, alpha: true })
    renderer.setPixelRatio(Math.min(1.5, window.devicePixelRatio))
    const scene = new T.Scene(),
      camera = new T.OrthographicCamera(-1, 1, 1, -1, 0.001, 100)
    const sun = new T.DirectionalLight(0xfff4dc, 2.25)
    sun.position.set(-4, 5, 3)
    const material = new T.MeshStandardMaterial({ vertexColors: true, roughness: 1 })
    const mesh = new T.Mesh(new T.BufferGeometry(), material)
    const grid = new T.GridHelper(5, 50, 0x52616a, 0x41474c)
    grid.position.y = -0.004
    const outline = new T.LineLoop(
      new T.BufferGeometry().setAttribute('position', new T.BufferAttribute(new Float32Array(96 * 3), 3)),
      new T.LineBasicMaterial({ color: 0xf9fbff, depthTest: false }),
    )
    outline.renderOrder = 4
    outline.frustumCulled = false
    outline.visible = false
    scene.add(new T.HemisphereLight(0xe1efff, 0x82756a, 1.3), sun, mesh, grid, outline)
    const ray = new T.Raycaster(),
      floor = new T.Plane(new T.Vector3(0, 1, 0), 0)
    let yaw = -0.56,
      pitch = 0.69,
      zoom = 1,
      height = 0,
      width = 1,
      depth = 1
    let active: number | undefined,
      rotating = false,
      px = 0,
      py = 0,
      gesture = 0,
      request = 0,
      previous: Entity | undefined
    let reset = 0,
      cursor: T.Vector3 | null = null
    function ring() {
      const { entity, tool, radius } = latest.current
      outline.visible = !!cursor && !rotating && tool !== 'orbit'
      if (!cursor || !outline.visible) return
      const pos = outline.geometry.getAttribute('position')
      const { detail: n, heights: h } = entity.terrain!
      const size = radius * Math.min(width, depth)
      for (let i = 0; i < pos.count; i++) {
        const a = (i * 2 * Math.PI) / pos.count
        const x = cursor.x + size * Math.cos(a),
          z = cursor.z + size * Math.sin(a)
        const u = T.MathUtils.clamp(x / width + 0.5, 0, 1) * n,
          v = T.MathUtils.clamp(z / depth + 0.5, 0, 1) * n
        const ax = Math.min(n - 1, Math.floor(u)),
          az = Math.min(n - 1, Math.floor(v)),
          j = ax + az * (n + 1)
        const low = T.MathUtils.lerp(h![j], h![j + 1], u - ax),
          high = T.MathUtils.lerp(h![j + n + 1], h![j + n + 2], u - ax)
        pos.setXYZ(i, x, T.MathUtils.lerp(low, high, v - az) * height, z)
      }
      pos.needsUpdate = true
    }
    function draw() {
      request = 0
      const { entity, top, wire } = latest.current
      if (reset !== latest.current.reset) {
        reset = latest.current.reset
        yaw = -0.56
        pitch = 0.69
        zoom = 1
      }
      if (previous !== entity) {
        previous = entity
        const scale = Math.max(entity.scale[0], entity.scale[2], entity.terrain!.height, 0.001)
        width = entity.scale[0] / scale
        depth = entity.scale[2] / scale
        height = entity.terrain!.height / scale
        mesh.geometry.dispose()
        mesh.geometry = terrain(entity)
        mesh.scale.set(width, 1 / scale, depth)
        mesh.updateMatrixWorld()
      }
      material.wireframe = wire
      const w = Math.max(1, node.clientWidth),
        h = Math.max(1, node.clientHeight)
      if (
        renderer.domElement.width !== Math.floor(w * renderer.getPixelRatio()) ||
        renderer.domElement.height !== Math.floor(h * renderer.getPixelRatio())
      )
        renderer.setSize(w, h, false)
      const aspect = w / h
      const half =
        (top ? Math.max(depth, width / aspect) * 0.58 : Math.max(0.61, 0.78 / aspect, 0.46 + height * 0.38)) /
        zoom
      camera.top = half
      camera.bottom = -half
      camera.left = -half * aspect
      camera.right = half * aspect
      camera.updateProjectionMatrix()
      const aim = height * 0.33
      if (top) {
        camera.up.set(0, 0, -1)
        camera.position.set(0, 4, 0)
      } else {
        camera.up.set(0, 1, 0)
        camera.position.set(
          4 * Math.cos(pitch) * Math.sin(yaw),
          aim + 4 * Math.sin(pitch),
          4 * Math.cos(pitch) * Math.cos(yaw),
        )
      }
      camera.lookAt(0, aim, 0)
      ring()
      renderer.render(scene, camera)
    }
    const schedule = () => {
      if (!request) request = requestAnimationFrame(draw)
    }
    update.current = schedule
    const observer = new ResizeObserver(schedule)
    observer.observe(node)
    const events = new AbortController(),
      opts = { signal: events.signal }
    function point(e: PointerEvent) {
      const bounds = node.getBoundingClientRect()
      ray.setFromCamera(
        new T.Vector2(
          ((e.clientX - bounds.left) / bounds.width) * 2 - 1,
          1 - ((e.clientY - bounds.top) / bounds.height) * 2,
        ),
        camera,
      )
      cursor = ray.intersectObject(mesh, false)[0]?.point ?? ray.ray.intersectPlane(floor, new T.Vector3())
      if (cursor && (Math.abs(cursor.x) > width / 2 || Math.abs(cursor.z) > depth / 2)) cursor = null
      if (cursor && active === e.pointerId)
        latest.current.stroke(cursor.x / width + 0.5, cursor.z / depth + 0.5, e.shiftKey, gesture)
      schedule()
    }
    node.addEventListener(
      'pointerdown',
      (e) => {
        if (active !== undefined) return
        e.preventDefault()
        node.focus({ preventScroll: true })
        node.setPointerCapture(e.pointerId)
        active = e.pointerId
        rotating = latest.current.tool === 'orbit' || e.button !== 0 || e.altKey
        px = e.clientX
        py = e.clientY
        gesture++
        if (!rotating) point(e)
      },
      opts,
    )
    node.addEventListener(
      'pointermove',
      (e) => {
        if (active !== undefined && active !== e.pointerId) return
        if (rotating) {
          yaw -= (e.clientX - px) * 0.009
          pitch = T.MathUtils.clamp(pitch + (e.clientY - py) * 0.008, 0.08, 1.55)
          px = e.clientX
          py = e.clientY
          schedule()
        } else if (latest.current.tool !== 'orbit') point(e)
      },
      opts,
    )
    function end() {
      if (active !== undefined && node.hasPointerCapture(active)) node.releasePointerCapture(active)
      active = undefined
      rotating = false
      schedule()
    }
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture'])
      node.addEventListener(type, end, opts)
    window.addEventListener('blur', end, opts)
    node.addEventListener(
      'pointerleave',
      () => {
        cursor = null
        schedule()
      },
      opts,
    )
    node.addEventListener('contextmenu', (e) => e.preventDefault(), opts)
    node.addEventListener(
      'wheel',
      (e) => {
        e.preventDefault()
        zoom = T.MathUtils.clamp(zoom * Math.exp(-e.deltaY * 0.001), 0.3, 6)
        schedule()
      },
      { ...opts, passive: false },
    )
    schedule()
    return () => {
      events.abort()
      observer.disconnect()
      cancelAnimationFrame(request)
      for (const item of [mesh, grid, outline]) {
        item.geometry.dispose()
        item.material.dispose()
      }
      renderer.dispose()
      renderer.forceContextLoss()
    }
  }, [])
  useEffect(
    () => update.current(),
    [props.entity, props.wire, props.top, props.reset, props.tool, props.radius],
  )
  return <canvas ref={canvas} aria-label="Prévia do terreno" tabIndex={0} data-tool={props.tool} />
}
