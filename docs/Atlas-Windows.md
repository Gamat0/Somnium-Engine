# Atlas de sprites no Windows

O **Atlas de sprites** reúne imagens em uma folha PNG com células do mesmo tamanho. A janela começa vazia e mantém a montagem local até você decidir o que salvar. O arquivo usa a grade que o componente Sprite da Somnium já lê no Windows e na Web.

## Montar uma sequência

1. Com o jogo parado, abra **Atlas de sprites**. Clique em **Adicionar PNGs…** para selecionar vários arquivos locais. Em **Do projeto…**, marque as texturas na ordem desejada e clique em **Adicionar**. O filtro de busca mantém as marcações anteriores. Cada imagem fornece um quadro inteiro.
2. Arraste um quadro na grade até a posição desejada ou use **Subir** e **Descer**. **A–Z** ordena os nomes por número, colocando “Voo 2” antes de “Voo 10”. **Inverter** troca o sentido da sequência. **Duplicar** prolonga uma pose por mais um quadro. **Retirar** e **Limpar** afetam só a lista da janela.
3. Escolha um nome para a folha. O modo **Auto** de **Colunas** forma uma grade próxima de um quadrado. **Largura** e **Altura** em **Auto** usam as maiores dimensões das imagens, mais a margem dos dois lados. Digite zero para recuperar o valor automático de qualquer um desses três campos.
4. Defina a **Margem** transparente por lado, em pixels. Em uma célula de tamanho fixo a margem fica dentro da célula. O conteúdo é centralizado na horizontal. **Alinhamento** posiciona o conteúdo no centro, na base ou no topo. A base é útil para manter os pés de um personagem na mesma altura.
5. Confira a sequência na área **Animação**. Os botões permitem recuar, reproduzir, pausar e avançar. O campo **Quadro** usa a mesma numeração da grade, começando em zero. Escolha **Quadros/s** de 0 a 120, **Repetir** e **Ida e volta**. Zero mantém o início da sequência no jogo.
6. Use **Salvar PNG…** para exportar apenas a imagem. Para incorporar a folha ao projeto, clique em **Criar recurso**. Marque **Criar sprite na cena** antes de confirmar se quiser também um objeto novo com a proporção da célula, a grade e os ajustes da animação.

As células avançam da esquerda para a direita, de cima para baixo. Com 10 imagens e 4 colunas, a folha tem 3 linhas. As células 10 e 11 ficam transparentes e a animação termina no quadro 9. A imagem PNG armazena os pixels. O componente armazena a grade, o intervalo e o tempo. Para reusar uma folha exportada em outro objeto, defina esses campos no [editor de sprites](Sprites-Windows.md).

## Escolher a escala

| Modo | Resultado |
| --- | --- |
| Tamanho original | Copia os pixels RGBA de 8 bits decodificados pelo Windows. Se uma imagem exceder o espaço disponível, a janela indica o quadro e bloqueia a saída para evitar cortes. |
| Ajustar | Amplia ou reduz cada imagem mantendo a proporção, com arredondamento para pixels inteiros. |
| Esticar | Preenche todo o espaço disponível em ambos os eixos. Pode mudar a proporção. |

Os modos de redimensionamento usam vizinho mais próximo. A grade, os números dos quadros e os fundos claro e quadriculado pertencem à prévia. A saída mantém a transparência. Uma textura do projeto com vários quadros internos, como um GIF, contribui com a primeira imagem decodificada.

## Controles e histórico

| Ação | Controle |
| --- | --- |
| Ampliar perto do ponteiro | Roda do mouse |
| Deslocar a folha | Arrastar com o botão central |
| Conferir a escala de um pixel por pixel de tela | Botão **1:1** |
| Mostrar a folha inteira | **Encaixar** |
| Mover o quadro selecionado | Alt + seta para cima ou para baixo |
| Duplicar ou retirar | Ctrl + D ou Delete |
| Reproduzir ou pausar | Espaço com foco na lista ou grade |
| Desfazer ou refazer a ordem e a composição da lista | Ctrl + Z ou Ctrl + Y com foco fora dos campos de texto e valores |

A lista guarda até 40 alterações locais, sujeitas ao limite de memória das imagens. **Cancelar** descarta a montagem. Um PNG já exportado permanece no disco. Os caminhos dos arquivos de origem ainda na lista são protegidos contra sobrescrita.

A criação valida uma cópia do projeto antes de aplicá-la. O recurso e o novo sprite opcional entram juntos no histórico do editor. Ctrl + Z desfaz os dois em uma operação. Salve o projeto com Ctrl + S. A folha incorporada contém uma cópia dos pixels e permanece independente de alterações posteriores nos PNGs de origem.

## Limites e verificação

A montagem aceita até 4.096 quadros, com até 512 colunas e 512 linhas. A folha comporta até 16.384 pixels por eixo e 67.108.864 pixels ao todo. Esse limite total também vale para o conjunto de imagens de origem. Um PNG local e um PNG incorporado podem ter até 32 MiB cada. O projeto completo deve caber em 96 MiB. A exportação para disco permite uma folha maior que 32 MiB dentro dos limites de dimensões.

Depois de gerar o runtime do Windows, execute `node tests/windows-atlas.mjs` na pasta da Somnium. O ensaio usa desenhos próprios, compara os canais RGBA, verifica ordenação, escala, margens, histórico e persistência, e reproduz os quadros em Direct3D 12 com WARP. A pasta isolada criada em `build/atlas-*` recebe a captura da janela em `Atlas.png` e a folha em `AtlasFolha.png`.
