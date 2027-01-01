// SPDX-License-Identifier: MIT
import assert from 'node:assert/strict'
import { readFileSync, mkdirSync } from 'node:fs'
import { browser, file, watch } from './browser.mjs'

const dir = 'reports/torque'
mkdirSync(dir, { recursive: true })
const b = await browser()
async function inspect(input) {
  const page = await b.newPage({ viewport: { width: 1366, height: 800 } })
  const check = watch(page)
  await page.context().setOffline(true)
  await page.goto(file(process.argv[2] ?? 'dist/index.html'))
  await page.locator('.hub input[type=file]').setInputFiles(input)
  await page.locator('.hierarchy').getByText('Rotor 0', { exact: true }).first().click()
  const physics = page.locator('.inspector .physics-fields')
  const field = (name) => physics.getByLabel(name, { exact: true })
  return { page, check, physics, field }
}
try {
  for (const mode of ['2D', '3D']) {
    const flat = mode === '2D'
    const source = JSON.parse(readFileSync('build/studies/torque.somnium', 'utf8'))
    const s = source.scenes[0]
    s.mode = mode
    source.scripts = []
    s.entities = s.entities.filter((e) => e.name === 'Rotor 0' || e.camera)
    const rotor = s.entities.find((e) => e.name === 'Rotor 0')
    rotor.collider.rotationLocks = 0
    rotor.collider.locks = 0
    rotor.collider.offset = [0, 0, flat ? 7 : 0]
    rotor.collider.velocity = [0, 0, flat ? 3 : 0]
    rotor.collider.joint = {
      kind: 'spring',
      target: '',
      anchor: [0, 0, 0],
      distance: 2,
      stiffness: 1,
      damper: 1,
      connected: false,
    }
    const { page, check, physics, field } = await inspect({
      name: 'Rotor.somnium',
      mimeType: 'application/json',
      buffer: Buffer.from(JSON.stringify(source)),
    })
    const click = (name) => page.getByRole('button', { name, exact: true }).first().click()
    const fold = (name) => physics.getByText(name, { exact: true }).click()
    const value = async (name, n) => assert.equal(Number(await field(name).inputValue()), n, name)
    const absent = async (...labels) => {
      for (const label of labels) assert.equal(await field(label).count(), 0, label)
    }
    const set = async (name, value) => {
      await field(name).fill(String(value))
      await field(name).blur()
    }
    await physics.getByText(flat ? 'Rigidbody2D' : 'Rigidbody', { exact: true }).waitFor()
    await physics.getByText(flat ? 'CircleCollider2D' : 'SphereCollider', { exact: true }).waitFor()
    assert.equal(await physics.locator('input[value="[object Object]"]').count(), 0)
    await value('Amortecimento linear', 0)
    await absent('Densidade (kg/m²)')
    if (flat) {
      await absent('Limitar velocidade', 'Velocidade máx. (m/s)')
      assert.ok(await field('Simulado').isChecked())
      assert.ok(!(await field('Massa automática').isChecked()))
      await set('Massa (kg)', 5.5)
      await field('Massa automática').check()
      await absent('Massa (kg)')
      await value('Densidade (kg/m²)', 1)
      const kilograms = async () =>
        Number((await field('Massa calculada').innerText()).split(' ')[0].replaceAll('.', '').replace(',', '.'))
      const initial = await kilograms()
      assert.ok(initial > 0)
      await set('Densidade (kg/m²)', 2)
      assert.ok(Math.abs((await kilograms()) / initial - 2) < 0.00002)
      await set('Densidade (kg/m²)', 0)
      assert.match(await field('Massa calculada').innerText(), /^1 kg/)
      await set('Densidade (kg/m²)', 2.75)
      await field('Massa automática').uncheck()
      await value('Massa (kg)', 5.5)
      await absent('Densidade (kg/m²)')
      await field('Massa automática').check()
      await value('Densidade (kg/m²)', 2.75)
      await value('Fator de gravidade', 0)
      await absent('Usar gravidade', 'Cinemático', 'Velocidade (m/s) Z', 'Deslocamento Z')
      await field('Tipo de corpo').selectOption('kinematic')
      assert.equal(await field('Giro Z (°/s)').count(), 1)
    } else {
      await absent('Simulado', 'Massa automática')
      assert.equal(await field('Usar gravidade').isChecked(), false)
      await field('Usar gravidade').check()
      await value('Fator de gravidade', 1)
      await field('Fator de gravidade').fill('')
      await field('Fator de gravidade').pressSequentially('0.25')
      await field('Fator de gravidade').blur()
      await field('Usar gravidade').uncheck()
      await absent('Fator de gravidade')
      await field('Usar gravidade').check()
      await value('Fator de gravidade', 0.25)
      await field('Cinemático').check()
      await absent('Giro (°/s) Z', 'Travar rotação Z', 'Usar gravidade', 'Limitar velocidade')
    }
    await absent(
      'Massa (kg)',
      'Amortecimento angular',
      'Amortecimento linear',
      'Inércia automática',
      'Massa automática',
      'Densidade (kg/m²)',
    )
    assert.equal(await field('Travar posição X').count(), 1)
    if (flat) await field('Tipo de corpo').selectOption('static')
    else await click('Remover corpo e manter colisor')
    await absent('Travar posição X', 'Travar rotação Z', 'Interpolação do corpo', 'Velocidade (m/s) X')
    await value('Raio', 1.5)
    if (flat) {
      await field('Simulado').uncheck()
      await click('Desfazer (Ctrl + Z)')
      assert.ok(await field('Simulado').isChecked())
      await click('Refazer (Ctrl + Y)')
      assert.ok(!(await field('Simulado').isChecked()))
    }
    await field('Detecção de colisão').selectOption('continuous')
    await field('Tipo de corpo').selectOption('dynamic')
    await value('Fator de gravidade', flat ? 1 : 0.25)
    if (flat) {
      assert.ok(!(await field('Simulado').isChecked()))
      await value('Densidade (kg/m²)', 2.75)
    }
    assert.equal(await field('Detecção de colisão').inputValue(), 'continuous')
    await set('Amortecimento linear', 0.4)
    await field('Interpolação do corpo').selectOption('extrapolate')
    await fold('Movimento inicial')
    await set('Velocidade (m/s) X', -2)
    await set(flat ? 'Giro Z (°/s)' : 'Giro (°/s) Z', -180)
    await set('Amortecimento angular', 0.75)
    await field('Travar posição X').check()
    await field('Travar posição Y').check()
    await click('Desfazer (Ctrl + Z)')
    assert.ok(await field('Travar posição X').isChecked())
    assert.ok(!(await field('Travar posição Y').isChecked()))
    await field('Travar rotação Z').check()
    if (flat) await fold('Centro de massa e inércia')
    await field('Centro de massa automático').uncheck()
    await set('Centro de massa X', 0.25)
    await field('Inércia automática').uncheck()
    if (flat) {
      await set('Inércia Z (kg·m²)', 4)
      await absent('Travar posição Z', 'Travar rotação X', 'Centro de massa Z', 'Eixos do tensor (°) X')
    } else {
      await set('Giro (°/s) X', 90)
      assert.ok(!(await field('Limitar velocidade').isChecked()))
      await field('Limitar velocidade').check()
      await value('Velocidade máx. (m/s)', 100)
      await set('Velocidade máx. (m/s)', 0)
      await field('Limitar velocidade').uncheck()
      await absent('Velocidade máx. (m/s)')
      await click('Desfazer (Ctrl + Z)')
      await value('Velocidade máx. (m/s)', 0)
      await set('Giro máx. (°/s)', 360)
      await set('Tensor (kg·m²) Z', 3000000)
      await set('Eixos do tensor (°) Y', 30)
    }
    await field('Inércia automática').check()
    await absent('Tensor (kg·m²) Z', 'Inércia Z (kg·m²)', 'Eixos do tensor (°) Y')
    await click('Desfazer (Ctrl + Z)')
    if (flat) await value('Inércia Z (kg·m²)', 4)
    else await value('Eixos do tensor (°) Y', 30)
    await physics.evaluate((el) => el.closest('.fold').scrollIntoView({ block: 'start' }))
    await page.screenshot({ path: dir + '/corpo-' + mode + '.png' })
    await set(flat ? 'Deslocamento X' : 'Centro X', 0.5)
    await set('Raio', 0.75)
    await field('Forma do colisor').selectOption('box')
    await absent('Direção', 'Raio', 'Altura')
    await value('Tamanho X', 1.5)
    await value('Tamanho Y', 1.5)
    if (flat) await absent('Tamanho Z')
    else await value('Tamanho Z', 1.5)
    await field('Forma do colisor').selectOption('capsule')
    if (flat) {
      await absent('Raio', 'Altura')
      assert.equal(await field('Direção').locator('option').count(), 2)
      await set('Tamanho Y', 4)
    } else {
      await set('Altura', 4)
      await value('Raio', 0.75)
    }
    await field('Direção').selectOption('x')
    await click('Desfazer (Ctrl + Z)')
    assert.equal(await field('Direção').inputValue(), 'y')
    await click('Refazer (Ctrl + Y)')
    assert.equal(await field('Direção').inputValue(), 'x')
    if (flat) await value('Tamanho Y', 4)
    else await value('Altura', 4)
    await field('Sensor').check()
    if (flat) assert.match(await field('Massa calculada').innerText(), /^1 kg/)
    await absent('Atrito', 'Restituição', 'Densidade (kg/m²)')
    await field('Sensor').uncheck()
    if (flat) await value('Densidade (kg/m²)', 2.75)
    await fold('Material físico')
    await set('Atrito', 0.65)
    await field('Ajustar Atrito').press('ArrowRight')
    await value('Atrito', 0.7)
    await set('Atrito', 0.65)
    await set('Restituição', 0.5)
    await field('Ajustar Restituição').press('ArrowLeft')
    await value('Restituição', 0.45)
    await set('Restituição', 0.5)
    await field('Combinar atrito').selectOption('maximum')
    await fold('Camadas')
    assert.ok(await field('Camada física 0').isDisabled())
    await click('Camada física 3')
    await click('Máscara 0')
    await value('Camada física', 9)
    await value('Máscara', 65534)
    assert.ok(await physics.evaluate((el) => el.scrollWidth <= el.clientWidth))
    await page.screenshot({ path: dir + '/colisor-' + mode + '.png' })
    const width = page.getByRole('separator', { name: 'Largura do inspetor' })
    for (let i = 0; i < 4; i++) await width.press('Shift+ArrowRight')
    assert.ok(await physics.evaluate((el) => el.scrollWidth <= el.clientWidth))
    await width.press('Home')
    await click('Exportar')
    await page.getByText('Projeto editável', { exact: true }).click()
    const download = page.waitForEvent('download')
    await click('Exportar projeto')
    const saved = dir + '/Rotor-' + mode + '.somnium'
    await (await download).saveAs(saved)
    const p = JSON.parse(readFileSync(saved, 'utf8'))
    const c = p.scenes[0].entities.find((e) => e.id === rotor.id).collider
    assert.deepEqual(c.joint, rotor.collider.joint)
    assert.equal(c.type, 'dynamic')
    assert.equal(c.shape, 'capsule')
    assert.equal(c.capsuleAxis, 'x')
    assert.deepEqual(c.size, flat ? [1.5, 4, 3] : [4, 1.5, 1.5])
    assert.deepEqual(c.offset, [0.5, 0, flat ? 7 : 0])
    assert.deepEqual(c.velocity, [-2, 0, flat ? 3 : 0])
    assert.equal(c.gravity, flat ? 1 : 0.25)
    assert.equal(c.drag, 0.4)
    assert.equal(c.friction, 0.65)
    assert.equal(c.bounce, 0.5)
    assert.equal(c.frictionCombine, 'maximum')
    assert.equal(c.layer, 9)
    assert.equal(c.mask, 65534)
    assert.equal(c.continuous, true)
    assert.equal(c.interpolation, 'extrapolate')
    assert.deepEqual(c.angularVelocity, [flat ? 0 : Math.PI / 2, 0, -Math.PI])
    assert.equal(c.angularDamping, 0.75)
    assert.equal(c.maxLinearVelocity, flat ? undefined : 0)
    assert.equal(c.locks, 1)
    assert.equal(c.rotationLocks, 4)
    assert.deepEqual(c.centerOfMass, [0.25, 0, 0])
    assert.deepEqual(c.inertiaTensor, flat ? [0, 0, 4] : [1, 1, 3000000])
    if (flat) {
      assert.equal(c.simulated, false)
      assert.equal(c.useAutoMass, true)
      assert.equal(c.mass, 5.5)
      assert.equal(c.density, 2.75)
    } else {
      assert.equal(c.simulated, undefined)
      assert.equal(c.useAutoMass, undefined)
      assert.equal(c.density, undefined)
      assert.equal(c.maxAngularVelocity, 2 * Math.PI)
      assert.deepEqual(c.inertiaTensorRotation, [0, 30, 0])
    }
    check()
    await page.close()
    const reopened = await inspect(saved)
    assert.equal(await reopened.field('Direção').inputValue(), 'x')
    assert.equal(await reopened.field('Detecção de colisão').inputValue(), 'continuous')
    assert.ok(await reopened.field('Travar rotação Z').isChecked())
    if (flat) {
      assert.ok(!(await reopened.field('Simulado').isChecked()))
      assert.ok(await reopened.field('Massa automática').isChecked())
      assert.equal(Number(await reopened.field('Densidade (kg/m²)').inputValue()), 2.75)
      await reopened.field('Massa automática').uncheck()
      assert.equal(Number(await reopened.field('Massa (kg)').inputValue()), 5.5)
    } else {
      assert.equal(Number(await reopened.field('Fator de gravidade').inputValue()), 0.25)
      assert.ok(await reopened.field('Limitar velocidade').isChecked())
      assert.equal(await reopened.field('Velocidade máx. (m/s)').inputValue(), '0')
      assert.equal(Number(await reopened.field('Tensor (kg·m²) Z').inputValue()), 3000000)
    }
    reopened.check()
    await reopened.page.close()
    console.log('OK · Inspetor, desfazer, exportação e reimportação em ' + mode)
  }
} finally {
  await b.close()
}
