// SPDX-License-Identifier: MIT
import { Inflate, zipSync } from 'fflate'
import { VERSION, id } from './model'
import type { CSharpSource, Project } from './model'

export const maxWorkspaceBytes = 64 * 1024 * 1024
const maxSources = 32 * 1024 * 1024
const maxFile = 1000003 // UTF-8 com BOM, até 250 mil caracteres.
const maxScripts = 512
const encoder = new TextEncoder()
const utf8 = new TextDecoder('utf-8', { fatal: true })

const projectFile = (unity: boolean) => `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Library</OutputType>
    <AssemblyName>Somnium.Game</AssemblyName>
    <LangVersion>14.0</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>disable</Nullable>
    <AllowUnsafeBlocks>false</AllowUnsafeBlocks>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <Deterministic>true</Deterministic>
${
  unity
    ? `    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
    <CompilerGeneratedFilesOutputPath>Gerados</CompilerGeneratedFilesOutputPath>
    <WarningsAsErrors>$(WarningsAsErrors);CS8032;CS8784;CS8785;CS9057</WarningsAsErrors>
`
    : ''
}  </PropertyGroup>
  <ItemGroup>
${
  unity
    ? `    <AdditionalFiles Include="Scripts/*.cs" />
    <Analyzer Include="Somnium.Compiler.dll" />`
    : '    <Compile Include="Scripts/*.cs" />'
}
    <Reference Include="Somnium">
      <HintPath>Somnium.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
${
  unity
    ? `  <Target Name="ConferirAdaptador" BeforeTargets="CoreCompile">
    <Error Condition="!Exists('Somnium.Compiler.dll')" Text="Mantenha Somnium.Compiler.dll na pasta do projeto." />
  </Target>
  <Target Name="ConferirFontesSomnium" AfterTargets="CoreCompile" Condition="'$(DesignTimeBuild)' != 'true'">
    <ItemGroup><FonteSomnium Include="Scripts/*.cs" /></ItemGroup>
    <Error Condition="!Exists('$(CompilerGeneratedFilesOutputPath)/Somnium.Compiler/Somnium.Compiler.WorkspaceGenerator/%(FonteSomnium.Filename).cs')"
           Text="O adaptador não gerou %(FonteSomnium.Filename).cs. Reconstrua o projeto com o SDK .NET 10 e o compilador exportado." />
  </Target>
`
    : ''
}</Project>
`

export function usesUnityScripts(p: Project) {
  return p.scripts.some((s) => s.code.includes('UnityEngine') || s.code.includes('MonoBehaviour'))
}

const unityGuide = `
Este projeto contém fontes Unity. Mantenha Somnium.Compiler.dll na raiz.
Edite os originais em Scripts. A cada dotnet build Projeto.csproj, o gerador
Roslyn do SDK .NET 10 adapta os scripts para a API Somnium. Consulte as cópias
em Gerados. Alterações nessas cópias são descartadas e não são importadas.
A extensão Somnium • Scripts C# oferece sugestões nos originais da pasta Scripts,
inclusive para a parte compatível de UnityEngine e MonoBehaviour.
Para atualizar na Somnium, compacte somente a pasta Scripts.
`

const instructions =
  `Somnium ` +
  VERSION +
  ` · Projeto de scripts C#

1. Extraia a pasta inteira e mantenha Somnium.dll junto de Projeto.csproj.
2. Abra Projeto.csproj no Visual Studio ou a pasta inteira no VS Code.
   Para sugestões sem SDK no VS Code, instale a extensão Somnium • Scripts C#
   pelo arquivo VSIX da Somnium. Use Ctrl+Espaço, F12 e Ctrl+Shift+Espaço
   para completar, consultar definições e conferir os parâmetros das chamadas.
3. Edite os arquivos UTF-8 diretamente em Scripts. Para criar um componente,
   use uma classe que herde de SomniumBehaviour e dê o mesmo nome ao arquivo.
4. Para compilar externamente com o SDK .NET 10, execute dotnet build Projeto.csproj.
   Teste o jogo na Somnium. A biblioteca inteira do SDK local pode não estar
   disponível durante a execução do jogo.
5. Compacte a pasta Scripts com seus arquivos em um ZIP. Na aba C# do editor,
   use Atualizar scripts, confira as mudanças, compile e teste com F5.

O editor associa arquivos pelo nome. Manter o nome preserva as referências
da cena. Renomear cria outro arquivo e omitir uma fonte não exclui a anterior.
Use Adicionar componente no Inspetor para anexar um novo script ao objeto.
A Somnium recompila o código e ignora os binários e o projeto recebidos no ZIP.

Somnium.json registra a versão de origem e os IDs na data da exportação.
Guarde o projeto .somnium completo junto das suas versões dos scripts.
A licença da biblioteca Somnium.dll está em LICENCA-Somnium.txt.
`

const license = `MIT License

Copyright (c) 2026 Somnium contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
`

