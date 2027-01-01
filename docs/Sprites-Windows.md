# Folhas de sprites no editor para Windows

Abra **Folha de sprites** com o jogo parado. Com um sprite selecionado, a janela carrega a imagem e o intervalo desse objeto. Se outro tipo de objeto estiver selecionado, a janela oferece **+ Novo sprite na cena** e os sprites existentes. A criação deixa intactos os demais objetos.

1. Em **Objeto**, escolha o destino. Em **Imagem**, selecione um recurso do projeto. Também é possível usar **Importar imagem** ou arrastar um arquivo local para a área da grade.
2. Informe a quantidade de **Colunas** e **Linhas**. A folha usa células uniformes e numeração a partir do zero, da esquerda para a direita e de cima para baixo. A visualização avisa quando a divisão gera células fracionárias.
3. Arraste da primeira à última célula para selecionar a animação. Também é possível definir **Início** e **Fim** diretamente. A faixa azul da régua representa o intervalo. O traço amarelo indica o quadro atual.
4. Defina **FPS** entre 0 e 120. Em 0, a imagem permanece no início. **Repetir** reinicia o ciclo e **Ida e volta** percorre os quadros em sentido inverso sem duplicar as extremidades. Desmarque **Repetir** para encerrar no último quadro ou, com ida e volta, no primeiro.
5. Para usar só uma célula, dê dois cliques nela ou marque **Fixar quadro atual**. Esse quadro pode estar fora do intervalo. Desmarque a opção para retomar a animação.
6. **Ajustar escala X à proporção da célula** mantém a escala vertical e o sentido do eixo horizontal. A opção começa marcada para um sprite novo e desmarcada para objetos existentes.
7. Clique em **Criar sprite** ou **Aplicar**. O recurso local escolhido e os ajustes do objeto entram juntos no histórico. Salve o projeto na janela principal.

| Operação | Controle |
| --- | --- |
| Visualizar uma célula | Clique na grade, arraste na régua ou use o campo Quadro |
| Escolher início e fim | Ctrl + clique e Shift + clique, respectivamente |
| Opções de célula | Botão direito na grade |
| Iniciar ou pausar a prévia | Espaço |
| Quadro anterior ou seguinte | Setas horizontais com foco na grade |
| Início e fim do intervalo | Home e End |
| Ampliar e mover a folha | Roda e arraste com o botão central |
| Exibir a imagem no tamanho original | 1:1 |
| Enquadrar toda a folha | F ou Enquadrar |
| Desfazer e refazer na janela | Ctrl + Z e Ctrl + Y |
| Aplicar e fechar | Ctrl + S na janela de sprites |

A imagem do projeto fica incorporada ao arquivo `.somnium`. O editor não altera a imagem original do disco. São aceitos PNG, JPEG, GIF e WebP de até 32 MiB conforme os codecs do Windows. A folha usa a primeira imagem decodificada, inclusive em GIFs. As dimensões máximas da grade são 512 colunas e 512 linhas, com pelo menos um pixel por dimensão de cada célula.

A prévia mostra os pixels da textura antes da tonalidade e da opacidade da malha. A função `SceneData.TextureRegion` calcula o quadro usado tanto pela janela como pelo renderizador Direct3D 12. Folhas antigas de uma linha são reconhecidas por `frames`. Ao aplicar, o editor grava `mesh.sheet`, `mesh.fps` e `mesh.frames = 1`.

## Verificação

Após compilar o pacote nativo, execute `node tests/windows-authoring.mjs`. O teste gera uma folha de oito quadros, importa, edita e reabre um projeto temporário. Também confere os seis comportamentos de reprodução e os pixels centrais das oito células renderizadas em Direct3D 12 pelo WARP. O comando imprime o local da captura da janela.
