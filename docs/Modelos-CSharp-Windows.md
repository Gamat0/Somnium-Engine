# Modelos de componente C# no Windows

A galeria oferece doze componentes editáveis para começar uma mecânica na Somnium. Cada modelo gera um arquivo `.cs` que herda de `SomniumBehaviour`. Você pode ler o código, mudar o nome da classe e conferir os campos que aparecerão no Inspetor antes de alterar o projeto.

## Criar um componente

1. Pare o jogo e selecione o objeto na Hierarquia. Para criar só o arquivo, deixe a seleção vazia.
2. Abra **Ferramentas → Scripts C# → Modelos de componente**. Confira **Destino ao aplicar** no alto da janela.
3. Escolha uma categoria ou pressione **Ctrl + F** para procurar um modelo. A busca aceita nomes, eventos e campos. Experimente `projetil`, `OnClick` ou `velocidade`. As setas para cima e para baixo trocam a seleção ao pesquisar.
4. Leia **Requisitos** e **Teste rápido**. A galeria avisa sobre alguns componentes ausentes no destino. Cabe a você adicioná-los no Inspetor.
5. Em **Nome da classe**, escolha por exemplo `MoedaDourada`. A prévia e o nome `MoedaDourada.cs` acompanham a alteração. Você pode comparar outros modelos e voltar sem perder esse nome durante a sessão.
6. Clique em **Abrir no editor C#** ou dê dois cliques no modelo. Com o [VS Code](Scripts-Windows.md), a Somnium cria o script e o anexa à seleção ao abrir a IDE. Edite e salve o código com **Ctrl+S**.
7. Volte à Somnium. Se escolheu o editor interno, use **Aplicar** para criar o arquivo e o vínculo. Na janela principal, **Ctrl+Enter** compila os scripts e **Ctrl+S** salva o projeto.
8. Ajuste os campos no Inspetor e inicie a partida com **F5**. Cada instância pode ter valores diferentes.

Cancelar a galeria ou descartar o novo arquivo antes da primeira aplicação preserva o projeto. Depois de aplicar, **Editar → Desfazer** no editor de cena reverte a última operação. Se quiser o mesmo comportamento em outro objeto, anexe o script existente ao novo destino.

## Exemplo com coleta e pontuação

1. Crie um item com **Colisor** e marque **Gatilho**. Selecione o item, abra **Coletar um item** e aplique o componente. Defina `pontos` como `7` no Inspetor.
2. Dê ao jogador um Colisor **Dinâmico** e defina a **Tag** como `Player`. A grafia deve coincidir com `etiqueta`. Confira se a camada e a máscara dos dois corpos permitem o contato.
3. Adicione **Exibir a pontuação** a um objeto com texto de **Interface**. Para testar sem configurar movimento, posicione o jogador dentro do gatilho antes de iniciar.
4. Ao jogar, o item desaparece, a mensagem aparece e o placar registra os sete pontos. Se a partida já tinha pontos, o valor é somado. Pare o jogo para voltar à cena original.

## Acender um grupo de luzes

1. Em uma cena 3D com uma superfície visível, selecione uma luz próxima. Na categoria **Eventos**, aplique **Luz por sinal**. Ajuste a intensidade no Inspetor.
2. Selecione um botão da interface ou uma malha visível. Aplique **Interruptor de luz**. Em **Ao Alternar (bool)**, pressione **+**, arraste a luz para a linha e escolha **LuzPorSinal** e **DefinirLuz** no grupo **Dinâmico**. Para essa configuração, deixe **destino** vazio.
3. Pressione **F5**. O primeiro clique apaga a luz e o segundo restaura a intensidade escolhida. Para começar no escuro, desmarque **ligado** antes de jogar.
4. Para controlar várias luzes, organize-as sob um pai ativo. Anexe o mesmo script `LuzPorSinal.cs` a cada luz e escolha o pai como destino. Cada luz mantém seu próprio valor de intensidade.

Você pode configurar outras respostas em [Eventos no Inspetor](Eventos-no-Inspetor-Windows.md). Para ligar um grupo inteiro com uma única [mensagem para o ramo](Eventos-e-reuso-Windows.md), use o campo **destino**. Evite cadastrar a mesma luz das duas formas se quiser uma só chamada. Se mudar o método `DefinirLuz` no código, revise o vínculo e a chamada a `BroadcastMessage`.

## Catálogo

