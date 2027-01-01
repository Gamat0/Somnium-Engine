# Proporções da vista Jogo no Windows

Para conferir a inclinação sem iniciar a simulação, selecione a câmera de jogo na Hierarquia, abra **Jogo** e arraste **Transformação → Rotação X** no Inspetor. A prévia acompanha o valor durante o arrasto de uma câmera. Ao soltar, **Ctrl + Z** desfaz o gesto inteiro. A escala do pai afeta o deslocamento da câmera, e a orientação combina as rotações locais. Por exemplo, sob um Player sem rotação com escala (1, 2, 1), inclinar a câmera em 6° produz uma vista inclinada em 6°.

Abra a aba **Jogo** e clique no primeiro botão da barra, inicialmente **Projeto**. Para comparar o enquadramento com a Cena, use **Janela → Dividir área de trabalho** e escolha **Lado a lado** ou **Uma acima da outra**. Quando Jogo ocupa o segundo painel, o seletor fica ao lado do nome da aba. Trocar as vistas mantém a proporção escolhida.

| Opção | Efeito na prévia |
| --- | --- |
| **Projeto** | Segue a largura e a altura das [configurações do projeto](Configuracoes-Windows.md). |
| **Ajuste livre** | Preenche o painel. Arraste a divisória para experimentar enquadramentos diferentes. |
| **16:9**, **16:10**, **21:9**, **4:3**, **1:1**, **3:4** e **9:16** | Mantém a proporção escolhida e centraliza a imagem. As áreas que sobram ficam pretas. |
| **Tamanhos de referência** | Usa a proporção de um dos tamanhos de compilação, incluindo HD, Full HD, QHD, 4K, retrato, quadrado, 4:3 e Ultrawide. |
| **Meus formatos** | Reúne os formatos que você salvou no perfil local. Aparece ao salvar o primeiro formato. |

A imagem é renderizada no espaço disponível. Por exemplo, HD e 4K produzem o mesmo enquadramento de 16:9 no mesmo painel. Selecionar 4K não força uma renderização de 3840 × 2160. A resolução do projeto e o perfil de compilação permanecem intactos.

## Prender e soltar o mouse

Ao iniciar ou retomar o teste, o ponteiro fica dentro da parte visível do jogo, inclusive em formatos com faixas pretas. A seta continua visível para clicar nos botões. Se o mouse já estiver na imagem, ele começa no mesmo lugar. Se estiver fora, vai para o centro.

Pressione **Esc** uma vez para usar os painéis sem interromper a partida. Clique na imagem para voltar a prender o mouse. A pausa, a troca para Cena e a saída da janela também liberam o ponteiro. Ao voltar de outra janela, use **Continuar** se o jogo estiver pausado ou clique na imagem se ainda estiver rodando.

Para trabalhar com o mouse livre, abra **Jogo → … → Prender mouse ao jogar** e desmarque a opção. Ela vale para a sessão do editor e não afeta o jogo exportado.

## Mouse FPS

Para alternar entre mira e menus durante a partida, use [Cursor por C#](Cursor-CSharp-Windows.md). Uma atribuição a `Cursor.lockState` substitui o modo inicial do projeto.

Com o teste parado, abra **Jogo → … → Mouse FPS (projeto)** e salve com **Ctrl+S**. Na Web, use o botão de mira **Mouse FPS (projeto)** na barra de Jogo. A opção é salva no projeto e acompanha as próximas exportações para Windows e Web. Ativá-la também liga **Prender mouse ao jogar** na prévia.

Pressione **F5**. O ponteiro fica invisível no centro da imagem. Com um controlador em primeira pessoa, basta mover o mouse para olhar ao redor, sem segurar o botão direito. A opção não cria nem substitui o controlador. **Esc** libera o mouse. O primeiro clique na imagem recupera a captura sem disparar. A pausa e a perda de foco também liberam o ponteiro. Na Web, o navegador pode exigir um clique para iniciar a captura.

Para voltar ao ponteiro visível em menus e jogos de apontar, pare o teste e desmarque **Mouse FPS (projeto)**. A preferência **Prender mouse ao jogar** continua disponível para testar com o mouse livre sem alterar a exportação.

## Pausar e inspecionar um quadro

Use **Ctrl+P** ou **F5** para entrar no modo de jogo. **Ctrl+Shift+P** pausa ou continua a partida. **Ctrl+Alt+P** avança um único quadro e mantém a pausa. Assim você pode observar uma colisão ou uma animação passo a passo. Solte a tecla e pressione novamente para o quadro seguinte. A tecla **P** também alterna a pausa.

Para retornar à edição, pressione **Ctrl+P** ou **F5**. Com o mouse livre, **Esc** também encerra o teste. A Somnium restaura o painel e a aba que estavam em uso antes da partida. Você pode alterar as combinações de reprodução na seção **Ferramentas** da janela de atalhos.

## Testar um celular em retrato

1. Escolha **Novo formato…**. Digite `Celular` em **Nome**, `1080` em **Largura** e `2400` em **Altura**. A miniatura mostra a proporção 9:20.
2. Clique em **Inverter** para comparar com a orientação horizontal. Inverta novamente e clique em **Salvar e usar** ou pressione Enter.
3. Abra outro projeto e selecione **Meus formatos → Celular** para reutilizar a proporção. Para excluí-la, selecione o formato, abra o menu novamente e confirme **Remover formato atual…**. A vista volta a **Projeto**.

O perfil aceita até 32 formatos com nomes únicos de até 32 caracteres. Cada dimensão aceita inteiros de 1 a 16384. A proporção deve ficar entre 1:32 e 32:1. Os valores também podem ser escritos como uma razão simples, por exemplo, largura 9 e altura 20.

## Salvar o enquadramento

Use **Janela → Salvar layout…** e **Janela → Carregar layout…**. O layout inclui a proporção escolhida. Se um formato personalizado foi removido ou o layout veio de outro computador, a vista usa as dimensões salvas no próprio layout. Escolha **Salvar formato do layout…** para adicioná-lo ao perfil local.

Os layouts anteriores continuam aceitando os tamanhos de referência originais. Os formatos personalizados ficam em `Documentos\Somnium\Preferencias\FormatosJogo.json` e não são enviados com o jogo.
