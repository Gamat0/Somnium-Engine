# Por dentro da engine

A Somnium transforma um arquivo de autoria em uma simulação que roda tanto no editor quanto no Player. O modelo de objetos, a serialização, o laço, a compilação C#, a execução dos scripts, a física, as ferramentas e o empacotamento ficam no repositório. O projeto não usa um editor ou runtime da Unity.

## Mapa do código

| Procuro | Arquivo principal | Por onde começar |
| --- | --- | --- |
| Integração do núcleo Windows | native/host/Node.cpp, windows/native-core.ts | Somnium.Core.node, Node-API |
| Janela e arquivos Windows | managed/windows/Studio.cs, Projects.cs, Editor.cs | InitDevice, SaveTo, PublishGame |
| Hub e Inspetor Windows | managed/windows/Hub.cs, Inspector.cs, Authoring.cs | OnPaint, Inspect, CreateEntity |
| Renderizador Windows | native/d3d12/Renderer.cpp, pipeline.hpp, shaders/d3d12/Scene.hlsl | sg_create, sg_render, VSMain, PSMain, VSShadow, PSShadow |
| Cena, controles e áudio Windows | managed/windows/Rendering, managed/windows/Runtime, windows/simulation.ts | SceneRenderer, NativeSession, World |
| Janela WebView2 de compatibilidade | native/desktop.cpp | wWinMain, initialize, store::run |
| Hub e modelos | editor/hub.tsx, editor/templates.ts, editor/orbit.ts, editor/boreal.ts | Hub, makeProject, orbit, boreal |
| Formato de dados | engine/model.ts | projectSchema, entitySchema, defaults, validate |
| Histórico e alterações | editor/history.ts, editor/workspace.tsx | History.edit, Workspace, change, save |
| Ferramentas C# | managed/editor/Catalog.cs, SceneTools.cs | Catalog.For, SceneTools.Run |
| Integração com o Inspetor | editor/inspector.tsx, editor/catalog.ts, editor/scene-tools.ts | Inspector, createObject, applyChanges |
| Vista e manipulação | editor/viewport.tsx | View.update, commit, paint |
| Editor C# | editor/csharp.tsx, code-cs.tsx, csharp-fields.tsx | useScripts, SourceEditor, ScriptComponents |
| Importação de scripts | engine/ide.ts, editor/script-merge.tsx | readWorkspace, scriptWorkspace, ScriptMerge |
| Compilador C# | managed/compiler/Compiler.cs | Builder.Build, Fields, InitialValue |
| API dos jogos | managed/api, managed/vm/Program.cs | SomniumBehaviour, Runtime, Bridge |
| Sessão C# | engine/managed.ts, engine/worker.ts, player/remote.ts | compileScripts, start, advance, RemoteSession |
| Hierarquias e prefabs | editor/hierarchy-ops.ts, editor/prefab-ops.ts | Transformação entre pais e vínculos de instância |
| Idiomas | engine/locale.ts, editor/languages.tsx | translate, interfaceText, LanguageTable |
| Recursos e persistência | editor/storage.ts | readAsset, storage.save, deliver |
| Execução | player/index.ts, player/session.ts | Session, loop, render |
| Simulação, controles e câmera | native/simulation.cpp, engine/kernel.ts | simulate, control, camera_follow |
| Objetos, eventos e regras | engine/world.ts | World.load, step, trigger, act |
| Relógio e entrada | native/simulation.cpp, engine/input.ts | clock_advance, Input.press, Input.poll |
| Física e busca em grade | native/physics.cpp | physics, contact, collide, route |
| Mira e consultas | native/queries.hpp, engine/query-core.ts | query_begin, query_test, query_forward |
| Máquina Lua e ponte | native/lua.c, engine/kernel.ts, engine/api.lua | script_new, Kernel.load, command |
| Desenho e câmera | engine/stage.ts | Stage.build, sync, draw, dispose |
| Shaders | shaders/*.hlsl, engine/hlsl.ts | VSMain, PSMain e integração WebGL |
| Animação e som | native/animation.cpp, engine/animation.ts, engine/audio.ts | animation_sample, animate, Mixer.play |
| Extensões | extensions/index.ts | Behavior, behaviors, parameters |
| Publicação do jogo | engine/export.ts, scripts/build.mjs | pack, standalone, html |
| Documentação interna | editor/help.tsx, docs | chapters, arquivos Markdown |

## Como os programas se encaixam

```text
Arquivos de imagem, som, GLB e código C#
            ↓ importação e identificação
Hub → projeto .somnium ← editor e histórico
            ├─ Jogar → cópia da cena → Session → World
            └─ Exportar → Player + dados → Session → World
                                                   │
                         ┌─────────────────────────┤
                         ↓                         ↓
                núcleo C++ x64 ou WebAssembly   estado dos objetos
                C++20 e .NET 10              Renderizador e áudio
                         ↓                         ↓
                 física e rotas               imagem e áudio
```

O [aplicativo Windows](Windows.md) usa Windows Forms em C# sobre .NET 10. O Hub (`Somnium.Hub.exe`) abre cada projeto em um processo do editor (`Somnium.Editor.exe`). As janelas compartilham a instalação e têm ciclos de vida independentes. `Somnium.exe` preserva a entrada padrão do Hub e os atalhos com argumentos. No jogo exportado, `Jogar.exe` lê `Jogo.json` para iniciar o Player sem abrir o Hub ou o editor.

O processo de simulação Node.js faz a leitura e a validação do projeto e executa World em TypeScript, o núcleo C++ x64 via Node-API e a VM C# local em WebAssembly. A comunicação com o núcleo usa buffers com a mesma disposição de dados do destino Web. NativeSession envia a entrada por pipes e recebe as mudanças dos objetos. O processo de simulação não importa Three.js nem usa um navegador.

A janela entrega o HWND da vista a Somnium.Graphics.dll. SceneRenderer resolve a hierarquia, prepara as malhas e atualiza texturas. O código em C++ cria o dispositivo Direct3D 12, a fila, o swap chain DXGI, os buffers de profundidade e sombra e os estados de desenho. O passe final compõe a interface do jogo criada em C#. A leitura para os testes usa uma cópia do alvo renderizado antes da apresentação.

O Player Web contém o código e as dependências necessários ao jogo, inclusive a versão WebAssembly do núcleo C++. Na edição Web, o Hub e o editor compartilham a aba do navegador. A interface de autoria usa React e CodeMirror. O Player monta sua interface diretamente com elementos HTML. A camada de desenho usa Three.js e WebGL 2. O áudio usa Web Audio. A simulação funciona nos testes de terminal sem GPU, janela ou dispositivos físicos.

## Ferramentas do editor em C#

`Somnium.Editor.dll` acompanha o compilador no pacote `compiler.bin`. O build consulta `Catalog.For` nos modos 2D e 3D e incorpora as definições no editor. Assim, criar um objeto ou arrastar uma imagem para a Cena funciona imediatamente. Cada objeto recebe um ID e uma cópia própria dos dados.

Ao adicionar um componente ou organizar uma seleção, a interface envia ao Worker de autoria somente os campos necessários. `Bridge.EditorTool` chama `SceneTools.Run` em C#. O resultado identifica os objetos por ID. A interface confere se o projeto e a cena continuam na mesma revisão e grava as alterações em uma operação de histórico. O comando funciona inclusive em projetos sem scripts. Os jogos exportados dispensam a DLL do editor e o compilador.

## Processamento gráfico em HLSL

Os arquivos em `shaders/` contêm os cálculos de vértice e de pixel da Somnium. `Surface.hlsl` projeta as superfícies e combina cor, textura, opacidade e neblina. `Particles.hlsl` calcula a posição e a cor de cada partícula na GPU. O emissor envia as posições iniciais e as fases uma vez e atualiza o tempo a cada quadro. `Grid.hlsl`, `Sky.hlsl` e `Outline.hlsl` desenham a grade, o céu e o contorno de seleção da vista de autoria.

No Windows, D3DCompileFromFile compila o HLSL em Shader Model 5.0 ao inicializar a vista. O renderizador agrupa instâncias compatíveis, separa luzes locais em blocos de tela e aplica efeitos sobre a cena HDR antes de compor a interface. O adaptador físico compatível tem preferência. WARP é a alternativa por software. Na edição Web, engine/hlsl.ts adapta os shaders da pasta superior para GLSL ES. A integração com Three.js fornece atributos, texturas, matrizes, iluminação e sombras.

## Dados e referências

Um projeto é um documento JSON. O sufixo .somnium também identifica o arquivo no seletor. O número format é a versão dos dados. A versão da distribuição da engine é separada. A versão editável no diálogo de projeto identifica o jogo.

| Campo | Função |
| --- | --- |
| format, id, name, updated | Formato, identidade, nome e instante da gravação |
| template, cover | Modelo escolhido e miniatura do Hub |
| scenes, start | Lista de cenas e identificador da cena inicial |
| assets | Recursos identificados, com tipo, nome e conteúdo embutido |
| scripts | Arquivos C# identificados por ID, nome e código UTF-8 |
| translations | Idiomas do projeto e linhas de texto indexadas por chave |
| prefabs | Conjuntos de objetos com uma raiz reutilizável |
| materials | Acabamentos compartilhados. A exportação grava os valores resolvidos em cada malha |
| input, volume, shadows | Mapa de ações, volume mestre e sombras |
| width, height, goal, author, version | Proporção de referência da tela, dica e dados do jogo |

Cada objeto tem id, nome, tag, pai, atividade, trava e transformação. A presença de uma chave como `mesh` ou `collider` adiciona um componente nativo. O vetor `components` guarda as instâncias de classes C# com identificador próprio, referência ao script, ativação e valores do Inspetor. As referências gravadas pelo Inspetor usam IDs. Mudar o nome de um objeto preserva essas ligações. Confira o código que procura um objeto pelo nome ou etiqueta ao renomeá-lo.

Exemplo parcial para leitura, extraído da estrutura de um objeto.

```json
{
  "id": "viajante",
  "name": "Viajante",
  "tag": "player",
  "parent": "",
  "active": true,
  "locked": false,
  "prefab": "",
  "position": [0, 1, 0],
  "rotation": [0, 0, 0],
  "scale": [1, 1, 1],
  "behavior": {
    "id": "spin",
    "values": { "x": 0, "y": 60, "z": 0 }
  }
}
```

Essa parte descreve uma transformação com comportamento. Para desenhá-la, acrescente Aparência. Para criar um arquivo completo, use o Hub ou a CLI.

A validação ocorre em etapas. **validate** verifica o esquema, formato, IDs, pais e ciclos antes de aceitar o arquivo. **problems** aponta erros reparáveis durante a edição, como uma câmera ausente, uma referência inválida ou um corpo ligado a outro objeto. **syntax** verifica o Lua de compatibilidade. O compilador C# gera um diagnóstico por arquivo, e **bindings** confirma a presença de uma classe válida para cada componente. É possível salvar um projeto com erros de código e voltar a corrigi-lo. Jogar e exportar exigem uma compilação válida.

## O caminho de uma alteração

1. O número no Inspetor chama change ou mutate. O Workspace envia uma função a History.edit.
2. Immer cria uma versão do projeto compartilhando as partes que permaneceram iguais. O histórico guarda até 70 estados e aproxima edições rápidas do mesmo campo. Uma gravação marca a versão atual.
3. A vista compara a assinatura do objeto e o conteúdo do recurso. Alterar posição reaproveita a malha. Substituir a imagem invalida a textura associada sem mudar o ID.
4. Salvar faz uma miniatura, valida os dados e escreve a versão. Se outra alteração ocorrer enquanto a operação estiver em andamento, a versão mais recente continua marcada como pendente.
5. Jogar constrói uma Session. World carrega uma cópia profunda da cena. A cópia contém valores alterados pela física, pelas regras e pelos componentes. Parar descarta a cópia e os serviços associados.

Uma cena carregada é processada em duas passagens. Primeiro são criados o mapa de identidades e os itens de desenho. Em seguida, as relações de parentesco são aplicadas. Por isso um filho pode aparecer antes do pai no arquivo.

## O que acontece em um quadro

O navegador informa o tempo decorrido a Session.loop. O relógio acumula esse valor. Enquanto houver tempo suficiente, executa um passo de 1/60 de segundo. O limite é oito passos por quadro. Um atraso maior tem o excedente descartado e registrado pelo painel de desempenho. A pausa limpa entradas e o acumulador.

Uma ação mantida fica em held. Uma transição para pressionado também entra em taps. Soltar entre dois passos remove a ação de held, mas o toque continua em taps. O primeiro passo elegível observa o toque e o limpa ao terminar. Uma pausa ou perda de foco limpa os dois conjuntos.

Em um passo normal o motor segue esta ordem.

1. Atualiza o relógio e as instâncias ativas. Calcula a direção do olhar e resolve a interação dirigida.
2. Atualiza os controladores. Em C#, chama `Start` quando necessário, depois `FixedUpdate` e `Update`. Inicializa os objetos recém-ativos, aplica regras de tecla e tempo, extensões, Lua de compatibilidade e animação.
3. Reúne corpos e blocos sólidos. Recalcula direções de navegação quando necessário.
4. Executa a física, recolhe contatos e compara o conjunto ao passo anterior.
5. Emite entrada, permanência e saída de contato, processa condições de pontuação, chama `LateUpdate` e remove objetos marcados.
6. Atualiza a câmera, consome os toques e aplica uma transição de cena pendente.

A apresentação vem depois dos passos. Stage sincroniza transformações, materiais, luzes, partículas e câmera. O Mixer ajusta panorama e volume. A interface resolve os marcadores de texto. Dois componentes escrevendo na mesma posição durante o mesmo passo competem pela última escrita. Prefira um único responsável pelo movimento.

## Fronteira C++ e WebAssembly

O compilador WASI reúne o núcleo C++20 e o interpretador Lua de compatibilidade em `engine/core.wasm`. O editor e os jogos usam o mesmo módulo. `simulate` em `native/simulation.cpp` controla as fases do passo fixo e chama a física. A ponte síncrona `somnium.phase` liga essas fases aos dados dos objetos, regras e eventos em `World.step`. Preserve a correspondência dos números de `Phase` entre o C++ e `engine/kernel.ts`.

O núcleo também calcula movimento, direção dos agentes, câmera e interseções. As consultas usam precisão dupla e observam as posições atuais, inclusive se um script acabou de movê-las. A prévia de animação e o jogo usam o mesmo cálculo de tempo e interpolação de chaves em `native/animation.cpp`.

Em `Kernel.pack`, uma região contínua recebe 17 valores float de 32 bits por corpo. `Kernel.unpack` lê os resultados após a física. O static_assert de Body e os índices do TypeScript precisam permanecer de acordo.

| Índice | Valor |
| --- | --- |
| 0–2 | Posição do centro já deslocado |
| 3–5 | Meias dimensões positivas |
| 6–8 | Velocidade |
| 9–11 | Massa inversa, restituição e multiplicador de gravidade |
| 12–14 | Sinalizador de sensor, camada e máscara |
| 15–16 | Apoio no chão e forma, 0 para caixa e 1 para esfera |

A física ordena os corpos pela borda esquerda. Pares afastados em X saem cedo. O teste preciso usa penetração por eixo para caixas e ponto mais próximo para esferas. A resolução corrige posição e velocidade em até três iterações por subpasso. Corpos rápidos podem gerar até doze subpassos. O modo discreto pode atravessar paredes finas. Para corpos com detecção contínua, o núcleo usa o instante de impacto linear, incluindo gatilhos cruzados, cápsulas e combinação de materiais. O limite é 16 impactos por corpo dinâmico e subpasso. A lista de contatos volta por índices. TypeScript converte os pares para IDs ordenados e elimina repetições.

A busca de caminho usa largura primeiro, quatro vizinhos e uma grade de até 255 × 255 células gerada ao redor do agente. Obstáculos são ampliados pelo tamanho do agente. A função route devolve a primeira célula do percurso. O jogo reavalia a rota periodicamente. É uma solução para obstáculos simples em XY ou XZ.

## Salas de jogo

O editor Windows e o Player usam a mesma implementação em C# de [multiplayer](Multiplayer-Windows.md). A sessão local fornece controles por jogador ao processo de simulação. Na rede, o anfitrião acrescenta os controles recebidos por TCP com TLS. Os clientes aplicam uma imagem inicial dos dados da cena e depois atualizações ordenadas. O desenho é local em Direct3D 12. A réplica não inicia uma VM de jogo e recusa eventos de gravação.

## Do arquivo C# ao primeiro quadro

O exemplo [Ilhas de Âmbar](Exemplos.md) inclui três instâncias de `Giro`. Acompanhe somente a primeira e mude sua velocidade. O caminho da informação é este.

1. **Autoria.** `editor/templates.ts` cria uma entrada em `scripts` e três instâncias ligadas ao mesmo arquivo. Cada cristal guarda seus ajustes em `components[i].values`. Alterar um valor do Inspetor independe das outras instâncias e dispensa recompilar a classe.
2. **Análise.** Após uma pausa de digitação, `compileScripts` inicializa um Web Worker com `engine/dotnet.bin`, `runtime.bin` e `compiler.bin`. O último traz Roslyn. `Builder.Build` analisa todas as fontes de uma vez, compila o assembly em memória e descreve os campos que o Inspetor sabe editar. O editor reaproveita o resultado enquanto os fontes permanecem iguais.
3. **Execução.** F5 cria uma sessão com outro Worker, separado da análise. `RemoteSession.start` envia os dados do jogo e o assembly compilado. O Worker monta uma cópia de `World`, chama `attachManaged` e relaciona os IDs aos tipos. Os recursos gráficos e de áudio ficam na janela que apresenta a partida.
4. **Chamadas.** `Bridge` expõe operações do ambiente .NET ao JavaScript. Dentro do Worker, `transform.Rotate` envia o verbo de rotação a `World.managedCall`. O núcleo movimenta o cristal e emite os contatos. Código de jogo e simulação conversam de forma síncrona nesse Worker.
5. **Apresentação.** O Worker envia a cena quando sua estrutura muda. Nos passos seguintes transmite transformações e atributos em um vetor numérico, junto de textos, eventos e dados de jogo. `World.display` atualiza a cópia visual e `Stage` a desenha. Ao parar, a sessão encerra o Worker. O editor continua com os objetos na posição de autoria.

Um jogo sem arquivos C# usa a simulação diretamente e dispensa o ambiente .NET no HTML final. A organização dos objetos e o passo fixo são iguais nos dois fluxos.

### Modificar uma função da API

Para estudar um método pequeno, procure `Game.AddScore` em `managed/api/Game.cs`. Ele passa `score` à função comum de comunicação. Leia a assinatura de `Command` em `managed/vm/Program.cs` para entender a ponte. Em `engine/world.ts`, procure o comando que altera a partida. O contrato de operações está em `managed/api/Bridge.md`. Ao criar um comando, atualize o contrato, o C#, o tratamento em TypeScript, os testes e o capítulo de uso. Execute `npm.cmd run managed` e gere novamente o editor.

Um Worker interrompido ou uma exceção de componente aparece no Console. O tempo limite evita que o editor fique esperando indefinidamente por um passo do jogo. Revise os scripts recebidos antes de executar um projeto. O isolamento da simulação protege a edição contra travamentos comuns e tem limites de recursos.

## Compatibilidade com projetos Lua

O módulo WebAssembly recebe uma função command do host. O arquivo `native/lua.c` cria um estado por componente, registra a ponte e aplica limites. Kernel escreve o texto em UTF-8 em uma área compartilhada. O código `engine/api.lua` é carregado antes do código do jogo. A chamada `score(1)` encaminha um verbo e um número para World.command. O retorno numérico volta ao programa Lua.

A ligação é síncrona. Evite chamadas externas demoradas. Nos projetos antigos o texto do script fica no componente do objeto. Extensões em TypeScript só entram no pacote quando você recompila o editor e o Player.

## Arquivos de projeto e recuperação

No Windows, o Hub lê os arquivos .somnium em Documentos/Somnium/Projetos. O comando Salvar verifica a data de alteração do arquivo aberto, grava em arquivo temporário e cria uma cópia datada em Backups antes da substituição. Use Salvar como para preservar edições concorrentes. No modo de pasta, o arquivo Projeto.somnium.json referencia arquivos legíveis sob Assets. O editor acompanha o conteúdo dos arquivos indexados para detectar edições externas.

Se outra ferramenta editar o arquivo, exporte o estado do editor como **Projeto editável** antes de reabrir a versão em disco. Na edição Web, uma transação IndexedDB compara o campo updated e mantém o registro anterior. IndexedDB e a pasta Documentos são bibliotecas distintas. Para transferir, exporte uma cópia e importe-a no outro Hub.

## Exportação

O empacotador percorre cenas e prefabs, seleciona imagens, modelos e sons referenciados e descarta a miniatura. O JSON do jogo passa por compressão zlib e base64. O empacotador insere o resultado em uma área de dados do HTML do Player. Nos jogos com C#, a exportação substitui o texto dos arquivos pelo assembly compilado, associa as classes aos IDs e incorpora o ambiente .NET. O compilador Roslyn fica no editor. Os recursos usados e os avisos de licença acompanham o jogo. O pacote pode ser lido por quem o recebe. Não inclua chaves privadas ou informações sigilosas.

O HTML da edição Web funciona de modo independente. O pacote nativo contém Jogar.exe, Jogo.json, o renderizador, os shaders, os runtimes e os avisos. O manifesto Files.json controla a seleção dos arquivos exportados. Compartilhe a pasta inteira.

## Limites conhecidos desta versão

- Projetos individuais usam um documento em memória. A biblioteca lê os projetos locais para montar os cartões. Bibliotecas grandes podem demorar a abrir.
- Até 200 cenas por projeto, 8192 objetos por cena, 8192 corpos por passo e 32768 registros de contato, incluindo repetições nos subpassos. O cenário pode ficar lento antes desses limites.
- A física inclui rotação dinâmica de primitivas, vínculos de distância, corda, mola e [dobradiças](Dobradicas.md). Terrenos e [malhas triangulares de colisão](Malhas-de-Colisao-Windows.md) funcionam como superfícies estáticas. Cada raiz admite um colisor e uma junta. A simulação de veículos, tecidos e fluidos exige lógica própria.
- A linha do tempo modifica propriedades de objetos. Para esqueletos, o Player reproduz clipes já presentes no GLB. Não há editor de rig ou retargeting.
- O suporte a toque é básico. A autoria foi desenhada para teclado e mouse. Não há pacotes nativos Android, iOS ou console, sincronização em nuvem ou rede multijogador pronta.
- O renderizador Web exige WebGL 2. O binário Windows usa Direct3D 12. O motor e os jogos exportados são locais e não exigem conta.
