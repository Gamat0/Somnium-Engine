# Importar subgrafos da Unity

Um arquivo `.shadersubgraph` pode fornecer uma cor, um valor, coordenadas de textura ou uma amostra a outro grafo. Durante a importação, a Somnium avalia as ligações compatíveis e grava o resultado como um material editável. A topologia permanece nos arquivos da Unity. Para atualizar o resultado após modificar um subgrafo de origem, importe o conjunto novamente.

## Trazer um material

1. Em **Recursos → Importar da Unity**, selecione o `.mat`, o `.shadergraph` principal, os `.shadersubgraph` utilizados e as imagens associadas. Mantenha cada arquivo `.meta` ao lado do original.
2. Se estiver usando um `.unitypackage`, inclua as dependências ao exportá-lo. É possível combinar o pacote e arquivos avulsos na mesma seleção. O vínculo depende do GUID do recurso.
3. Confira a prévia e os avisos. A lista mostra os materiais finais. Vários nós podem usar o mesmo subgrafo com valores diferentes.
4. Aplique o material a uma malha e veja o resultado no Inspetor. Para superfícies transparentes, confira também o modo de mistura, o alfa e as bordas da imagem.

Ao importar somente o grafo principal com as dependências, a Somnium usa os valores padrão do grafo. Um subgrafo isolado precisa de um grafo principal que escolha o destino Lit ou Unlit e conecte as saídas.

## O que é convertido

| Ligação | Resultado |
| --- | --- |
| Parâmetros de um nó | O GUID da propriedade identifica a entrada da instância. A ligação externa tem precedência sobre o valor guardado naquela porta. |
| Subgrafo dentro de outro | Cada chamada tem seu próprio conjunto de parâmetros. Uma propriedade local com o mesmo nome de uma propriedade do material conserva o valor da instância. |
| Múltiplas saídas | A porta solicitada é localizada pelo identificador. Uma saída pode alimentar a cor e outra controlar o alfa ou a intensidade de um canal. |
| Vetores e cores | O leitor aceita as [expressões de fragmento](Pipelines-Unity-Windows.md), a seleção de canais com `Swizzle` e a normalização de um vetor constante de comprimento finito e maior que zero. |
| Textura 2D | Uma amostra pode atravessar a chamada. O mapa conserva as UVs compatíveis e a transformação da textura definida no material. |
| Separar e reunir canais | `Split` e `Combine` preservam RGB ou RGBA quando todos os canais são da mesma amostra e voltam à ordem original. A cor e o alfa texturizados precisam se referir à mesma amostra na mesma instância. |

Por exemplo, um nó que normaliza a soma de dois vetores pode fornecer a cor de uma superfície. Com `(3, 0, 0)` e `(0, 4, 0)`, a saída em espaço linear tem `R = 0,6`, `G = 0,8` e `B = 0`. Ao usá-la como cor base, o Inspetor exibe `#cbe700` em sRGB.

## Diagnóstico e limites

- **Subgrafo ausente**. Confira se o GUID indicado no aviso coincide com o do arquivo `.meta`. Inclua os subgrafos referenciados indiretamente.
- **Porta ausente ou incompatível**. Reabra a chamada na ferramenta de origem e atualize as conexões depois de alterar entradas ou saídas.
- **Ciclo**. Revise a cadeia de arquivos e as entradas que apontam de volta às próprias saídas.
- **Expressão sem conversão**. Funções personalizadas, código HLSL arbitrário, misturas de várias amostras por pixel e parâmetros dependentes do tempo precisam de adaptação. Um canal secundário incompatível produz um aviso. Uma falha na cor base ou no alfa obrigatório impede a criação do material.

O formato aceito é GraphData 3 em texto, com até 4 MiB por grafo. O leitor permite seis níveis de subgrafos, 128 propriedades por subgrafo e 32 portas por nó. Cada saída de fragmento compartilha o orçamento de 64 visitas entre todas as chamadas. O leitor resolve apenas os documentos selecionados e trata o conteúdo dos nós como dados.

## Importar um efeito de tela inteira da URP

O importador também reconhece o destino **Universal Fullscreen**. Neste caso o resultado é um material com grafo editável. Para experimentar a inversão de cores, faça o seguinte.

1. Importe o `.mat` e o `.shadergraph` correspondente, com os arquivos `.meta`. Sem o material, o importador aplica os valores padrão.
2. No Inspetor de uma câmera Base, ative o pós-processamento e abra **Passes de tela → Adicionar passe de tela…**. Selecione o material importado. A configuração da Renderer Feature permanece na Unity. Veja também [Passes de tela](Passes-de-tela.md).
3. Deixe **Força** em 1 para observar a intensidade original. No grafo de `FullscreenInvertColors`, a cor base vem de `BlitSource`. O nó **Inverter** calcula a cor complementar e **Misturar** aplica o valor de `_Intensity` do material. Edite esse valor na biblioteca de materiais. Com intensidade de 0,5, a mistura dá cinza médio em espaço linear, independentemente da cor de entrada.

O leitor aceita as seguintes ligações.

- Amostra RGB de `URP Sample Buffer` em modo `BlitSource` com entrada de tela padrão ou ligação direta de `Screen Position` padrão. `UV0` usa a origem superior esquerda da Somnium. `Time` fornece o tempo em segundos.
- Cores, escalares, separação dos canais RGB com `Split`, soma, subtração, multiplicação, `One Minus`, `Saturate`, `Fraction` e `Sine`. As entradas das operações aritméticas precisam estar conectadas.
- `Lerp`, `Saturation` e `Contrast` com fator escalar constante ou definido pela propriedade do material. O modelo `Fullscreen Basic URP` permite ajustar tonalidade, saturação e contraste. A conversão usa cores em sRGB de 8 bits e aproxima a luminância pelos pesos de cinza da Somnium.

O subconjunto exige um destino URP, saída de cor conectada e alfa fixo em 1. Blending, stencil, escrita ou teste de profundidade, deformação das UVs de leitura, código personalizado, subgrafos dentro do passe e variantes exigem adaptação manual. O limite é de 32 níveis de expressão e 64 nós gerados. O aviso **Material omitido** identifica efeitos incompatíveis. A conversão gera somente operações conhecidas da Somnium, sem compilar código do arquivo importado.

## Conferência no Windows

Com os componentes do Windows compilados, execute `node tests/unity-package.mjs`. Os testes usam arquivos sintéticos para conferir valores independentes por chamada, parâmetros fora de ordem, IDs de porta negativos, subgrafos aninhados e texturas com transparência. Também verificam o uso de tempo e coordenadas UV nos passes de tela e a rejeição de grafos incompatíveis.