function checkedName(name: string) {
  const normalized = name.normalize('NFC')
  if (
    !/^[\p{L}_][\p{L}\p{N}_]{0,79}\.cs$/iu.test(normalized) ||
    /^(con|prn|aux|nul|com[1-9¹²³]|lpt[1-9¹²³])\.cs$/i.test(normalized)
  )
    throw Error('Nome de arquivo C# inválido para o projeto — ' + name.slice(0, 100))
  return normalized.slice(0, -3) + '.cs'
}

function checkCode(name: string, text: string) {
  if (text.length > 250000) throw Error(name + ' excede 250 mil caracteres.')
  if (text.includes('\0')) throw Error(name + ' contém dados binários. Salve o código como texto em UTF-8.')
}

function key(name: string) {
  return checkedName(name).toLowerCase()
}

function unique(seen: Set<string>, name: string) {
  const k = key(name)
  if (seen.has(k)) throw Error('Nome de script repetido — ' + name)
  seen.add(k)
}

function readText(data: Uint8Array) {
  try {
    return utf8.decode(data)
  } catch {
    throw Error('Nome de arquivo ou código inválido. Use UTF-8 ao salvar e compactar os scripts.')
  }
}

const crcTable = Uint32Array.from({ length: 256 }, (_, n) => {
  for (let i = 0; i < 8; i++) n = (n >>> 1) ^ (n & 1 ? 0xedb88320 : 0)
  return n
})
function checksum(data: Uint8Array) {
  let value = 0xffffffff
  for (let i = 0; i < data.length; i++) value = (value >>> 8) ^ crcTable[(value ^ data[i]) & 255]
  return (value ^ 0xffffffff) >>> 0
}

function invalid(): never {
  throw Error('ZIP inválido ou incompleto. Compacte a pasta Scripts novamente.')
}

