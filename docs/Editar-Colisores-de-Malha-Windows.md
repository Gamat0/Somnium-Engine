# Criar colisores de malha no Windows

Use uma cópia dos triângulos de um objeto fixo quando uma caixa taparia uma passagem. Um anel mantém o vão no centro e uma escada conserva os degraus. O custo aumenta com o número de faces. Para uma parede reta, uma caixa normalmente basta.

## Gerar a partir do objeto

1. Selecione na raiz da cena 3D um objeto com modelo GLB ou forma geométrica.
2. No Inspetor, abra **Adicionar componente** e escolha **Malha estática**. A busca também reconhece `MeshCollider`.
3. Se o objeto já tiver uma caixa, esfera ou cápsula, escolha **Estático** no tipo de corpo e **Usar malha do objeto** no colisor. A forma anterior e suas dimensões continuam salvas.
4. Em **Física e navegação**, use **Enquadrar** para ver a superfície. A seleção é amarela, os demais colisores são verdes e os gatilhos usam traço interrompido. O contorno omite diagonais internas de faces planas.
5. Escolha **Frente** ou **Topo** e arraste o quadrado branco para deslocar o colisor. Use a escala do Transform para redimensionar a forma. **Aplicar** confirma as edições na cena.

Na própria janela **Física e navegação**, escolha **Malha estática do objeto** para criar o primeiro colisor. O painel mostra a contagem de vértices e triângulos da cópia. Com vários objetos selecionados no Inspetor, a contagem corresponde ao objeto ativo. Se a leitura de um dos modelos falhar, a operação preserva toda a seleção.

## Transformar, atualizar e remover

Mover, girar, espelhar ou alterar a escala do objeto atualiza a posição dos triângulos. O deslocamento do colisor é medido em unidades locais da cena, após a escala. Por exemplo, deslocar X em 0,5 em um objeto de escala X igual a 3 move a superfície em 0,5 unidade no eixo local.

Depois de trocar o arquivo GLB, a forma ou o clipe, clique em **Atualizar malha de colisão**. A colisão usa a pose inicial do clipe escolhido. A extração respeita a hierarquia interna, os pesos de deformação e os ossos dessa pose. Uma animação posterior não deforma o colisor. Materiais, transparência e texturas não abrem buracos físicos.

**Voltar à forma anterior** remove os triângulos e restaura a primitiva. O deslocamento e o material de contato permanecem. Para criar um corpo dinâmico ou cinemático, faça essa troca primeiro. **Remover colisor** exclui o componente inteiro. É possível desfazer e refazer cada operação.

## Conferir uma passagem

Coloque um anel na origem e gire X em 90°. Use escala 4 nos três eixos e gere a malha. Solte uma esfera dinâmica de diâmetro 0,5 em (0, 3, 0). Ela deve atravessar o centro. Repita em (1,82, 3, 0) e observe o contato com a borda. Ao parar a simulação, a cena de edição conserva a pose inicial.

## Limites

- Formas disponíveis incluem caixa, esfera, cilindro, cone, toro, cápsula, cristal, plano e círculo. Sprites e textos ficam de fora. Terrenos sólidos usam o mapa de alturas e seus buracos.
- Cada colisor aceita até 65.536 posições únicas e 131.072 triângulos. Se o modelo exceder esses limites, simplifique a geometria de origem.
- O colisor precisa ser estático, sem pai e em 3D. Os contatos funcionam dos dois lados da superfície. Não há resposta entre duas malhas estáticas.

Consulte [Malhas de colisão 3D](Malhas-de-Colisao-Windows.md) para a estrutura do arquivo e [Consultas de malha](Consultas-de-malha.md) para raios e varreduras.
