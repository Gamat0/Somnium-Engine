# Prisma · Primeira cena 3D

A luz amarela sobre o bloco verde indica onde pousar. O Explorador ganha um ponto ao tocar o sensor de cada cristal. Acompanhe o placar no canto da tela. Você vence ao pegar os quatro.

## Experimentar com o modelo

1. Escolha Prisma em Modelos ou abra Somnium.exe --prisma. Salve a cópia com outro nome.
2. Use F5, ande para a frente e salte sobre o bloco verde. Faça o mesmo com os outros blocos. Esc solta o mouse e F5 volta ao editor.
3. Selecione Explorador na Hierarquia. Ajuste o valor do salto nas propriedades do controlador e repita o percurso. Um salto muito baixo impede o acesso aos cristais.
4. Selecione Prisma 1 dentro de Colecionáveis. O script Giro.cs controla a rotação. A animação varia a altura de 1,68 a 1,83 e volta. Experimente dobrar a velocidade da rotação e confira em Jogo.
5. Em Materiais, aplique Material_Lua ao bloco. Gire a esfera de prévia e altere a suavidade. Mude a luz ou crie uma variação com Ferramentas > Volumes e pós-processamento. Ctrl + Z desfaz cada operação confirmada.

## Como construir outro desafio

Cada bloco é um sólido. A tampa é filha do bloco. O cristal e o sensor correspondente têm posições independentes para que o sensor não oscile com a malha. Ao mover um obstáculo, selecione também Prisma 1 e Coletar 1, usando os números correspondentes. Confira os limites dos sensores na ferramenta de física.

Abra as regras de Coletar 1. Quando um objeto com a etiqueta player entra, a cena toca o sinal, adiciona um ponto e remove a representação e o sensor. Ao duplicar esse conjunto, atualize o alvo de remoção para o novo cristal. Em Objetivo, ajuste a condição de vitória e o total exibido pela interface.

## Criar uma escada com C#

Abra Extensões e carregue os comandos do projeto. Escolha Prisma/Criar escada. Informe o número de degraus, a altura e a largura. A prévia usa uma cópia da cena. Verifique o resultado e aplique. Ctrl + Z remove a escada inteira de uma vez.

O arquivo Atelie.cs mostra como adicionar comandos. Para criar uma variação sem alterar o exemplo, salve outro projeto. O código dos comandos fica fora dos jogos exportados.

## O que acompanha o modelo

A cena contém 24 objetos, 18 materiais, três texturas procedurais, dois scripts de jogo e um arquivo de ferramentas do editor. A câmera de edição começa perto do bloco verde. A câmera de jogo fica acima da plataforma. O céu Lagoa, as formas e os materiais foram criados para a Somnium.