// O índice permite pular bin, obj e todos os recursos que não serão lidos.
// Aceitamos ZIP comum, inclusive descritores de dados. O conteúdo nunca é extraído no disco.
interface Entry {
  path: string
  size: number
  compressed: number
  offset: number
  method: number
  crc: number
}
function* directory(data: Uint8Array): Generator<Entry> {
  if (data.byteLength > maxWorkspaceBytes)
    throw Error('O ZIP excede 64 MiB. Compacte apenas a pasta Scripts.')
  if (data.byteLength < 22) invalid()
  const view = new DataView(data.buffer, data.byteOffset, data.byteLength)
  const u16 = (at: number) => view.getUint16(at, true)
  const u32 = (at: number) => view.getUint32(at, true)
  let end = data.length - 22
  const limit = Math.max(0, end - 65535)
  while (end >= limit && (u32(end) !== 0x06054b50 || end + 22 + u16(end + 20) !== data.length)) end--
  if (end < limit) invalid()
  const count = u16(end + 10),
    start = u32(end + 16)
  if (u16(end + 4) || u16(end + 6) || count !== u16(end + 8) || count === 65535 || start === 0xffffffff)
    throw Error('Use um ZIP comum de um único volume, sem ZIP64.')
  if (count > 4096) throw Error('O ZIP excede 4.096 entradas. Compacte apenas a pasta Scripts.')
  if (start + u32(end + 12) !== end) invalid()
  let at = start
  for (let i = 0; i < count; i++) {
    if (at + 46 > end || u32(at) !== 0x02014b50) invalid()
    const flags = u16(at + 8),
      method = u16(at + 10),
      crc = u32(at + 16)
    const compressed = u32(at + 20),
      size = u32(at + 24),
      len = u16(at + 28),
      local = u32(at + 42)
    const next = at + 46 + len + u16(at + 30) + u16(at + 32)
    if (
      next > end ||
      !len ||
      len > 1024 ||
      u16(at + 34) !== 0 ||
      local + 30 > start ||
      u32(local) !== 0x04034b50
    )
      invalid()
    const name = data.subarray(at + 46, at + 46 + len)
    const path = readText(name).replaceAll('\\', '/').replace(/^\.\//, '')
    if (
      path.startsWith('/') ||
      /[\x00-\x1f:]/.test(path) ||
      path.split('/').some((s) => s === '..' || s === '.')
    )
      throw Error('O ZIP contém um caminho inválido.')
    const offset = local + 30 + len + u16(local + 28)
    if (
      offset + compressed > start ||
      u16(local + 26) !== len ||
      u16(local + 6) !== flags ||
      u16(local + 8) !== method ||
      !name.every((byte, j) => data[local + 30 + j] === byte)
    )
      invalid()
    if (
      !(flags & 8) &&
      (u32(local + 14) !== crc || u32(local + 18) !== compressed || u32(local + 22) !== size)
    )
      invalid()
    if (flags & 0x41) throw Error('Use um ZIP sem senha.')
    if (((u32(at + 38) >>> 16) & 0xf000) === 0xa000)
      throw Error('O ZIP contém um link simbólico. Use os arquivos originais.')
    yield { path, size, compressed, offset, method, crc }
    at = next
  }
  if (at !== end) invalid()
}

function unpack(data: Uint8Array, entry: Entry) {
  const { offset, size, compressed, method, crc } = entry
  if (size > maxFile || compressed > size + 65536) throw Error('Arquivo grande demais — ' + entry.path)
  const input = data.subarray(offset, offset + compressed)
  let result: Uint8Array
  if (method === 0) {
    if (size !== compressed) invalid()
    result = input
  } else if (method === 8) {
    // O limite também vale para a saída real, mesmo se o tamanho declarado estiver errado.
    result = new Uint8Array(size)
    let used = 0
    try {
      const stream = new Inflate((chunk) => {
        if (used + chunk.length > size) invalid()
        result.set(chunk, used)
        used += chunk.length
      })
      if (!input.length) invalid()
      for (let start = 0; start < input.length; start += 1024) {
        const end = Math.min(start + 1024, input.length)
        stream.push(input.subarray(start, end), end === input.length)
      }
    } catch {
      invalid()
    }
    if (used !== size) invalid()
  } else throw Error('Compressão não aceita. Use ZIP com Deflate ou sem compressão.')
  if (checksum(result) !== crc) throw Error('O conteúdo está corrompido — ' + entry.path)
  return result
}

function library(runtime: Uint8Array, name = 'Somnium.dll') {
  for (const entry of directory(runtime)) {
    if (entry.path !== name) continue
    const dll = unpack(runtime, entry)
    if (dll.length >= 64 && dll[0] === 0x4d && dll[1] === 0x5a) return dll
    break
  }
  throw Error(name + ' não foi encontrada ou está inválida no ambiente .NET da engine.')
}

export function scriptWorkspace(
  p: Project,
  runtime: Uint8Array,
  compiler?: Uint8Array,
): Uint8Array<ArrayBuffer> {
  if (p.scripts.length > maxScripts) throw Error('O projeto aceita até 512 scripts.')
  const unity = usesUnityScripts(p)
  const files: Record<string, Uint8Array> = {
    'Projeto.csproj': encoder.encode(projectFile(unity)),
    'Somnium.dll': library(runtime),
    'Scripts/': new Uint8Array(),
    'LEIA-ME.txt': encoder.encode(instructions + (unity ? unityGuide : '')),
    'LICENCA-Somnium.txt': encoder.encode(license),
    '.gitignore': encoder.encode('bin/\nobj/\nGerados/\n.vs/\n*.user\n*.suo\n'),
    'Somnium.json': encoder.encode(
      JSON.stringify(
        {
          format: 1,
          engine: VERSION,
          framework: 'net10.0',
          language: 'C# 14',
          project: { id: p.id, name: p.name, version: p.version },
          scripts: p.scripts.map(({ id, name }) => ({ id, name })),
        },
        null,
        2,
      ) + '\n',
    ),
  }
  if (unity) {
    if (!compiler) throw Error('O adaptador de scripts Unity exige o compilador da Somnium.')
    files['Somnium.Compiler.dll'] = library(compiler, 'Somnium.Compiler.dll')
  }
  const seen = new Set<string>()
  let total = 0
  for (const file of p.scripts) {
    unique(seen, file.name)
    checkCode(file.name, file.code)
    const bytes = encoder.encode(file.code)
    if ((total += bytes.length) > maxSources) throw Error('Os scripts excedem 32 MiB de código em UTF-8.')
    files['Scripts/' + file.name] = bytes
  }
  return Uint8Array.from(zipSync(files, { level: 6, mtime: new Date(2000, 0, 1) }))
}

export function readWorkspace(p: Project, bytes: Uint8Array): CSharpSource[] {
  const existing = new Map(p.scripts.map((f) => [key(f.name), f]))
  const seen = new Set<string>()
  const changes: CSharpSource[] = []
  let total = 0,
    packed = 0,
    count = p.scripts.length
  let folder: string | undefined
  for (const entry of directory(bytes)) {
    const parts = entry.path.split('/')
    if (parts.some((s) => /^(bin|obj|__macosx|\.git|\.vs)$/i.test(s))) continue
    if (parts.length < 2 || parts.length > 3 || parts.at(-2)!.toLowerCase() !== 'scripts') continue
    const root = parts.slice(0, -1).join('/').toLowerCase()
    if (folder !== undefined && folder !== root) throw Error('Use uma única pasta Scripts por ZIP.')
    folder = root
    const base = parts.at(-1)!
    if (!/\.cs$/i.test(base) || base.startsWith('._')) continue
    const name = checkedName(base)
    unique(seen, name)
    const prior = existing.get(key(name))
    if (!prior && ++count > maxScripts) throw Error('A atualização ultrapassaria 512 scripts no projeto.')
    total += entry.size
    packed += entry.compressed
    if (total > maxSources || packed > maxWorkspaceBytes)
      throw Error('Os scripts excedem o limite de 32 MiB descompactados.')
    const code = readText(unpack(bytes, entry))
    checkCode(name, code)
    if (!prior || prior.code.replace(/^\uFEFF/, '') !== code)
      changes.push({ id: prior?.id ?? id(), name: prior?.name ?? name, code })
  }
  if (folder === undefined)
    throw Error(
      'Não encontrei a pasta Scripts. Inclua essa pasta no ZIP, com os arquivos .cs diretamente dentro dela.',
    )
  return changes
}
