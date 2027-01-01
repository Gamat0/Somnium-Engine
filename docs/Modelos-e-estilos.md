# Experimentar um modelo antes de criar o projeto

No Hub, abra **Novo projeto**, escolha um dos oito jogos e compare as quatro imagens do mesmo enquadramento. Pressione **F5** ou clique em **Testar modelo** para jogar com o estilo escolhido. No Windows, a prévia abre em uma janela independente com Direct3D 12. Na Web, feche a prévia para voltar à seleção.

Enquanto você testa, o Hub deixa a biblioteca intacta. O progresso dessa partida é temporário. Para editar a fase, feche a prévia, informe o nome e selecione **Criar projeto**. A cópia começa na cena inicial e inclui os scripts, as imagens, os sons e os materiais usados pelo jogo. As cenas básicas, os estudos e os modelos pessoais ficam fora desse modo de teste.

## Qual projeto escolher

| Modelo | O que experimentar | Controles |
| --- | --- | --- |
| [Jardim das Marés](Jardim-das-mares.md) | Guie Cora por sete ilhas. Mude o salto, os pontos de retorno ou a velocidade do panorama. | A/D ou setas e Espaço |
| [Mirante do Sol](Mirante-do-sol.md) | Alinhe os dois relógios. Inspecione os pivôs das agulhas e o movimento da ponte. | WASD, botão direito ou IJKL, E e H |
| [Prisma](Prisma.md) | Redesenhe uma arena e o caminho até os quatro cristais. | WASD ou setas e Espaço |
| As Duas Portas | Compare a regra da porta trancada com a que move a porta livre. | WASD e E |
| Rota das Estrelas | Mude a distância entre plataformas e teste a altura do salto. | A/D e Espaço |
| Ilhas de Âmbar | Reposicione cristais e experimente o portal de saída. | WASD e Espaço |
| [Órbita Zero](Orbita.md) | Ajuste as ondas de sondas e confira o placar. | Enter, A/D e Espaço ou F |
| [Estação Boreal](Boreal.md) | Repare os três relés e mude os textos dos registros. | WASD, botão direito e E |

Consulte [Exemplos](Exemplos.md) para localizar os componentes de cada jogo.

## Comparar estilos

- **Ctrl + 1 · Original** mantém a iluminação e os volumes que fazem parte do modelo.
- **Ctrl + 2 · Âmbar** aquece as luzes e cria um halo dourado. Observe as janelas do Mirante.
- **Ctrl + 3 · Luar** reduz a exposição e tinge os reflexos de azul. Veja a linha do horizonte no Jardim.
- **Ctrl + 4 · Noir** combina preto e branco, grão, vinheta e uma distorção suave da lente.

Cada estilo adicional cria um volume global independente em cada cena. Os materiais e as imagens originais ficam preservados. A capa mostra um quadro de referência. Durante o jogo a câmera, as luzes e o enquadramento podem mudar.

## Ajustar o resultado no editor

1. Crie uma cópia com **Luar**. Abra **Volumes e pós-processamento** no Inspetor da cena. Na Web, clique no fundo da cena para tirar a seleção de objetos.
2. Escolha **Estilo • Luar**. Reduza o peso para 0,5 e compare com o volume desligado. Um peso zero deixa os outros volumes da cena atuarem sozinhos.
3. Desmarque apenas a substituição de exposição. A cena recupera a exposição anterior e mantém a cor do estilo. Experimente a cor de brilho e o centro da lente. Salve com **Ctrl + S**.
4. Para preservar uma composição de trabalho na Web, abra **Vista inicial → Salvar vista inicial** na barra da Cena. Navegue e use **Restaurar vista inicial**. Remover a vista volta ao enquadramento padrão. A câmera usada pelo jogador é independente.

O limite de 16 volumes inclui as cenas aditivas. Para controlar os efeitos durante o jogo, consulte [Volumes em C#](Volumes-CSharp.md).
