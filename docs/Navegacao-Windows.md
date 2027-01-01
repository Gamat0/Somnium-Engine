# Vista de cena no Windows

A aba **Cena** usa a câmera do editor. Navegar, trocar de projeção ou ocultar a grade só muda o que você vê enquanto edita. Para gravar o enquadramento, abra o botão de câmera no canto inferior da vista.

## Selecionar e transformar

Clique em uma malha ou arraste a partir de uma área vazia para selecionar os pivôs dentro do retângulo. **Ctrl** ou **Shift** ao clicar alterna a seleção do objeto. Com a mesma tecla, o retângulo acrescenta objetos. O contorno laranja acompanha a parte visível das malhas selecionadas e de seus filhos. A cor do material permanece visível. O contorno não entra na aba Jogo nem nas exportações. Um clique no vazio limpa a seleção.

| Tecla | Ferramenta | Como usar |
| --- | --- | --- |
| Q | Mão | Arraste para deslocar a vista. |
| W | Mover | Puxe uma seta para deslocar em um eixo ou o centro para mover no plano da vista. |
| E | Rotacionar | Arraste um arco em torno do eixo colorido ou o centro para girar no plano da vista. |
| R | Escalar | Puxe um quadrado para escalar no eixo da malha. O centro aplica escala uniforme. |
| T | Retângulo | Com um objeto selecionado, arraste as bordas ou os cantos no plano XY local. A borda oposta permanece fixa. |
| Y | Transformar | Combina setas, quadrados e arcos na mesma ferramenta. |
| X | Eixos | Alterna entre eixos globais e locais de movimento e rotação. |
| F | Enquadrar | Centraliza a seleção incluindo os descendentes. Um duplo clique também enquadra o objeto. |
| Shift + F | Acompanhar seleção | Enquadra a seleção e acompanha o movimento. Pressione de novo para soltar. |
| Esc | Cancelar | Restaura a transformação em curso ou fecha o menu da vista. |

Os eixos **X**, **Y** e **Z** aparecem em vermelho, verde e azul. O cubo acima da barra esquerda escolhe o referencial e o pivô ativo ou centro do grupo. Ao transformar pai e filho selecionados juntos, o filho acompanha o pai uma vez. Cada gesto concluído gera uma única entrada no histórico de desfazer.

Durante o arraste, segure **Shift** para ajuste fino ou **Ctrl** para encaixe incremental. O último botão da barra esquerda mantém o encaixe ligado. Na barra inferior, abra os controles deslizantes para ajustar o intervalo de movimento e a distância entre as linhas da grade. A rotação encaixa em passos de 15° e a escala em 10%.

## Acompanhar um objeto em movimento

