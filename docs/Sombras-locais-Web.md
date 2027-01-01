# Sombras dinâmicas no WebGL 2

## Configurar a cena

1. Ative as sombras no projeto e na câmera que renderiza os objetos.
2. Adicione uma luz pontual ou um holofote. Ative **Sombras** na luz e ajuste a força (`shadowStrength`) entre 0 e 1. O valor padrão é 1. A força também vale para o sol.
3. Na malha que bloqueia a luz, ative a projeção (`cast`). Na superfície iluminada, ative a recepção (`receive`) e use um material que responda à luz. Um material recortado por alfa deixa passar luz nas regiões descartadas.
4. Inclua a fonte, o bloqueador e o receptor na máscara de renderização da câmera. Mova o bloqueador ou a luz para conferir o resultado.

Com força de 0,5, uma região totalmente encoberta ainda recebe metade da energia direta daquela fonte em RGB linear. A cor de saída em sRGB depende também do material, das demais fontes e do pós-processamento. A força zero libera a vaga de sombra local. Projetos anteriores sem esse campo mantêm a força integral.

Para ver uma borda rígida, ative `hardShadows` na luz. O padrão usa filtragem suave. Com `cast` ativo, `shadowMode` aceita `normal`, `twoSided` para projetar pelos dois lados e `only` para mostrar só a sombra. A opção de receber sombras continua independente.

O holofote parte da posição mundial do objeto e aponta para o eixo local −Z. Com alcance positivo, o mapa termina no alcance da luz. Com alcance igual a zero ou negativo, a luz continua iluminando à distância e o efeito de sombra diminui suavemente entre 90 e 100 unidades do mundo.

## Custo e escolha de luzes

Cada câmera pode projetar sombras de **dois holofotes e uma luz pontual**. A pontual cobre as seis direções e usa uma textura de quatro colunas e duas linhas. O sol usa um mapa independente. Fontes locais excedentes continuam iluminando. As posições e máscaras de cada câmera da pilha podem levar a escolhas diferentes.

A seleção considera as luzes habilitadas, visíveis na hierarquia e na máscara de câmera, com contribuição positiva e volume de alcance que intercepte a área vista pela câmera. Para cada tipo, vence a maior pontuação `potência × maior canal RGB linear / (1 + distância² à câmera)`. O desempate segue a ordem da cena. A interseção usa uma esfera conservadora, inclusive para holofotes. Ao cruzar a prioridade de outra fonte, a sombra pode mudar de responsável.

| Qualidade                                                        | Por holofote | Por face da pontual | Atlas pontual |
| ---------------------------------------------------------------- | ------------ | ------------------- | ------------- |
| Desempenho ou automática com renderização por software detectada | 256 × 256    | 256 × 256           | 1024 × 512    |
| Automática em GPU                                                | 512 × 512    | 512 × 512           | 2048 × 1024   |
| Máxima                                                           | 1024 × 1024  | 512 × 512           | 2048 × 1024   |

Na qualidade automática em GPU, os três mapas locais ocupam até 2.621.440 texels de imagem, além dos respectivos buffers de profundidade. O limite de tamanho de textura do dispositivo pode reduzir a resolução. Se não couberem 64 texels por lado, a projeção correspondente é desligada. A engine reutiliza os mapas quando muda a seleção e libera os que ficaram sem uso no quadro inteiro.

## Filtragem e verificação

O filtro local compara 4 × 4 amostras por fonte. O cálculo leva em conta o plano da superfície para evitar faixas de sombra em faces inclinadas. Na borda das faces da luz pontual, cada amostra que atravessa uma aresta é reprojetada na face adequada. A largura do filtro é em texels e a penumbra do holofote continua controlando a borda do cone.

Execute `node tests/web-local-shadows.mjs` na raiz do repositório. Para guardar capturas PNG e leituras em `pixels.json`, passe um diretório de saída, por exemplo `node tests/web-local-shadows.mjs reports/Sombras-Web`. O [teste por pixels](../tests/web-local-shadows.mjs) monta o renderizador a partir dos fontes e usa o navegador configurado nos testes Web. Ele cobre iluminação e oclusão, deslocamento, máscaras, escala, recorte alfa, inclinação, força, alcance, pilha de câmeras e liberação dos mapas.

O [filtro](../engine/local-shadow-filter.ts) integra o código GLSL dos materiais da Somnium aos blocos de iluminação da versão de Three.js usada no projeto. Ao atualizar essa dependência, execute o teste por pixels para conferir a comparação de profundidade e a disposição do atlas. A [seleção e a reutilização de mapas](../engine/local-shadows.ts) ficam separadas da filtragem.
