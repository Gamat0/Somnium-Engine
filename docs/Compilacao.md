# Compilar e modificar a Somnium

Este capítulo parte de uma pasta que contém `package.json`, `editor`, `native` e `engine`. O pacote do aplicativo já compilado abre com dois cliques. Para programar a própria engine, use o pacote de código-fonte. Trabalhe em uma cópia ou em um ramo do Git.

## Escolha onde fazer a mudança

| Quero alterar | Abra | Como ver o resultado |
| --- | --- | --- |
| Uma fase, um objeto, um script de jogo | O projeto no editor | Salve e pressione F5 |
| O visual do Hub e do editor Web | editor/base.css, hub.css, studio.css e art | npm.cmd run build |
| Uma API disponível em C# | managed/api, managed/vm, engine/world.ts | npm.cmd run managed, depois test e build |
| Os campos C# reconhecidos pelo Inspetor | managed/compiler/Compiler.cs e editor/csharp-fields.tsx | npm.cmd run managed e npm.cmd run build |
| Um comportamento integrado ao motor | extensions/index.ts | npm.cmd run typecheck e npm.cmd run build |
| Ferramentas e catálogo do editor | managed/editor, editor/scene-tools.ts | npm.cmd run managed, depois test e build |
| Regras de cena e comunicação com o Player | engine/world.ts, player/session.ts | npm.cmd test e npm.cmd run build |
| Passo, física, consultas e animação | native/simulation.cpp, physics.cpp, queries.hpp, animation.cpp | npm.cmd run core, depois test e build |
| Shaders de jogo e editor | shaders/*.hlsl, engine/hlsl.ts | npm.cmd run shaders e npm.cmd run build |
| Hub e editor Windows, backups e exportação | managed/windows, windows/simulation.ts | npm.cmd run native e npm.cmd run test:native |
| Importação de FBX | native/fbx, native/vendor/ufbx, managed/windows/AssetsFbx.cs | npm.cmd run native e node tests/windows-fbx.mjs |
| Renderização Windows | native/d3d12, shaders/d3d12, managed/windows/Rendering | npm.cmd run native e npm.cmd run test:d3d12 |
| O manual | docs/*.md e editor/help.tsx | npm.cmd run build |

O HTML contém o código do Player que será incorporado nas novas exportações. Gere o HTML, reabra o Hub e exporte outra vez para entregar uma mudança de motor. Os jogos que você distribuiu antes continuam com a versão que receberam.

## Primeira compilação

1. Extraia o código-fonte numa pasta de trabalho. Abra a pasta inteira no VS Code ou em seu editor preferido.
2. Instale Node.js de 64 bits com npm. A configuração de referência do projeto usa Node 26 e npm 11. É preciso acesso à internet na primeira instalação das dependências.
3. No terminal PowerShell, vá até a pasta que contém `package.json`. Execute cada linha e verifique se termina sem erro antes de passar à próxima.

```powershell
node --version
npm.cmd ci
npm.cmd run typecheck
npm.cmd test
npm.cmd run build
Start-Process -FilePath .\dist\index.html
```

O arquivo `package-lock.json` fixa as versões. `npm.cmd ci` reinstala as dependências em node_modules. A verificação de tipos procura chamadas incorretas sem produzir arquivos. Os testes executam o núcleo e os jogos em memória. O build monta o editor em `dist/index.html`, o guia em `dist/Manual.html`, os exemplos em `build/games` e a ferramenta de terminal em `build/apps`. O pacote inclui os módulos WebAssembly e .NET compilados. Para alterar o C++ ou o C# da própria engine, reconstrua o módulo correspondente antes do build.

## Ciclo rápido de edição

Execute `npm.cmd run dev` e abra `http://127.0.0.1:4179` em um navegador compatível com WebGL 2. O servidor responde apenas na máquina local. Quando você salva alterações, o terminal avisa ao concluir a recompilação. Salve seu projeto e recarregue a página. Para encerrar o servidor, pressione Ctrl + C no terminal. A biblioteca desse endereço fica separada da biblioteca do aplicativo.

O modo de desenvolvimento grava um HTML legível, maior que o de distribuição. Encerre o servidor e execute `npm.cmd run build` antes de empacotar.

## Exercício 1 · Mude o destaque

1. Em `editor/base.css`, localize `--main` no seletor `:root`. Troque seu valor de `#75caff` por `#ffd070`.
2. Salve, recarregue e compare a aba Cena, o traço de seleção e as caixas marcadas. O botão principal usa `.btn.primary`.
3. Abra Rota das Estrelas e jogue. Os materiais da cena continuam com a paleta do projeto. As cores de interface do editor ficam em arquivos separados do desenho do jogo.
4. Volte à cor anterior. Para mudar a marca ou o fundo, siga o capítulo Identidade visual.

## Exercício 2 · Siga um clique até o motor

No Hub da edição Web, clique em Novo projeto. Procure o texto desse botão em `editor/hub.tsx`. O estado `create` guarda o modelo selecionado. O botão Criar projeto chama `commit`, que passa por `makeProject` em `editor/templates.ts` e `storage.save`. Em `editor/index.tsx`, o projeto aberto leva ao componente Workspace.

Em `engine/model.ts`, encontre `scene`. Mude a cor de fundo padrão da cena 2D. Crie outra Cena 2D e compare com um projeto salvo antes da alteração. A cor é copiada para o documento na criação da cena. Para mudar um projeto antigo, edite o ambiente no Inspetor.

## Compilar o aplicativo Windows com Direct3D 12

Use Windows x64, Node.js 26 ou superior, npm e MinGW-w64 com gcc C99, g++ C++20 e cabeçalhos Direct3D 12. A configuração testada usa w64devkit com GCC 16. Coloque g++.exe no PATH ou defina SOMNIUM_TOOLS como a pasta que contém w64devkit/bin/g++.exe. Também é possível gravar esse caminho de pasta em .local/windows-tools.txt.

O script baixa e verifica o SDK .NET 10.0.405 se necessário, restaura as dependências em modo bloqueado e publica a aplicação autocontida. A primeira compilação precisa de internet. Antes de recompilar, salve os projetos e feche o Hub e os editores que usam a pasta de saída.

```powershell
npm.cmd run native
npm.cmd run test:hub
npm.cmd run test:x64
npm.cmd run test:d3d12
npm.cmd run test:tools
npm.cmd run test:native
npm.cmd run test:native -- -Warp -EditorOnly
node tests/windows-runtime.mjs
```

Abra `dist/Windows-0.19.0/Somnium.Hub.exe` e selecione um projeto. Confira se `Somnium.Editor.exe` abre em outra janela e se fechar o Hub mantém o projeto disponível. No editor, use **Arquivo → Abrir Hub** para exibir a biblioteca novamente. `Somnium.exe` continua disponível para iniciar o Hub e usar os atalhos de projeto. F1 no editor abre o [guia nativo](Windows.md).

O comando `npm.cmd run test:hub` cria um perfil temporário, testa janelas independentes, abre um estudo pelo assistente e confere se as duas formas de armazenamento voltam intactas da lixeira. Para escolher o pacote e a saída, use `npm.cmd run test:hub -- "dist/Windows-0.19.0" "reports/Hub-local"` com um diretório de resultados novo.

O build gera as capas a partir das cenas desenhadas pelo Direct3D 12. A opção -SkipCovers permite depurar o build sem gerar as imagens. Refazer o build normal é necessário para distribuir o pacote.

test:d3d12 verifica o backend C++, inclusive shaders inválidos, profundidade, texturas, leitura e redimensionamento. test:native usa o próprio editor e cada Jogar.exe exportado, percorre os oito jogos e verifica os resultados lendo pixels da GPU. Os relatórios e capturas ficam em reports. A opção -EditorOnly pula a exportação e -Warp força renderização por software. Use `npm.cmd run test:templates` para verificar as prévias sem gravar projetos e `npm.cmd run covers:templates` para renovar as capas Web após compilar o Windows. O teste windows-runtime verifica separadamente a simulação, os scripts, o progresso e a derrota.

O teste completo produz um relatório local index.html com imagens do início, do jogo e da vitória. O relatório compara os hashes dos quadros no editor e nos executáveis. Para acrescentar a execução por software e a galeria das ferramentas, anote as pastas de saída e execute `node scripts/windows-report.mjs <pasta-do-teste-completo> <pasta-do-teste-warp> <pasta-do-teste-das-ferramentas>`. Os dois últimos argumentos são opcionais e seguem essa ordem. As imagens do WARP são conferidas com os hashes da própria execução, pois a rasterização pode variar conforme o adaptador.

## Provas de salas e laboratórios

Após o build nativo, execute `npm.cmd run test:studies -- reports/Estudo` para repetir as provas visuais do editor e dos Players em rede e nos dois laboratórios. O programa cria pastas com o prefixo escolhido. Para conferir outra vez os resultados já gravados, acrescente `--check`. O teste `node tests/windows-multiplayer.mjs` verifica a API e o protocolo em separado. Para repetir partidas entre processos Windows e comparar os quadros, consulte as [instruções de multiplayer](Multiplayer-Windows.md). O modo `--lab-checks` testa os dois laboratórios e gera capturas com Direct3D 12. Escolha uma pasta que ainda não exista.

```powershell
$exe = Resolve-Path 'dist/Windows-0.19.0/Somnium.exe'
Start-Process -FilePath $exe -WindowStyle Hidden -Wait -ArgumentList ('--test "' + $PWD + '/build/laboratorios" --lab-checks')
```

## Verificar a importação de cenas

Consulte o guia de [importação de cenas e scripts](Importar-da-Unity-Windows.md) para conferir os tipos e campos serializados. O exemplo **Observatório e Vagalumes** e os testes do leitor de pacotes funcionam sem uma instalação da Unity.

## Janela WebView2 opcional

O antigo aplicativo Win32 que carrega a versão Web continua disponível com npm.cmd run native:webview e npm.cmd run test:webview depois do build Web. Essa variante depende de WebView2, WebGL 2, CMake e Ninja para a construção e testes. A compilação nativa com Direct3D 12 é independente dela.

## Exercício 3 · Leia a simulação em C++

Abra `native/physics.cpp` e procure a função `physics`. Um corpo dinâmico recebe a variação de velocidade `h × gravidade da cena × multiplicador do corpo`. Com gravidade −12, multiplicador 1 e um passo de 1/60 s, o resultado esperado para um corpo que partiu do repouso é −0,2 em Y. A posição é atualizada com a nova velocidade.

No final de `main`, em `native/test.cpp`, antes de `puts`, acrescente este teste.

```cpp
p = Body{};
p.inverseMass = 1;
p.gravity = 1;
p.half[0] = p.half[1] = p.half[2] = 0.5f;
assert(physics(1, 3, 1.f / 60, -12) == 0);
assert(std::abs(p.v[1] + 0.2f) < 0.00001f);
```

Com CMake, Ninja e o compilador acessíveis pelo PATH, execute o teste isolado.

```powershell
cmake -S . -B build/laboratorio -G Ninja
cmake --build build/laboratorio
ctest --test-dir build/laboratorio --output-on-failure
```

Preveja o resultado com `p.gravity = 0.5f` e confira o que acontece com a última asserção. Corrija o valor esperado para 0,1. A tolerância acomoda o arredondamento de números de ponto flutuante. Este pequeno teste usa o mesmo código C++ compilado para a simulação real.

## Recompilar o núcleo para o Player

No Windows, `npm.cmd run core:x64` gera o módulo `Somnium.Core.node`. `npm.cmd run native` também executa essa compilação e o incorpora ao pacote. `npm.cmd run test:x64` verifica o núcleo e compara os cálculos com a versão Web. O Player Web executa `engine/core.wasm`. Atualize os dois alvos depois de mudar a ABI. No Windows x64, o script abaixo baixa o WASI SDK 35 e os arquivos-fonte do Lua 5.4.8 em `.deps`, confere seus resumos SHA-256 e invoca o compilador Clang. Reserve alguns gigabytes para o SDK e seus arquivos de extração.

```powershell
npm.cmd run core
npm.cmd run typecheck
npm.cmd test
npm.cmd run build
```

O script `scripts/core.ps1` lista os símbolos exportados. `engine/kernel.ts` define as assinaturas que o TypeScript espera. Antes de mudar um campo de Body, leia o capítulo Por dentro da engine. Uma mudança de tamanho exige atualizar os dois lados, as verificações de tamanho e os testes.

## Verificar e incorporar shaders HLSL

No Windows, edite `shaders/d3d12/Scene.hlsl` e execute `npm.cmd run native` para atualizar o arquivo ao lado do aplicativo. Na edição Web, edite os arquivos em `shaders/`. Execute `npm.cmd run shaders` para testar a saída gráfica no Edge. No Windows, a mesma tarefa compila os pontos de entrada com D3DCompile antes de verificar os pixels em WebGL 2. Execute `npm.cmd run build` para incorporar a mudança no editor e no Player. O código de adaptação para WebGL está em `engine/hlsl.ts`.

## Recompilar a API, as ferramentas e o compilador C#

Os jogos de exemplo têm código em `art/components`, `art/boreal` e `art/orbit`. Alterar esses arquivos e executar `npm.cmd run build` atualiza os modelos usados nos projetos novos. No projeto aberto, o código faz parte do próprio `.somnium`.

Em `managed`, os projetos se dividem entre API, testes, interface Windows, ferramentas de autoria, análise de código e ponte com JavaScript. Para alterar objetos do catálogo ou ferramentas de seleção, edite `managed/editor/Catalog.cs` ou `SceneTools.cs`. O comando abaixo usa o SDK 10.0.405 em `.deps/dotnet` e mantém os pacotes do NuGet em `.deps/nuget`. O primeiro uso requer conexão. A versão de referência usa Roslyn 5.0.0 e o runtime .NET 10.0.16 para WebAssembly.

```powershell
npm.cmd run managed
npm.cmd run typecheck
npm.cmd test
npm.cmd run build
node tests/csharp.mjs
node tests/multiselect.mjs
```

`scripts/managed.ps1` prepara o SDK local, restaura pacotes, roda os testes C# e publica para `browser-wasm`. Depois `scripts/netbundle.mjs` separa a execução em `engine/runtime.bin`, a compilação e as ferramentas de autoria em `engine/compiler.bin` e o carregador em `engine/dotnet.bin`. Ao atualizar o SDK, revise o carregador e os arquivos `packages.lock.json` em conjunto.

Para abrir os componentes de um jogo em um editor de código, consulte [Usar uma IDE](IDE.md). O projeto externo recebe a DLL da versão que o exportou. Ao modificar a API da engine, exporte o projeto C# outra vez.

## Gerar e testar a extensão do VS Code

O comando `npm run vscode` compila o analisador em `managed/vscode` com o SDK .NET 10 e empacota os provedores de `extensions/vscode` em `build/vscode/somnium-csharp-1.0.0.vsix`. A compilação do editor Windows inclui a extensão em `VSCode/Somnium-CSharp.vsix`. Ela fica fora dos jogos exportados.

Com o VS Code disponível no PATH, rode `npm run test:vscode`. O teste exporta uma bancada de física e instala o VSIX em um perfil temporário. Exercita sugestões, assinaturas, ajuda, navegação, diagnósticos e correções rápidas em scripts dos dois formatos. No Windows, a variável `SOMNIUM_CODE` pode indicar o caminho do `Code.exe`. Para verificar só o analisador em um ambiente sem VS Code, use `node tests/vscode.mjs --service`.

Consulte [o guia de edição](IDE.md) para instalar o pacote e experimentar a assistência.

## Criar e exportar por terminal

Depois do build, experimente os comandos numa pasta sem as saídas abaixo. A ferramenta se recusa a sobrescrever um arquivo ou uma pasta de entrega existente.

```powershell
npm.cmd run somnium -- modelos
npm.cmd run somnium -- criar stars Salto.somnium "Meu salto"
npm.cmd run somnium -- verificar Salto.somnium
npm.cmd run somnium -- scripts Salto.somnium Fontes.zip
npm.cmd run somnium -- atualizar Salto.somnium Fontes.zip SaltoNovo.somnium
npm.cmd run somnium -- web Salto.somnium Salto.html
npm.cmd run somnium -- windows Salto.somnium SaltoWindows
```

O comando windows usa o manifesto dist/Windows-0.19.0/Files.json gerado pela etapa native e grava os scripts compilados em Jogo.json. No Hub do Windows, use **Ctrl + O** para editar o arquivo .somnium criado pela CLI. Para trabalhar diretamente em JSON, use um editor de texto com UTF-8 e verifique o arquivo antes de abrir.

## Testar e empacotar

Depois de compilar os núcleos WebAssembly e x64, use `npm.cmd test` e `npm.cmd run test:x64` para verificar a física. Consulte [Contatos e gravidade](Contatos-e-Gravidade.md) para interpretar os pontos de contato, os impulsos e a resposta de giro.

Para verificar o relógio do editor Windows separadamente, use `dist\Windows-0.19.0\Somnium.exe --test "CAMINHO_ABSOLUTO_NOVO" --physics-timing`. A pasta de teste recebe `physics-timing.json` com os passos, o deslocamento e as entradas observadas a 30, 60 e 144 Hz.

```powershell
npm.cmd run verify
npm.cmd run verify -- --desktop
npm.cmd run release
```

O primeiro comando executa tipos, build, testes de lógica e testes de navegador, inclusive jogos exportados. A suíte usa o Edge instalado. Para testar com Chrome instalado, defina `$env:SOMNIUM_BROWSER = 'chrome'`. O segundo comando inclui a mesma suíte e os testes dos executáveis, depois que native tiver sido executado. Use um deles de acordo com o destino.

Para repetir apenas as verificações nativas dos painéis, execute o trecho abaixo depois de `npm.cmd run native`. A pasta de saída é nova a cada execução. O resultado `workspace.json` registra o adaptador e cada uma das verificações. Acrescente `--warp` aos argumentos do aplicativo para conferir o modo por software.

```powershell
$saida = Join-Path $pwd ("reports/paneis-" + (Get-Date -Format "yyyyMMdd-HHmmss-fff"))
$editor = Resolve-Path "dist/Windows-0.19.0/Somnium.exe"
$processo = Start-Process -FilePath $editor -WindowStyle Hidden -Wait -PassThru -ArgumentList ('--test "' + $saida + '" --workspace-checks')
if ($processo.ExitCode) { throw (Get-Content -LiteralPath "$saida/error.txt" -Raw) }
Get-Content -LiteralPath "$saida/workspace.json" -Raw -Encoding UTF8
```

As capturas de tela ficam em `reports`. Abra as janelas de 1440 × 900 e 1100 × 680 para inspecionar a interface. A distribuição local fica em `release`. Os pacotes contêm o código-fonte, o aplicativo Windows com Hub e editor, o editor Web, os exemplos e o conversor de scripts. A versão Web inclui `index.html` e `Manual.html`. Se você ativou uma imagem particular do Hub durante o desenvolvimento, defina `$env:SOMNIUM_PUBLIC = "1"` e gere novamente `build` e `native` antes de criar os pacotes. O comando `release` confere os arquivos e registra SHA-256. A etapa de empacotamento não publica na internet.

No repositório Git, prepare o índice com os arquivos revisados. Use `npm.cmd run release -- --tracked` para limitar o ZIP de fontes aos caminhos presentes no índice. O comando lê os conteúdos da pasta de trabalho. Depois de gerar a distribuição, execute `npm.cmd run test:source`. O comando compara o SHA-256 do ZIP com a lista de somas e verifica os nomes e o conteúdo de cada arquivo do pacote de fontes contra o índice. O teste exige uma cópia Git e mantém a área de preparação intacta.

## Se algo falhar

| Sintoma | O que conferir |
| --- | --- |
| npm não reconhecido | Confira a instalação do Node e reabra o terminal |
| Erro de política em npm.ps1 | Use npm.cmd no PowerShell |
| O Hub abre, mas a cena não aparece | Verifique WebGL 2 e a aceleração gráfica na edição Web ou use --warp na edição Direct3D 12 |
| Falta Somnium.Graphics.dll | Refaça native ou extraia novamente a pasta inteira do aplicativo |
| CMake mostra outro compilador | Verifique o PATH e gere em uma pasta de build nova |
| Alterei a API C# e o Inspetor permaneceu igual | Refaça managed e build e abra a nova versão do editor |
| Alterei C++ e o jogo permaneceu igual | Execute core e build, reabra o editor e exporte de novo |
| Alterei um modelo e um projeto antigo continua igual | O projeto contém uma cópia. Crie outro projeto a partir do modelo |
| A cópia anterior é importante | Exporte o projeto editável e teste a recuperação em outra biblioteca antes de experimentar alterações de formato |

## Conferir componentes, câmera e eventos

No Windows, execute os comandos abaixo na raiz da Somnium. O teste do importador cria arquivos temporários em `build`.

```powershell
npm.cmd run native
npm.cmd run build
node tests/unity-package.mjs
node tests/windows-events.mjs --web-roundtrip
node tests/camera-fields.mjs
node tests/torque-editor.mjs
```

O teste do importador verifica identificadores de 64 bits, receptores homônimos e chamadas inválidas. A prova de intercâmbio abre o projeto no Windows, altera os vínculos pela edição Web e executa o Player x64 exportado.
