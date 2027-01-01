# Materiais, volumes e diagnóstico gráfico

A Somnium desenha a cena em Direct3D 12 usando C++ e HLSL. A janela de jogo para Windows usa o mesmo renderizador que a prévia. Os gráficos continuam funcionando offline com a pasta de distribuição completa.

Consulte as [medições de sombras, reflexos e bloom](Sombras-D3D12.md) e o guia de [luz global para sprites](Luz-2D-Windows.md). Na migração, o [diagnóstico de qualidade](Pipeline-da-Unity-Windows.md) ajuda a descobrir qual configuração estava ativa no projeto de origem.

## Descarte de faces

No modo automático, o Direct3D 12 descarta o verso dos triângulos dos sólidos 3D antes de executar o shader de pixels. A mesma regra vale para a cor, a máscara de seleção e as sombras. Para uma sombra, o lado visível é determinado pela direção da luz. Para alterar o comportamento de uma malha ou material, use **Faces visíveis** no Inspetor.

Para conferir, crie um **Piso** na **Cena 3D** e leve a câmera da Cena para dentro dele. Em **Malha → Faces visíveis → Automáticas**, você verá o ambiente através do cubo e poderá selecionar objetos além dele. Saia do cubo para ver o piso por fora. Selecione o Piso na Hierarquia para mudar essa opção.

**Frontais** mostra o exterior de um sólido orientado para fora. **Traseiras** permite ver o interior. Use **Ambas** em superfícies que precisam aparecer dos dois lados. Em **Automáticas**, os modelos GLB usam a configuração de cada material e as formas de arte 2D permanecem visíveis de ambos os lados. Se a malha estiver vinculada a um material compartilhado, edite a opção no próprio material.

Essa otimização mantém a geometria e o número de triângulos enviados à GPU. A economia depende da área das faces descartadas e de quantos pixels o teste de profundidade já eliminava. Superfícies voltadas para a câmera podem continuar ocultas por outros objetos.

## Céu e sombras

Para ajustar o [Skybox](Skybox-Windows.md), abra **Iluminação** na vista **Cena**. A direção do disco solar e o mapa de sombras usam a mesma rotação mundial. O céu acompanha a orientação da câmera, sem se deslocar durante o voo. Se a câmera for ortográfica, o céu mantém uma abertura angular fixa.

## Da malha ao material

Escolha um material em Projeto > Materiais. O Inspetor mostra a esfera de prévia. Mude cor, textura, repetição, relevo, suavidade, caráter metálico, emissão e transparência. Arraste o material para uma malha. As alterações de um material compartilhado afetam os objetos vinculados.

Use Ferramentas > Grafo de material para criar operações entre valores, cores, textura, posição, coordenadas UV e tempo. Ligue os nós à saída e confira a prévia. A ligação precisa respeitar os tipos de entrada. Um ciclo inválido impede a aplicação. O Windows compila a expressão para a superfície em HLSL. A exportação para navegador usa a representação do mesmo grafo.

## Mapas de superfície

Em **Detalhes da textura**, selecione as imagens de normal tangente, metal e rugosidade, oclusão e emissão. O GLB usa os mesmos canais para materiais baseados no primeiro conjunto de UVs. Os mapas de dados permanecem lineares. As cores de base e emissão usam sRGB. Um mapa de emissão modula a cor de emissão do material, portanto escolha uma cor diferente de preto para enxergá-lo.

1. No material, clique em **Gerar mapas de superfície**. Escolha uma imagem de altura e o canal que representa o relevo. **Bordas contínuas** funciona bem em superfícies repetidas. **Inverter eixo Y** troca a direção do canal verde.
2. Em **Combinar oclusão, rugosidade e metal**, o vermelho armazena oclusão, o verde armazena rugosidade e o azul armazena o fator metálico. Escolha imagens ou valores constantes de 0 a 255. Inverta uma textura de suavidade para produzir rugosidade.
3. Arraste a esfera para avaliar a luz. Escolha o maior lado da imagem entre 256 e 2048 pixels. A primeira imagem escolhida define a proporção. **Criar textura** gera um PNG novo, preserva os recursos originais e pode aplicar o mapa ao material em uma única operação de desfazer.

Ao gerar o mapa normal e aplicá-lo, o editor zera o relevo calculado por luminância. Ao aplicar o mapa combinado, ajusta os fatores multiplicativos para 1. Outros modelos de iluminação, UVs secundárias e extensões avançadas do glTF podem exigir adaptação.

## Corrigir cor e criar luz difusa

