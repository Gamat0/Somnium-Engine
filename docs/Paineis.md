# Modificar o editor

Este roteiro acompanha uma mudança pequena, desde a proporção de um painel até o teste no aplicativo. Use a pasta que contém `package.json`. Para preparar as ferramentas, siga [Compilar e modificar](Compilacao.md).

## Primeiro experimento

Imagine que você trabalha com nomes longos na Hierarquia e quer reservar mais espaço para eles sempre que escolhe o layout Padrão.

1. Abra `editor/workspace-layout.ts` e procure a função `preset`. Na última linha dela, encontre `return toRight(toBottom(toLeft(center)))`.
2. Passe `0.28` como segundo argumento de `toLeft`. Deixe as outras opções de layout intactas.

```ts
return toRight(toBottom(toLeft(center, 0.28)))
```

3. Compile a interface e rode os testes a partir da raiz do código-fonte.

```powershell
npm.cmd run build
npm.cmd test
node tests/refinement.mjs
```

4. Abra `dist/index.html` ou reinicie a versão Windows compilada. No seletor de layout, use **Restaurar layout**. Uma disposição salva anteriormente conserva as proporções antigas até essa ação.
5. A Hierarquia ocupa agora 28% do espaço compartilhado com a Cena, descontados o Inspetor e a divisória. Arraste a divisão e clique duas vezes nela para testar o retorno à nova proporção. Em uma janela estreita, os tamanhos mínimos podem limitar o resultado.

Para desfazer o experimento, retire o segundo argumento, recompile e restaure o layout novamente. Se prefere apenas personalizar seu próprio computador, arraste os painéis e escolha **Salvar layout…**. Veja [Área de trabalho](Area-de-trabalho.md).

## Como o editor calcula os retângulos

A disposição é uma árvore. Uma folha `Stack` lista as abas e registra qual delas está visível. Uma ramificação `Split` divide um retângulo em dois na horizontal (`x`) ou na vertical (`y`). A fração `ratio` define o espaço do primeiro filho. O campo `initial` guarda a divisão de referência.

Em `editor/workspace-layout.ts`, `moveTab` devolve uma nova árvore e elimina o grupo que ficou vazio. `activate` abre ou seleciona uma aba. `closeTab` conserva a Cena. `arrangePanels` calcula os retângulos das folhas e as áreas arrastáveis. `validTree` verifica a estrutura recuperada antes de usá-la.

Em `editor/layout.tsx`, `useLayout` transforma eventos de teclado e ponteiro em operações sobre a árvore. A prévia de encaixe existe durante o gesto. Só a soltura válida confirma o novo destino. A maximização altera os retângulos visíveis e preserva a composição. Ao iniciar a partida, o editor guarda a disposição para restaurá-la ao parar.

A configuração local usa `somnium.studio.active.v2` para a disposição atual e `somnium.studio.layouts.v2` para as cópias com nome. A gravação dessas preferências passa por `editor/storage.ts`. Os arquivos `.somnium` guardam o jogo. Transferir um projeto para outro computador preserva a organização escolhida em cada máquina.

## Onde mexer

| Alteração | Comece aqui |
| --- | --- |
| Mudar nomes e proporções iniciais | `editor/workspace-layout.ts`, em `presetNames` e `preset` |
| Alterar a faixa de encaixe, os atalhos de aba ou as divisórias | `editor/layout.tsx` |
| Mostrar conteúdo e ligar comandos aos painéis | `editor/workspace.tsx` |
| Ajustar cores, altura das abas e controles | `editor/studio.css` e `editor/navigation.css` |
| Mudar a busca geral ou a interpretação de um filtro | `editor/global-search.tsx` e `editor/browser-search.ts` |
| Editar componentes ou criar uma ação de cabeçalho | `editor/inspector.tsx`, `editor/inspector-controls.tsx` e `editor/inspector-actions.tsx` |
| Editar vários objetos e agrupar um gesto no histórico | `editor/selection.ts`, `editor/multi-inspector.tsx`, `editor/group-motion.ts` e `editor/history.ts` |
| Alterar os cálculos da câmera de edição e os gestos | `editor/scene-camera.ts` e `editor/scene-navigation.ts` |
| Alterar a visibilidade de edição, o gizmo ou os indicadores | `editor/viewport.tsx`, `editor/scene-overlays.tsx` e `editor/orientation.tsx` |
| Oferecer um formato adicional no Jogo | `editor/game-view.tsx`, em `presetSizes` |
| Adicionar uma medida de desempenho | `player/session.ts` e `editor/diagnostics.tsx` |

## Criar um layout adicional

Adicione uma chave a `presetNames` e uma condição em `preset` antes do retorno final. Por exemplo, o trecho abaixo coloca a Hierarquia à esquerda e o grupo de arquivos abaixo das outras duas áreas. Use uma chave nova como `arte` com o nome **Arte**.

```ts
if (key === 'arte') return toLeft(toBottom(toRight(center), 0.65), 0.20)
```

Coloque cada aba em um só grupo e mantenha identificadores distintos nas divisões. Confira se o menu mostra o novo nome. Inclua **Arte** na lista de layouts do teste `tests/refinement.mjs` e confira as janelas estreitas. Para uma nova aba, acrescente também o identificador em `panels`, os textos e ícones em `editor/layout.tsx` e o conteúdo e o comando de abertura em `editor/workspace.tsx`. Defina se o painel aceita interação durante a partida.

