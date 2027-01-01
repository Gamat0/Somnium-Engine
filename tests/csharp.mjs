import assert from 'node:assert/strict'
import fs from 'node:fs'
import { browser, file, freeMouse, watch, shot } from './browser.mjs'
const b = await browser()
const pg = await b.newPage({ viewport: { width: 1440, height: 915 }, acceptDownloads: true })
const check = watch(pg)
const btn = (name) => pg.getByRole('button', { name, exact: true }).first()
const click = (name) => btn(name).click()
const field = (name) => pg.getByLabel(name, { exact: true }).first()
const fill = async (name, text) => {
  await field(name).fill(String(text))
  await field(name).blur()
}
const source = `using Somnium;

public class Farol : SomniumBehaviour
{
    [Header("Movimento")]
    [Range(0, 300)] public float velocidade = 50f;
    [SerializeField] private Vector3 eixo = Vector3.up;
    public bool aceso = true;
    public string sinal = "Aceso";
    [Space(12), TextArea(2, 4)] public string texto = "Frase";
    [Multiline] public string notas = "";
    public int contador = 2;
    public double precisao = 0.1234567890123;
    [HideInInspector] public int oculto = 5;
    public GameObject destino;

    void Start()
    {
        if (contador != 16777217 || precisao != 1234567.123456789 || notas.Length != 2049 || oculto != 5)
            Game.Show("Campo serializado divergente", 30);
        else if (aceso) Game.Show(sinal + " " + velocidade, 30);
    }

    void Update()
    {
        transform.Rotate(eixo * velocidade * Time.deltaTime);
        if (Input.GetKeyDown(KeyCode.Space)) Game.Win("C# funciona");
    }
}`
let during = 'Abrir'
try {
  await pg.context().setOffline(true)
  pg.on('console', (e) => {
    if (e.type() === 'warning') console.log('aviso', e.text().slice(0, 115))
  })
  await freeMouse(pg)
  await pg.goto(file('dist/index.html'))
  await click('Novo projeto')
  await pg.locator('.creator nav button').filter({ hasText: 'Cena 3D' }).click()
  await fill('Nome do projeto', 'Jogo C#')
  await click('Criar projeto')
  await pg.locator('.studio').waitFor()
  await pg.keyboard.press('Control+Shift+a')
  await pg.getByRole('dialog').getByRole('button', { name: 'Cubo', exact: true }).click()
  during = 'Componente'
  await click('Adicionar componente')
  await click('Novo script C#')
  await fill('Nome da classe', 'Farol')
  await click('Criar e adicionar')
  await field('Código C#').waitFor()
  console.log('Script criado')
  during = 'Compilar'
  await field('Código C#').fill(source)
  await pg.locator('.cs-property').filter({ hasText: 'Velocidade' }).first().waitFor({ timeout: 50000 })
  await fill('Velocidade', 135)
  const area = pg.locator('.cs-area textarea[wrap=soft]')
  const notes = pg.locator('.cs-multiline textarea[wrap=off]')
  assert.equal(await area.inputValue(), 'Frase')
  assert.equal(await notes.getAttribute('rows'), '3')
  const height = (await area.boundingBox()).height
  await area.fill('Uma\nDuas\nTrês\nQuatro\nCinco')
  await area.press('Control+Enter')
  assert.ok((await area.boundingBox()).height > height)
  await notes.fill('Cancelar\nRascunho')
  await notes.press('Escape')
  assert.equal(await notes.inputValue(), '')
  assert.equal(await field('Precisao').inputValue(), '0.1234567890123')
  assert.equal(await field('Oculto').count(), 0)
  await fill('Contador', 1500000)
  assert.equal(await field('Contador').inputValue(), '1500000')
  await fill('Contador', 16777217)
  await fill('Contador', 2147483648)
  assert.equal(await field('Contador').inputValue(), '16777217')
  await fill('Contador', 16777217)
  await fill('Precisao', '1234567.123456789')
  assert.equal(await field('Precisao').inputValue(), '1234567.123456789')
  await notes.fill('á'.repeat(2049))
  await notes.blur()
  assert.equal((await notes.inputValue()).length, 2049)
  await pg.locator('.inspector').evaluate((e) => e.scrollTo(0, e.scrollHeight))
  await shot(pg, 'csharp')
  console.log('Reflexão de campos OK')
  await field('Código C#').fill(source.replace('50f;', ';'))
  await click('Compilar')
  await pg.locator('.cs-diagnostic').waitFor()
  assert.match(await pg.locator('.cs-diagnostic').textContent(), /CS\d{4}/)
  await shot(pg, 'csharp-error')
  await click('Console')
  await pg
    .getByTitle(/Ir a Farol\.cs na linha/)
    .first()
    .click()
  await field('Código C#').waitFor()
  assert.ok(await field('Código C#').evaluate((e) => e === document.activeElement))
  await field('Código C#').fill(source)
  await click('Compilar')
  await pg.getByText('Compilado', { exact: true }).first().waitFor()
  during = 'Simular'
  await click('Jogar (F5)')
  await pg.locator('.sn-game').waitFor()
  await pg.locator('.sn-prompt').filter({ hasText: 'Aceso 135' }).waitFor()
  await shot(pg, 'csharp-playing')
  await pg.keyboard.press('Space')
  await pg.locator('.sn-result strong').filter({ hasText: 'C# funciona' }).waitFor()
  await click('Parar (F5)')
  console.log('Inspetor, atualização e entrada real OK')
  await pg.keyboard.press('Control+s')
  await pg.waitForFunction(() => document.querySelector('.statusbar')?.textContent.includes('VerificarSalvo'))
  during = 'Exportar'
  await click('Exportar')
  const download = pg.waitForEvent('download')
  await click('Exportar jogo')
  await (await download).saveAs('build/csharp.html')
  await click('Concluir')
  const html = fs.readFileSync('build/csharp.html', 'utf8')
  assert.ok(!html.includes('public class Farol') && !html.includes('id="somnium-compiler"'))
  assert.ok(html.includes('id="somnium-runtime"'))
  await pg.goto(file('build/csharp.html'))
  await pg.locator('.sn-prompt').filter({ hasText: 'Aceso 135' }).waitFor()
  await pg.keyboard.press('Space')
  await pg.locator('.sn-result strong').filter({ hasText: 'C# funciona' }).waitFor()
  await shot(pg, 'csharp-won')
  check()
  console.log('Player C# exportado sem conexão e sem Roslyn OK')
} catch (e) {
  console.log('Erro em', during, (await pg.locator('body').innerText()).slice(-800))
  await shot(pg, 'csharp-fail')
  throw e
} finally {
  await b.close()
}