Abra Ferramentas > Volumes e pós-processamento. Experimente Pôr do sol ou Luar em Predefinições. A tecla Espaço alterna entre Original e Resultado. Escolha Cena ou Jogo para avaliar o efeito em duas câmeras. O histograma mostra a distribuição dos canais vermelho, verde e azul na imagem de prévia.

O controle de exposição atua antes da conversão para o monitor. O brilho difuso, também chamado de bloom, espalha luz a partir de áreas acima do limiar. Uma superfície emissiva ajuda a visualizar o resultado. O espalhamento controla o tamanho da região iluminada. Ajuste cor, contraste, saturação, temperatura e a curva de filme. Use a vinheta e as opções de lente com moderação para preservar a legibilidade.

## Volumes locais

Um volume global afeta a cena toda. Um volume esférico depende da posição da câmera. Escolha + Local, use a posição da câmera como centro e regule o raio. A atenuação cria uma transição suave fora do raio. Um personagem pode entrar na região antes que a câmera tenha entrado.

Há até 16 volumes por cena. Eles se misturam de cima para baixo, com o peso de cada item. Mova um item para baixo para dar a ele maior prioridade. Desligue o olho de uma camada para isolar seu efeito. Use Ctrl + S para aplicar ou Esc para cancelar o rascunho. Salve o projeto no editor para persistir a alteração.

## Conferir o quadro

Em Ferramentas > Modo de desenho, alterne entre iluminação, aramado, aramado sobreposto, albedo, normais, UV, profundidade, rugosidade e metalicidade. Use o Depurador de quadro para percorrer os desenhos da cena, identificar o objeto e isolar a geometria até aquele ponto. A lista mostra operações da Somnium, sem detalhar os comandos internos do driver.

F9 exibe o Profiler. Compare os tempos de simulação, preparação e GPU. A medição da GPU usa consultas de tempo Direct3D 12. Exporte a série para CSV e compare cenas nas mesmas dimensões. O modo --warp usa processamento por software e serve para comparar o resultado visual.

## Objetos fora da câmera

O renderizador em C++ calcula os limites da geometria ao receber uma malha, inclusive quando os vértices de uma animação mudam. Antes de agrupar instâncias, compara a caixa transformada com os seis planos do campo de visão. Se a peça estiver inteiramente fora, pula o desenho de cor. A peça ainda pode projetar sombra sobre o que está à vista. As partículas, o fundo e a interface têm transformações próprias e seguem caminhos separados.

A coluna `frustum_culled` registra quantos desenhos de cor foram descartados. A contagem de triângulos da cena inclui a geometria encaminhada pelo editor antes do descarte. O Depurador de quadro desliga o descarte e o agrupamento de instâncias para permitir a inspeção individual de comandos. Objetos atrás de uma parede que ainda caibam no campo de visão passam pelo teste normal de profundidade.


## Instâncias e luzes por bloco

Desenhos opacos consecutivos com a mesma malha, superfície, mapas, programa e estado podem compartilhar um lote de GPU. Cada instância mantém sua própria transformação, cor e UVs. O contador de desenhos representa os objetos enviados. Os lotes representam os comandos depois do agrupamento. A transparência mantém a ordem de profundidade. O depurador de quadro desliga o agrupamento para identificar os desenhos.

Com até quatro luzes locais sem penumbra, o caminho direto lê as fontes do quadro. Para mais luzes ou refletores com penumbra, o C++ projeta os limites de alcance em blocos de 32 × 32 pixels. O HLSL lê a máscara de fontes de cada bloco. São aceitas até 256 luzes locais. No CSV do Profiler, `light_tile_pairs` indica a soma dos blocos alcançados por cada luz. Uma fonte grande ou que cruza o plano do olho pode cobrir a tela toda. A fonte direcional principal usa um mapa de sombra próprio.

## Alterar o renderizador

O módulo nativo compila Shaders/Scene.hlsl. Mantenha uma cópia do arquivo funcional e use Ferramentas > Recompilar Scene.hlsl depois de editar. O alvo da cena mantém cor linear em RGBA de 16 bits flutuantes por canal. O renderizador resolve a suavização de bordas antes das passagens de brilho e do mapeamento para a tela. A interface do jogo é desenhada depois dos efeitos para manter a leitura.

Para alterar as estruturas de dados, confira Renderer.h e seus equivalentes no código C#. A edição Web continua usando WebGL 2 com conversão de trechos compatíveis. Ao editar os blocos compartilhados, teste também a exportação HTML.
