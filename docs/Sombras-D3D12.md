# Luz, superfícies e sombras no Direct3D 12

## Raio das luzes próximas

Selecione uma luz pontual ou um holofote em uma cena 3D e ajuste **Raio HDRP (m)**. Para ver o efeito, use o perfil HDRP na câmera base e aproxime a luz de uma superfície fosca. Altere o raio de 0,012 para 0,125 m, mantendo a potência e o alcance. O raio maior reduz o pico de brilho perto da fonte. A largura da penumbra, o filtro da sombra e o ângulo do cone têm controles próprios.

O projeto guarda o raio em metros no campo opcional `sourceRadius`, de 0 a 1.000. O importador para Windows lê `m_ShapeRadius` do componente de luz pontual ou holofote. Se o campo estiver ausente, o perfil usa 0,025 m. Zero explícito é válido. O perfil padrão e o URP preservam o valor para uso futuro sem aplicar o ajuste. A mesma regra vale na Web.

## Sombras solares

Quando uma sombra atravessa o limite da projeção ortográfica do sol, uma linha reta podia aparecer sobre o piso. O renderizador agora reduz suavemente a oclusão nos últimos 24 texels até a face mais próxima do volume. A largura equivale a 2,34% do lado do mapa atual de 1024 texels. Nos cantos vale a menor distância, inclusive em profundidade.

O shader projeta o alcance de um texel em cada eixo na normal geométrica. De frente, o deslocamento normal desaparece e sobra uma margem de profundidade de 1/16 de texel. De lado, o filtro PCF de nove amostras compensa a inclinação do receptor. No teste, um obstáculo a 0,005 unidade do plano voltou a projetar sombra. Ao mover o mapa em quartos de texel sob sol rasante, o maior escurecimento indevido caiu de 2 para 0 níveis sRGB.

Essa transição disfarça a perda de cobertura. Uma sombra pode clarear nessa faixa mesmo com um obstáculo sólido. Fora do mapa a luz solar continua sem oclusão. Luzes locais e materiais que ignoram sombras permanecem independentes da transição.

## Materiais e reflexos

- **Luz direta.** O sol, os pontos e os refletores usam a mesma função GGX. A fração difusa recebe o fator `(1 − metal) × (1 − Fresnel)` por canal. A refletância direta fica entre 0 e 1. A emissão continua independente. É uma aproximação de espalhamento simples, sem iluminação especular do ambiente.
- **Limites.** A rugosidade de iluminação fica entre 0,045 e 1. O denominador da distribuição usa o limite da própria GGX para conservar o crescimento do pico no polimento. A saída para FP16 limita os realces a 65504. O teste reduz a exposição em 17 EV para verificar que o pico continua finito.
- **Normais.** O comprimento da média das normais nos mipmaps indica a perda de detalhe. O shader estima a variância por eixo a partir de `1 − |média|²`, desconta 0,014 para quantização RGB8 e aplica a intensidade ao quadrado. Isso aumenta a largura especular, sem amostras adicionais e sem alterar o valor exibido na depuração. A estimativa pressupõe normais RGB unitárias. Mapas já renormalizados em cada mip perdem essa informação. Não há acúmulo temporal.
- **Câmera.** A projeção ortográfica usa raios paralelos. A perspectiva mantém o vetor do ponto até o olho. Uma placa plana ortográfica passou de 127 e 5 para 127 e 127 no centro e 80 pixels à direita.
- **Bloom.** No passe D3D12 de extração, o maior pico fica limitado ao maior entre duas vezes a segunda amostra e quatro vezes o limiar com piso unitário. A escala preserva a proporção RGB. Uma luz intencionalmente minúscula também pode perder halo. O WebGL mantém o filtro anterior.

## Reprodução e medições

Na raiz da Somnium, execute `npm.cmd run test:d3d12`. O ensaio em [Smoke.cpp](../native/d3d12/Smoke.cpp) desloca o mapa sobre uma sombra produzida por um objeto fora da câmera. Na captura de 401 × 212, confira a coluna 200 nas linhas 136, 140, 143, 146 e 149.

| Canal sRGB da superfície cinza | 136 | 140 | 143 | 146 | 149 |
|---|---:|---:|---:|---:|---:|
| Antes, Radeon RX 570 | 0 | 0 | 0 | 0 | 133 |
| Depois, Radeon RX 570 e WARP | 0 | 43 | 95 | 125 | 131 |

O teste compara os extremos com imagens de referência da mesma revisão e verifica o quadro inteiro com `SG_NoReceive`. A leitura final de 131 inclui as mudanças de material e câmera.

| Canal vermelho sRGB em cenas sintéticas | Antes | Depois |
|---|---:|---:|
| Dielétrico / mistura 50% / metal puro, incidência normal | 188 / 152 / 99 | 185 / 119 / 99 |
| Dielétrico em ângulo rasante | 137 | 121 |
| Metal polido com rugosidade 0 / 0,06 / 0,09 | 26 / 50 / 29 | 122 / 70 / 29 |
| Maior salto entre 9 quadros em perspectiva, normal minificada | 73 | 1 |
| Halo a 12 pixels, fonte isolada / ampla | 86 / 164 | 18 / 164 |

Com distância 1, a luz pontual forneceu 119 sem limite, 112 com alcance 2, 17 na Radeon e 18 no WARP com alcance 1,05 e zero com alcance 1 ou 0,99. As duas rotas de luz local, direta e por blocos, coincidiram na cena de comparação.

Os nove quadros de controle cobrem material sem luz, emissão, sprite com alfa e seis visualizações de depuração. As assinaturas BGRA permaneceram iguais entre revisões em cada adaptador, `98010627` na Radeon e `358a7c00` no WARP. A comparação direta na Radeon confirmou 3.060.432 bytes idênticos. Execute também `npm.cmd run shaders` para a suíte WebGL. O cubo do teste de neblina mostra explicitamente os dois lados para comparar as profundidades pelo recorte.

O relatório local em `reports/Qualidade-014/index.html` reúne as capturas da Radeon. Os números descrevem os casos de teste e não medem desempenho.