## Separar o jogo das ferramentas

A área da Cena e a prévia ficam em camadas próprias. Mover uma aba apenas muda seu retângulo. Com Cena e Jogo visíveis há duas vistas. Uma única sessão de jogo atualiza a simulação. `Session.previewFrame` ajusta o enquadramento e o som da prévia sem gravar outra resolução no projeto.

O cadeado do Inspetor mantém uma referência ao objeto que recebe as edições. A seleção pode continuar mudando. O estado de ocultação da Cena é separado do componente ativo no projeto. Ao alterar esses fluxos, confira seleção, fixação, desfazer e a imagem da câmera em conjunto.

### Modificar a câmera de edição

Cada instância de `View` cria uma `SceneCamera`. A aba Cena passa essa câmera ao desenhar, projetar marcadores, calcular interseções e exibir alças. A aba Jogo, a miniatura e a exportação usam a câmera definida pelo projeto. A vista de edição vive na memória da janela. Ela não entra no arquivo `.somnium` nem no histórico de alterações.

Para mudar a sensação de voo, abra `editor/scene-camera.ts`. A constante `sensitivity` controla os radianos por pixel, `baseSpeed` define a velocidade inicial e `flightSpeed` aplica o fator de Shift. Experimente reduzir `sensitivity` de 0,004 para 0,002, recompile e compare dois arrastes de mesma extensão. O novo giro terá metade do ângulo. Use ponto para escrever um valor decimal no código.

O método `drag` mantém o olho fixo ao olhar e o pivô fixo ao orbitar. A panorâmica desloca os dois no plano da imagem. Para alterar o enquadramento, procure `selectionBounds` e `frame`. A câmera mede os oito cantos da caixa da seleção em seus próprios eixos. O fator `margin` de 1,25 reserva uma folga total de 20% na dimensão limitante. Ao alternar a projeção, `visibleHeight` conserva a escala na profundidade do pivô. O plano da grade e a inserção de recursos consultam `gridAxis` e `gridLevel`.

Os eventos ficam em `editor/scene-navigation.ts`. A vista captura o ponteiro durante o arraste. No voo 3D com o mouse, o navegador também pode conceder o Pointer Lock. Essa transição libera a captura inicial e fixa as coordenadas do ponteiro. A vista passa a ler `movementX` e `movementY` uma única vez por movimento. A resposta pode chegar depois que o usuário solta o botão. Nesse caso a vista devolve o bloqueio ao navegador. Se o navegador negar a permissão, o arraste continua pelas coordenadas da tela.

As teclas de voo têm prioridade sobre os atalhos de ferramentas enquanto o botão direito está pressionado. A soltura do botão, Esc, a perda do bloqueio e a perda de foco encerram o gesto. O menu de vistas e as partes clicáveis do gizmo ficam em `editor/orientation.tsx`.

## Cuidar da seleção múltipla

`pickKeys` resolve intervalos sobre as linhas que a Hierarquia está exibindo. `selectedRoots` separa os membros selecionados das raízes independentes. Duplicar, copiar ou apagar percorre cada subárvore uma vez. O histórico registra a seleção junto da edição. A seleção em si não marca o projeto como alterado.

Na vista 3D, `prepareGroup` guarda as matrizes de mundo de cada raiz e as inversas dos pais. A cada gesto calcula a diferença entre o pivô inicial e o atual. Multiplica essa diferença pela matriz de mundo inicial e converte o resultado para o espaço do pai. O editor verifica se a decomposição permite reconstruir a mesma matriz. Em caso de deformação incompatível, restaura a prévia. Quando o gesto é válido, uma única edição grava o conjunto.

Teste com dois cubos em posições diferentes, um deles filho de um objeto girado. Pressione W e mova ambos pelo eixo X global. Compare o resultado com a edição do campo X local no Inspetor. Os cenários automatizados ficam em `tests/selection.ts` e `tests/multiselect.mjs`.

## Verificar uma alteração

- `npm.cmd test` exercita as estruturas de dados. Os casos de distribuição e movimentação de abas ficam em `tests/layout.ts`.
- Após compilar a interface, `node tests/refinement.mjs` verifica arraste, cancelamento, persistência, maximização, diagnóstico e limites dos painéis.
- `node tests/browsers.mjs`, `node tests/inspector.mjs` e `node tests/overlays.mjs` exercitam os controles especializados.
- `tests/scene-camera.ts` cobre a geometria em `npm.cmd test`. Após o build, `node tests/scene-camera.mjs` compara as matrizes de renderização, a prévia estática do jogo e os dados exportados. Também testa o bloqueio do mouse, a recusa ou demora da permissão, o deslocamento em 2D e a borracha da pintura. O ensaio de inserção em cada plano também roda no aplicativo Windows.
- `npm.cmd run verify -- --desktop` confere o conjunto inteiro, inclusive a edição Windows já compilada. Consulte o [guia de compilação](Compilacao.md) para preparar os binários.

Para estudar os sistemas que alimentam o editor, prossiga para [Por dentro da engine](Arquitetura.md). Para alterar a aparência, consulte [Identidade visual](Identidade.md).