| Modelo e classe sugerida | Como experimentar | Campos no Inspetor |
| --- | --- | --- |
| Coletar um item · `ItemColetavel` | Use o gatilho e a Tag do exemplo. O item é consumido uma vez. | `etiqueta`, `pontos`, `mensagem` |
| Abrir uma porta · `PortaDeslizante` | Clique na malha ou use a ação `use` perto da porta com o jogador controlado. Outra interação inverte o movimento. Para colisões, prefira um corpo cinemático. | `deslocamento`, `velocidade` |
| Disparar um prefab · `Lancador` | Crie o prefab `Projetil` com um colisor dinâmico na raiz. A ação `fire` lança uma cópia uma unidade à frente do objeto. O script remove o projétil após o intervalo e deixa o dano para a mecânica do seu jogo. | `prefab`, `velocidade`, `duracao` |
| Mover com os eixos · `MovimentoLivre` | Com o mapa padrão, use WASD, setas ou analógico esquerdo. `GetAxisRaw` responde imediatamente às teclas. Para acelerar e frear gradualmente, troque as duas chamadas por `GetAxis`. O plano XY serve para 2D. Marque `planoXZ` para usar o chão em 3D. | `velocidade`, `planoXZ` |
| Plataforma de ida e volta · `PlataformaMovel` | A plataforma percorre quatro unidades em dois segundos e volta. O percurso usa o espaço do pai. Para transportar um personagem, acrescente a lógica de movimento dele. | `percurso`, `segundos` |
| Girar para um alvo · `OlharParaAlvo` | Escolha outro objeto no campo `alvo`. A rotação acompanha a posição dele. Desmarque `horizontal` para acompanhar também a altura. | `alvo`, `grausPorSegundo`, `horizontal` |
| Pulsar uma luz · `LuzPulsante` | Anexe ao objeto com **Luz** e observe uma superfície iluminada. Um ciclo completo leva dois segundos por padrão. | `minimo`, `maximo`, `periodo` |
| Tocar som ao clicar · `SomAoClicar` | Use uma malha ou botão com **Som** e um clipe ou timbre. Desmarque **Iniciar ao jogar** da fonte. O intervalo ignora cliques muito próximos. | `aoIniciar`, `intervalo` |
| Exibir a pontuação · `Placar` | Anexe a um texto de **Interface**. A legenda acompanha `Game.score`. | `prefixo` |
| Contagem regressiva · `ContagemRegressiva` | Defina dois segundos. No fim, o componente exibe a mensagem e se desativa. Marque `encerrar` para terminar a partida com derrota. | `segundos`, `mensagem`, `encerrar` |
| Interruptor de luz · `Interruptor` | Clique na malha ou no botão para alternar a luz ou o grupo selecionado. | `destino`, `ligado` |
| Luz por sinal · `LuzPorSinal` | Anexe a uma luz e use o interruptor para apagar ou restaurar o brilho. | `intensidade` |

No mapa padrão, **E** ou **Enter** acionam `use`. **F** ou o botão principal do mouse acionam `fire`. Consulte [Ações de entrada](Acoes-de-entrada.md) para ajustar o mapa do projeto.

## Nomes e limites

- Use até 80 caracteres. Comece com uma letra ou sublinhado e continue com letras, dígitos ou sublinhados. A extensão `.cs` é opcional no campo.
- Se o nome sugerido estiver ocupado, a galeria tenta um sufixo numérico, como `Placar2`. Ela verifica arquivos sem diferenciar maiúsculas de minúsculas, declarações de tipos comuns, nomes reservados e conflitos com membros do modelo. **Compilar** continua sendo a verificação completa do código.
- O projeto aceita 512 arquivos C# e até 32 MiB de fontes. Cada objeto aceita 64 componentes C#. A galeria gera código da [API Somnium](CSharp-Runtime.md). Os valores da cena ficam nas instâncias anexadas.
- Para inspecionar campos durante a partida, abra o [Monitor C#](Monitor-CSharp-Windows.md). Para exportar as fontes e editar em outra IDE, consulte [Scripts C# no Windows](Scripts-Windows.md).

## Teste local

Na raiz da Somnium, com as dependências de desenvolvimento, a biblioteca de exemplos, a API gerenciada e o runtime do Windows já compilados, execute em PowerShell.

```powershell
node tests/windows-templates.mjs
```

O teste cria uma janela em memória, verifica sugestões de código, pesquisa, nomes, cancelamento, prévia, edição e aplicação de um componente. Ele compila os 12 modelos, compara os 27 campos com os metadados do compilador e executa os comportamentos em uma cena isolada. Confere a intensidade antes e depois de dois cliques e verifica o intervalo entre sons pelo Monitor C# com a sessão muda.

Para gerar as capturas `build/panel-templates.png`, `build/panel-templates-min.png` e `build/panel-events.png`, execute o teste com `SOMNIUM_PANEL_PREVIEW=1`.
