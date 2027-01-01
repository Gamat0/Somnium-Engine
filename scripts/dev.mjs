import http from 'node:http'
import { spawn } from 'node:child_process'
import { watch, createReadStream, existsSync } from 'node:fs'

const port = Number(process.env.PORT) || 4179
let busy = false,
  again = false,
  timer
function rebuild() {
  if (busy) {
    again = true
    return
  }
  busy = true
  const task = spawn(process.execPath, ['scripts/build.mjs', '--dev'], {
    stdio: 'inherit',
    windowsHide: true,
  })
  task.on('exit', (code) => {
    busy = false
    if (!code)
      console.log('Atualizado em http://127.0.0.1:' + port + ' • Salve o projeto e recarregue a página.')
    if (again) {
      again = false
      rebuild()
    }
  })
}
for (const root of [
  'editor',
  'engine',
  'shaders',
  'player',
  'docs',
  'art',
  'extensions',
  'art/brand',
  'art/boreal',
  'art/orbit',
  'art/components',
  'scripts',
  'licenses',
]) {
  watch(root, () => {
    clearTimeout(timer)
    timer = setTimeout(rebuild, 300)
  })
}
const server = http.createServer((req, res) => {
  if (!['/', '/index.html', '/Manual.html'].includes(req.url)) {
    res.writeHead(404).end()
    return
  }
  const file = req.url === '/Manual.html' ? 'dist/Manual.html' : 'dist/index.html'
  if (!existsSync(file)) {
    res.writeHead(503).end('Compilando...')
    return
  }
  res.writeHead(200, { 'Content-Type': 'text/html; charset=UTF-8', 'Cache-Control': 'no-store' })
  createReadStream(file).pipe(res)
})
server.listen(port, '127.0.0.1', rebuild)
