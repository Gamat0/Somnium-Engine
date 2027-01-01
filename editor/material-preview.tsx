// SPDX-License-Identifier: MIT
import { memo, useEffect, useRef } from 'react'
import type { Asset, Material } from '../engine/model'

type Surface = Pick<Material, 'color' | 'emission' | 'unlit' | 'roughness' | 'metalness' | 'opacity' | 'tile'>
const rgb = (color: string) => [1, 3, 5].map((i) => (parseInt(color.slice(i, i + 2), 16) / 255) ** 2.2)
const wrap = (v: number) => v - Math.floor(v)

// Luz de estúdio em uma esfera. Um canvas 2D por miniatura visível evita
// criar contextos WebGL adicionais para cada arquivo do projeto.
function render(canvas: HTMLCanvasElement, m: Surface, image?: HTMLImageElement) {
  const ctx = canvas.getContext('2d')!
  const n = canvas.width,
    buffer = ctx.createImageData(n, n)
  const c = rgb(m.color),
    emission = rgb(m.emission),
    rough = m.roughness,
    metal = m.metalness
  let pixels: Uint8ClampedArray | undefined
  if (image) {
    const temp = document.createElement('canvas')
    temp.width = temp.height = 256
    const context = temp.getContext('2d')!
    context.drawImage(image, 0, 0, 256, 256)
    pixels = context.getImageData(0, 0, 256, 256).data
  }
  for (let j = 0; j < n; j++)
    for (let i = 0; i < n; i++) {
      const x = ((i + 0.5) * 2) / n - 1,
        y = 1 - ((j + 0.5) * 2) / n,
        r = x * x + y * y
      if (r >= 1) continue
      const z = Math.sqrt(1 - r)
      const u = Math.floor(256 * wrap((0.5 + Math.atan2(x, z) / (2 * Math.PI)) * m.tile))
      const v = Math.floor(256 * wrap((0.5 - Math.asin(y) / Math.PI) * m.tile))
      const uv = 4 * (v * 256 + u),
        offset = 4 * (j * n + i)
      const key = Math.max(0, -0.55 * x + 0.73 * y + 0.4 * z)
      const rim = Math.max(0, 0.8 * x + 0.28 * y - 0.5 * z)
      const highlight = Math.max(0, -0.33 * x + 0.435 * y + 0.837 * z) ** (4 + 420 * (1 - rough) ** 4)
      const environment = 0.12 + 0.55 * Math.max(0, 2 * y * z) + 0.9 * rim ** 3
      for (let k = 0; k < 3; k++) {
        const base = c[k] * (pixels ? (pixels[uv + k] / 255) ** 2.2 : 1)
        const diff = base * (0.18 + 0.12 * y + 0.98 * key + 0.3 * rim) * (1 - metal)
        const spec = (0.05 * (1 - metal) + metal * base) * (environment + highlight * (8 - 7.5 * rough))
        const linear = m.unlit ? base : diff + spec + emission[k] + (1 - z) ** 4 * 0.16
        buffer.data[offset + k] = 255 * Math.max(0, linear) ** (1 / 2.2)
      }
      buffer.data[offset + 3] = (pixels ? pixels[uv + 3] : 255) * m.opacity * Math.min(1, ((1 - r) * n) / 4)
    }
  ctx.putImageData(buffer, 0, 0)
}
export const MaterialPreview = memo(function MaterialPreview({
  value,
  image,
  size = 96,
}: {
  value: Surface
  image?: Asset
  size?: number
}) {
  const ref = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = ref.current!
    let frame = 0,
      stopped = false
    const draw = (img?: HTMLImageElement) => {
      if (!stopped) frame = requestAnimationFrame(() => render(canvas, value, img))
    }
    const observer = new IntersectionObserver((entries) => {
      if (!entries.some((e) => e.isIntersecting)) return
      observer.disconnect()
      if (image?.kind === 'image') {
        const img = new Image()
        img.onload = () => draw(img)
        img.onerror = () => draw()
        img.src = image.data
      } else draw()
    })
    observer.observe(canvas)
    return () => {
      stopped = true
      observer.disconnect()
      cancelAnimationFrame(frame)
    }
  }, [value, image, size])
  return (
    <canvas
      ref={ref}
      width={size}
      height={size}
      className={'material-ball' + (value.opacity < 1 ? ' translucent' : '')}
      aria-hidden="true"
    />
  )
})
