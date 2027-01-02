import { spawnSync } from 'node:child_process'
const desktop = process.argv.includes('--desktop')
const entries = [
  ['node_modules/typescript/bin/tsc', '--noEmit'],
  ['scripts/build.mjs'],
  ['scripts/test.mjs'],
  ['tests/input-actions.mjs', '--browser', ...(desktop ? ['--x64'] : [])],
  ['tests/game-pointer-csharp.mjs', ...(desktop ? ['--x64'] : [])],
  ['tests/axes-ui.mjs'],
  ['tests/shaders.mjs'],
  ['tests/web-culling.mjs'],
  ['tests/web-sprite-light.mjs'],
  ['tests/web-local-lights.mjs'],
  ['tests/web-spot-cone.mjs'],
  ['tests/web-universal-light.mjs'],
  ['tests/web-local-shadows.mjs'],
  ['tests/web-grid.mjs'],
  ['tests/web-terrain.mjs'],
  ['tests/skybox.mjs'],
  ['tests/skybox-ui.mjs'],
  ['tests/lod.mjs'],
  ['tests/camera-stack.mjs'],
  ['tests/web-camera-parent.mjs'],
  ['tests/studies.mjs'],
  ['tests/torque-player.mjs'],
  ['tests/pendulum-player.mjs'],
  ['tests/torque-editor.mjs'],
  ['tests/web-physics-authoring.mjs'],
  ['tests/cli.mjs', ...(desktop ? ['--desktop'] : [])],
  ...[
    'games',
    'routes',
    'orbit',
    'ui',
    'media',
    'hub',
    'hub-tags',
    'web-project-flows',
    'template-looks',
    'preview-templates',
    'workspace',
    'editor-panels',
    'inspector',
    'inspector-scroll',
    'web-transform-drag',
    'game-pointer',
    'game-pointer-shape',
    'camera-fields',
    'browsers',
    'overlays',
    'scene-camera',
    'web-orthographic',
    'web-follow',
    'web-selection-history',
    'web-selection-sets',
    'refinement',
    'multiselect',
    'csharp',
    'events-web',
    'events-ui',
    'ide-ui',
    'languages',
    'prefabs',
    'animation',
    'sprites',
    'materials',
    'visual',
    'manual',
  ].map((x) => ['tests/' + x + '.mjs']),
]
if (desktop) entries.push(['scripts/windows-checks.mjs'])
for (const cmd of entries) {
  console.log('\n> node ' + cmd.join(' '))
  const result = spawnSync(process.execPath, cmd, { stdio: 'inherit', windowsHide: true })
  if (result.status !== 0) process.exit(result.status ?? 1)
}
if (desktop) {
  const result = spawnSync(
    'powershell.exe',
    ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', 'scripts/test-windows.ps1'],
    { stdio: 'inherit', windowsHide: true },
  )
  if (result.status !== 0) process.exit(result.status ?? 1)
}
console.log('Verificação concluída.')
