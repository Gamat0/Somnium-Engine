# Estação Boreal

Uma tempestade em Nix interrompeu o contato com a nave de resgate. Da eclusa, você ainda consegue vê-la pela janela do observatório. Restaure a energia dos três relés e use o transmissor para enviar o pedido de socorro.

## Controles e objetivo

Abra **Estação Boreal** nos modelos do Hub. Pressione **F5** para jogar a cena.

| Comando | Ação |
| --- | --- |
| W, A, S, D ou setas | Andar em relação à direção da câmera |
| Botão direito pressionado e movimento do mouse | Olhar ao redor |
| J e L | Virar à esquerda e à direita |
| I e K | Olhar para cima e para baixo |
| E ou Enter | Usar o primeiro painel sob a mira a até três unidades |
| P | Pausar ou continuar |

A mira é o ponto branco no centro da tela. A indicação **E · Usar painel** aparece quando há um painel ao alcance. O visor mostra a quantidade de relés ligados e a próxima tarefa.

1. Ative os relés **01** e **02**. A ordem é livre. O anel muda de âmbar para verde-água e um som confirma cada conexão.
2. A comporta com o nome **BOREAL** desce. Siga as faixas azuis até o observatório.
3. Acione o relé **03** à esquerda da antena.
4. Aponte para o painel **TX** abaixo dos anéis giratórios e pressione **E**. A barra de transmissão leva dois segundos para completar. O resgate está confirmado quando aparece a mensagem de vitória.

## Um percurso só com o teclado

Comece uma partida sem girar a câmera. Solte cada tecla antes de usar a próxima. Os corrimãos e os painéis servem de referência para parar.

| Etapa | Teclas e ponto de parada |
| --- | --- |
| Relé 01 | Segure **A** até o corrimão esquerdo, depois **W** até o painel. Toque em **E** |
| Relé 02 | Segure **D** até o corrimão direito. Toque em **E** |
| Passarela | Segure **A** por cerca de um segundo até centralizar a mira em TX. Segure **W** até chegar ao transmissor |
| Relé 03 | Segure **A** até o corrimão esquerdo. Toque em **E** |
| Transmissor | Segure **D** por cerca de um segundo até ver TX na mira. Toque em **E** e aguarde |

Se passar do centro, use toques curtos em A ou D. Tentar transmitir antes de ligar o terceiro relé mostra o objetivo que falta. Usar um painel já ligado preserva a pontuação.

## Recupere os registros de voo

Há um segundo desfecho. Leia os dois gravadores de faixa lilás antes de iniciar a transmissão. Eles não alteram os três pontos da missão.

- **LOG 01** fica na porta da eclusa, atrás da posição inicial. Mantenha **J** por cerca de um segundo e meio para dar meia-volta, pressione **E** e use **L** para voltar à orientação inicial.
- **LOG 02** fica no observatório, à direita de TX. Depois de ativar o relé **03**, atravesse a plataforma com **D** até o corrimão direito. Leia o registro com **E** e volte ao centro com **A**.

Com os dois registros recuperados, o sinal leva também os dados científicos de Nix. Você pode ler uma mensagem novamente sem duplicar a contagem.

## Estude os componentes C#

Em **Projeto → Scripts**, abra os quatro arquivos. Selecione **TX · Transmissor** na Hierarquia para ver dois componentes C# no mesmo objeto. Selecione um dos relés para comparar seus valores no Inspetor.

| Arquivo | Responsabilidade |
| --- | --- |
| `BorealRelay.cs` | As três instâncias recebem `OnInteract`. Cada uma informa seu `channel` à missão e recolore os indicadores dos filhos |
| `BorealMission.cs` | Controla a comporta, verifica a mira, altera o objetivo e acompanha a transmissão até a vitória |
| `BorealAntenna.cs` | Gira as bobinas em `LateUpdate` e ajusta a potência da luz conforme os relés são conectados |
| `BorealArchive.cs` | Mostra os registros e usa a variável de partida `records` para habilitar o desfecho adicional |

O campo `transmitter` dos relés aponta para o objeto TX. Em `Awake`, cada relé chama `GetComponent<BorealMission>()` nesse objeto. O transmissor localiza `BorealAntenna` em si mesmo. Essa ligação permite que a missão controle o farol sem conhecer os detalhes das peças móveis.

O campo `indicator` aponta para um grupo de peças. `GetComponentsInChildren<Renderer>()` permite trocar a cor de todas elas de uma vez. A etiqueta `boreal-panel` identifica os alvos da dica de interação. A barreira e os consoles usam colisores na raiz, enquanto os componentes visuais usam posições locais.

## Experimentos no Inspetor

Pare a partida antes de editar. Em **TX · Transmissor**, mude `transmissionSeconds` de 2 para 5 e observe a barra. Experimente dobrar `degreesPerSecond` para comparar a rotação da antena. No **Relé 02**, altere a cor `online` e confirme que os outros relés mantêm seus próprios valores.

O [guia de C#](CSharp.md) explica os métodos e os campos desses componentes. O [guia de edição em uma IDE](IDE.md) mostra como alterar a velocidade da antena no Visual Studio ou VS Code e trazer a mudança de volta ao editor.

A estação usa português do Brasil e inglês. As chaves com `@` pertencem à tabela de traduções do projeto. O texto do visor combina as traduções com `{score}` e `{signal}`. A primeira variável mostra os pontos e a segunda recebe o percentual da transmissão.

## Verificação por passos de simulação

O teste `tests/boreal-unit.ts` exercita duas ordens de ativação, a leitura repetida dos registros, o reinício e os dois finais. Para reproduzir o percurso principal em passos de 1/60 s, use a sequência abaixo. Cada número indica por quantos passos a tecla fica pressionada. A última espera ocorre sem entrada.

```text
A 68   W 70   E 1   D 132   E 1   A 60   W 155
A 70   E 1    D 60  E 1     esperar 125
```

Ao final, `score` vale 3, `signal` vale 100 e o estado da partida é `won`.
