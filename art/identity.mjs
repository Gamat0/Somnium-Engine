// Só uma compilação local explícita pode incorporar a prévia particular.
import fs from 'node:fs'
import { Resvg } from '@resvg/resvg-js'
import { horizon } from './horizon.mjs'

const preview = 'art/brand/SOMNIUM.png'
export const localArt =
  process.env.SOMNIUM_BRAND === '1' && process.env.SOMNIUM_PUBLIC !== '1' && fs.existsSync(preview)

const image = localArt ? fs.readFileSync(preview) : new Resvg(horizon()).render().asPng()
fs.mkdirSync('build/art', { recursive: true })
fs.writeFileSync('build/art/identity.png', image)
