# Níveis de detalhe (LOD)

Um grupo de níveis de detalhe escolhe qual conjunto de objetos desenhar de acordo com a altura aparente na tela. Uma árvore distante pode usar só o tronco e uma silhueta simples. A câmera de edição e a do jogador podem enxergar versões diferentes ao mesmo tempo.

## Experimente com o pinheiro

1. Abra uma cena 3D vazia e escolha **Ferramentas → Níveis de detalhe (LOD)**. Em **Grupo**, escolha o exemplo Pinheiro.
2. Gire a prévia arrastando a imagem. Arraste a régua colorida para a direita para afastar a câmera. Confira a quantidade de triângulos e de objetos ocultos sob a vista.
3. Em **LOD 0**, o desenho mais detalhado aparece a partir de 34% da altura da tela. **LOD 1** vale a partir de 12% e **LOD 2** a partir de 2,5%. A faixa final oculta o pinheiro. Para preservar o último nível a qualquer distância, use 0% no seu limite.
4. Escolha **Inserir exemplo**. O pinheiro aparece na origem. Pressione F e use a roda para conferir as trocas de nível. O Inspetor abre o grupo ao selecionar a raiz ou um dos filhos atribuídos.
5. Use Ctrl + Z para desfazer a inserção inteira. Se quiser reutilizar a árvore, transforme a raiz e seus filhos em um prefab.

## Use as próprias malhas

1. Coloque as versões de uma peça no mesmo ponto e ajuste os pivôs. Selecione-as e use **GameObject → Agrupar seleção**. Cada filho direto pode representar uma versão inteira, inclusive com outros objetos abaixo.
2. Na raiz do grupo, abra **Adicionar componente → Renderização → Níveis de detalhe (LOD)**. O seletor Grupo mostra os pais existentes. A prévia trabalha com uma cópia isolada, sem os demais objetos e ancestrais da cena.
3. Informe a altura local de referência em unidades do projeto. Defina de um a seis níveis. Os limites são decrescentes. Comece pelas versões mais detalhadas e reduza a quantidade de triângulos nas demais. A ferramenta troca as representações que você preparou. Ela não simplifica uma malha automaticamente.
4. Selecione um ou mais filhos com Ctrl ou Shift e escolha o nível. Use **Sempre visível** para as peças comuns a todas as distâncias. Ao reduzir a quantidade de níveis, os filhos das faixas removidas passam para a última faixa disponível.
5. Use **Aplicar** ou Ctrl + Enter. **Remover grupo** conserva os objetos e retira as atribuições. Salve com Ctrl + S na janela principal.

## Como a câmera escolhe

A altura de referência é multiplicada pelo maior eixo de escala do grupo no mundo. Em perspectiva, o resultado é dividido por duas vezes a distância ao pivô e pela tangente de metade do campo de visão vertical. Em projeção ortográfica, divide-se pela altura da vista. O primeiro nível cujo limite é alcançado vence. A troca é imediata, sem mistura entre as malhas.

Os ramos inativos ficam fora do desenho, da seleção sobre a malha e da sombra. Luzes nesses ramos também são omitidas. Colisões, lógica, áudio e scripts seguem ativos. Para evitar eventos repetidos, prefira um único corpo na raiz. Os limites ficam em `lodGroup.heights`, entre 0 e 1. O índice `lodIndex` pertence ao filho direto. Os formatos Windows e Web usam os mesmos campos.

No Windows, F9 abre o Profiler. O CSV mostra `lod_groups` e `hidden_by_lod`. Use o Depurador de quadro para comparar os desenhos de perto e de longe.
