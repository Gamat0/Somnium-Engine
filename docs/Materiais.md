# Materiais

Um material compartilha a aparência de várias malhas. O cubo e a esfera podem usar o mesmo acabamento e manter formas, sombras e transformações diferentes.

## Criar e ligar um material

1. Crie um cubo em **Objeto → Formas 3D → Cubo**. No Inspetor, escolha a cor e o acabamento em **Aparência**.
2. Clique no **+** ao lado de **Material**. Dê um nome, como `Cerâmica azul`, e clique em **Criar**. O cubo passa a usar o material e a pasta **Projeto → Materiais** se abre.
3. Crie uma esfera. Arraste a miniatura do material sobre a esfera na vista **Cena**, sobre o nome dela na **Hierarquia** ou sobre seu **Inspetor**. Também é possível escolher o nome na lista **Material** da seção **Aparência**.

Para começar sem um objeto, abra **Projeto → Materiais → Novo material**. A miniatura mostra uma prévia em uma esfera com iluminação de estúdio. A iluminação da cena afeta o resultado final.

## Editar um acabamento

Dê dois cliques no material em **Projeto** ou use **Editar material** em **Aparência**. A prévia no Inspetor acompanha os ajustes. Confira a contagem de usos em cenas e prefabs, clique em **Aplicar alterações** e confirme em **Aplicar**. Um único **Ctrl + Z** desfaz a atualização em todo o projeto. **Cancelar** descarta a edição em andamento.

| Campo | Efeito |
| --- | --- |
| Cor | Define a cor de base e tinge a textura. Use branco para manter as cores da imagem. |
| Sem luz | Exibe a cor e a textura sem iluminação da cena. |
| Emissão | Acrescenta cor própria à superfície. Outros objetos continuam dependendo das luzes da cena. |
| Rugosidade | Valores baixos concentram o brilho. Valores altos o espalham. |
| Metálico | Varia de 0 para superfícies não metálicas a 1 para metal. |
| Opacidade | Varia de 0, transparente, a 1, opaco. |
| Faces visíveis | Escolhe quais lados dos triângulos podem aparecer na Cena e no Jogo. |
| Textura | Escolha uma imagem importada ou arraste-a de **Recursos** para o editor do material. |
| Repetição | Com 2, a textura se repete duas vezes em cada eixo das coordenadas da malha. |

## Escolher as faces visíveis

Selecione a malha no Inspetor. Se ela usar um material compartilhado, abra o material para alterar todas as instâncias.

| Opção | Quando usar |
| --- | --- |
| Automáticas | É o padrão. Sólidos e terrenos 3D mostram a frente. Planos, círculos, sprites, textos e as formas de cenas 2D continuam visíveis dos dois lados. Os modelos GLB seguem o material de cada parte. |
| Frontais | Use para ver o exterior de uma malha fechada. Dentro de um cubo com as faces voltadas para fora, você enxerga através das paredes. |
| Traseiras | Use para ver o interior de uma casca com as faces voltadas para fora. |
| Ambas | Use em superfícies finas que devem aparecer dos dois lados, como uma bandeira ou uma folha. |

A ordem dos vértices de cada triângulo define a frente. O editor compensa escalas negativas, inclusive nas transformações dos pais. A seleção por clique respeita os lados visíveis. Se uma peça sumir ao girar a vista, selecione-a na Hierarquia e confira **Faces visíveis**.

## Separar ou excluir

Para mudar uma única peça, selecione-a e use **Tornar independente** ou escolha **Independente** na lista. O objeto conserva os últimos valores. Para retirar o material da biblioteca, clique com o botão direito no arquivo e escolha **Excluir arquivo**. Confirme a remoção após conferir os usos. Todas as malhas vinculadas mantêm a aparência como valores locais.

Uma imagem usada como textura permanece protegida contra exclusão, mesmo que o material esteja sem usos. Escolha **Nenhuma** em Textura e aplique a mudança antes de remover a imagem.

## Compatibilidade

Os materiais atendem às malhas simples da Somnium. Os modelos GLB preservam os materiais incorporados. Sprites e texto conservam seus controles específicos.

As cenas e os prefabs guardam os valores resolvidos de cada aparência. O jogo exportado usa esses valores diretamente. Alterações de cor ou opacidade por C# durante uma partida afetam o objeto em execução e preservam a biblioteca de autoria.