Na aba **Cena**, selecione um objeto ativo e visível e pressione **Shift+F**. Também é possível escolher **GameObject > Acompanhar seleção** ou abrir o menu da câmera na barra inferior da vista. A mira de enquadramento fica acesa durante o acompanhamento. O atalho segue a [navegação da vista Cena na Unity 6.7](https://docs.unity.com/en-us/engine/6000.7/manual/unity-editor/editor-windows-views-reference/using-the-scene-view/scene-view-navigation).

Mova o objeto ou um de seus pais. A vista acompanha a posição mundial e conserva o ângulo escolhido. Ao arrastar uma alça, a vista espera você soltar o botão para acompanhar o resultado. Para um grupo, escolha **Centro** ou **Pivô** antes de ativar o acompanhamento. Centro segue o meio dos pivôs selecionados. Pivô segue o objeto ativo.

- **Ajustar o enquadramento** funciona com a roda e a órbita. Durante o acompanhamento, o zoom mantém o centro da vista mesmo com o ponteiro fora dele.
- **Soltar a câmera** é possível com outro **Shift+F** ou com um clique na mira acesa. **F** solta e enquadra uma vez. Trocar a seleção, deslocar a vista com o botão do meio, voar ou ocultar o alvo também libera a trava.
- **Observar a simulação** funciona em **Janela > Dividir área de trabalho > Lado a lado**. Ative o acompanhamento na Cena antes de clicar em **Jogar**. A aba Jogo usa sua própria câmera. A Cena acompanha o movimento, inclusive durante um avanço de quadro em pausa. **Parar** recupera o enquadramento anterior.

O acompanhamento altera apenas a vista de edição. Para mover a câmera do jogo até essa vista, use **Ctrl+Shift+F**. Para fazer a câmera do jogo seguir um alvo durante a partida, consulte [Câmera no Inspetor](Camera-Windows.md).

## Navegar

| Comando | Resultado |
| --- | --- |
| Botão central ou Shift + botão direito | Deslocar a vista |
| Roda ou Alt + botão direito | Aproximar e afastar em torno do cursor |
| Alt + botão esquerdo em 3D | Orbitar em torno do centro da vista |
| Botão direito em 3D ortográfico | Orbitar em torno do pivô com o cursor capturado. Solte o botão para usar a roda e ajustar o zoom. |
| Botão direito em perspectiva | Olhar livremente e voar com WASD. Q desce e E sobe. A roda muda a velocidade. Pressione Shift depois do botão direito para acelerar. |
| Home | Restaurar a vista inicial da cena |
| G | Alternar a grade |
| Num 5 | Alternar entre perspectiva e ortográfica |
| Num 1, Num 3 ou Num 7 | Alinhar com Z, X ou Y. Acrescente Ctrl para o lado oposto. |
| Ctrl + Shift + F | Alinhar a câmera do jogo com a vista atual. Esta ação altera a cena e pode ser desfeita. |

No canto superior direito, clique nos cones para alinhar com os eixos, no cubo central ou no texto para trocar de projeção e no cadeado para bloquear a orientação. Em 2D ortográfico, arrastar com o botão direito desloca a vista.

Para girar em torno de um grupo, selecione os objetos e pressione **F**. Ajuste o centro com o botão do meio. Em 3D ortográfico, segure o botão direito e mova o mouse. O centro, o raio e o zoom permanecem fixos, mesmo depois de mudar a seleção. Solte o botão, pressione **Esc** ou troque de janela para liberar o cursor. **Salvar vista inicial** guarda também a distância ao pivô. Em vistas antigas sem essa informação, o editor usa o plano que passa pela origem quando ele está à frente da câmera.

Os botões inferiores controlam pivô, enquadramento, encaixe, grade, iluminação, céu, partículas e alças. Clique no puxador de uma das barras para recolhê-la ou reabri-la. No menu da câmera, **Vista da câmera de jogo** adota o enquadramento do jogo. **Salvar vista inicial** registra a vista atual do editor em `scene.editorView`. Salve o projeto para manter essa mudança.

## Favoritos de câmera

Para guardar a vista atual, escolha **Cena > Salvar enquadramento…**, dê um nome à vista e pressione **Enter**. Use **Ctrl+B** ou **Cena > Favoritos de câmera…** para abrir a lista da cena. Cada favorito guarda posição, rotação, distância de foco, projeção, campo de visão, zoom ortográfico e modo 2D ou 3D.

| Na janela de favoritos | Ação |
| --- | --- |
| ↑ e ↓, Home e End, Page Up e Page Down | Percorrer a lista |
| Enter, duplo clique ou botão de mira | Restaurar o enquadramento |
| 1 a 9 na fileira superior | Abrir diretamente um dos primeiros nove favoritos |
| Ctrl+N | Salvar a vista com outro nome |
| Ctrl+U | Atualizar o favorito selecionado com a vista atual |
| F2 | Renomear |
| Delete | Remover |
| Esc | Cancelar a edição ou fechar a lista |

Confirme as alterações com **Enter**. Na prévia da aba **Jogo**, restaurar um favorito volta à aba **Cena**. Se o cadeado de orientação estiver ativo, desbloqueie-o para mudar a rotação ou o modo 2D. Solte o botão do mouse antes de abrir a lista durante a navegação. Os favoritos ficam indisponíveis durante uma partida.

O perfil local guarda até 64 favoritos por cena em `Documentos/Somnium/Preferencias/FavoritosDeCamera`, separados pelos identificadores do projeto e da cena. Os favoritos preservam o arquivo `.somnium`, a câmera de jogo, a vista inicial e o histórico de desfazer. Para compartilhar o enquadramento inicial com o projeto, use **Salvar vista inicial** no menu da câmera e salve o projeto.

## Navegação livre

Na aba **Cena**, use **Num 5** para alternar entre as projeções. Com um objeto selecionado, **F** enquadra a seleção. Em 3D ortográfico, arraste com o botão direito para girar em torno do pivô. A órbita mantém o zoom e o pivô, mesmo ao dar várias voltas. **Shift + botão direito** desloca a vista e **Alt + botão direito** aproxima ou afasta. Com a [vista 2D](Vista-2D-Windows.md) ligada, o botão direito desloca a vista no plano XY.

Em perspectiva, segure o botão direito para voar. O cursor fica oculto e preso enquanto você olha ao redor. É possível dar várias voltas na horizontal sem atingir a borda da tela. A inclinação vertical vai de −89,9° a +89,9°. Ao soltar o botão ou pressionar **Esc**, o cursor reaparece no ponto do clique e a câmera permanece no novo enquadramento. Trocar de janela também encerra o voo.

- **W** e **S** acompanham a direção do olhar. **A** e **D** deslocam a câmera lateralmente. **Q** e **E** seguem o eixo vertical do mundo, inclusive quando você olha para baixo.
- Gire a roda durante o voo para ajustar a velocidade. A faixa no alto da vista mostra o valor em unidades por segundo. O ajuste vai de 0,05 a 500 u/s. A velocidade inicial é 8 u/s e independe da distância até a seleção.
- Para acelerar temporariamente, mantenha o botão direito pressionado e só então aperte **Shift**. Se **Shift** já estiver pressionado no início do gesto, o mouse desloca a vista no plano da tela.
- Na barra inferior, abra **Câmera → Navegação livre…**. Use **−** e **+** para ajustar a velocidade, a sensibilidade do olhar e o **Impulso Shift**. O impulso começa em 3× e vai de 1× a 8×. **Inverter eixo Y** troca o sentido do movimento vertical do mouse. **Restaurar padrões** recupera os ajustes iniciais.
- Ative **Suavizar deslocamento** para acelerar e frear gradualmente com as teclas. A rotação acompanha o mouse de imediato. Para interromper a frenagem e parar no ponto atual, solte o botão direito ou pressione **Esc**. Mudar de aba, sair da janela ou desativar a suavização também interrompe a inércia. A opção vem desligada.
- As preferências ficam no arquivo local `Documentos/Somnium/Preferencias/Navegacao.json`. **Home** restaura o ponto de vista e conserva as preferências.

Em sessões remotas e com dispositivos de posição absoluta, o editor pode recentralizar o cursor oculto durante o voo. O movimento livre usa os planos de corte da edição, mesmo que a câmera do jogo tenha um intervalo mais curto. A prévia do jogo mantém os cortes configurados para ela.

## Câmera e enquadramento

Selecione uma câmera na Hierarquia. Na vista Cena, a Somnium mostra o volume de visão e uma prévia ao vivo na proporção escolhida para o jogo. O cadeado mantém a prévia ao selecionar outro objeto. Use o botão de ampliar para inspecionar detalhes ou clique na imagem para adotar aquele ponto de vista. **Alinhar câmera à vista** move uma câmera desbloqueada. **Olhar pela câmera** só altera a vista de edição.

## Atalhos pessoais

Em **Editar > Atalhos de teclado**, procure um comando, clique duas vezes na linha e pressione a nova combinação. Esc cancela a captura. Se outro comando já tiver a combinação, confirme a troca ou volte à gravação. Use Remover para deixar o comando sem tecla. O menu continua acessível.

**Aplicar** grava as mudanças em `Documentos/Somnium/Preferencias/Atalhos.json`. Elas valem para a edição. A navegação com o botão direito, F11, Esc e os controles da partida têm precedência. A janela também oferece restaurar um atalho ou todo o conjunto.

## Verificar a interface

Após gerar a distribuição nativa no Windows com `npm run native`, execute estes comandos na raiz da Somnium.

```powershell
node tests/windows-viewport.mjs
node tests/windows-viewport.mjs --warp
```

O teste cria uma janela fora da tela, usa o renderizador Direct3D 12 e grava capturas em uma pasta isolada dentro de `build`. Exercita as ferramentas nos três templates e verifica enquadramento, navegação e cancelamento de arraste em todas as cenas dos cinco jogos. Também cobre a [pintura de mapas e escultura de terreno](Terreno-e-Mapas.md). A segunda execução usa o renderizador de software WARP.
