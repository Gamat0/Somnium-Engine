# Grade e encaixe no Editor Windows

Na aba **Cena**, abra **Ajustes da grade e do encaixe → Grade e encaixe…**. A busca rápida também encontra o painel por `>grade e encaixe`. As opções valem para as vistas de Cena do projeto aberto e voltam aos padrões ao abrir outro projeto.

## Alinhar uma seleção

1. Selecione objetos na Cena ou Hierarquia e abra o painel.
2. Defina o espaçamento da **Grade mundial**. O valor usa a mesma unidade da grade desenhada, mesmo com a grade oculta.
3. Marque X, Y e Z na combinação desejada. **Todos os eixos** marca os três. Em 2D, desmarque Z para manter a profundidade no alinhamento explícito.
4. Clique em **Alinhar seleção**. Para apenas atualizar a configuração, use **Aplicar**. **Cancelar** descarta as escolhas da janela.

Por padrão, cada raiz selecionada vai ao ponto de grade mais próximo em coordenadas mundiais. Com **Manter distâncias do grupo**, todas as raízes recebem o mesmo deslocamento. A opção **Centro do grupo** usa o centro da caixa formada pelas posições das raízes. **Pivô ativo** usa a posição do ativo quando ele pertence ao grupo móvel. Se o ativo estiver bloqueado, vale o centro.

O comando rápido **Alinhar seleção XYZ** alinha as raízes individualmente nos três eixos. Ctrl+Z desfaz a operação inteira e Ctrl+Y a refaz. Se um pai e um filho estão selecionados, só o pai recebe nova posição local. Os filhos herdam o movimento do pai, inclusive se suas próprias transformações estiverem bloqueadas. Raízes bloqueadas, ocultas ou inativas ficam de fora. Uma posição local inválida cancela o alinhamento inteiro.

## Arrastar

- **Livre** segue o ponteiro. Segure Ctrl para encaixe incremental temporário.
- **Incrementos** arredonda a distância percorrida na alça. A grade absoluta arredonda a posição mundial final do pivô. Com eixos locais, a alça usa incremento.
- Com o encaixe ativo, Ctrl suspende o encaixe enquanto estiver pressionado. Shift reduz a sensibilidade. Esc ou a perda de captura cancela a prévia do arraste.
- A rotação usa graus. O incremento de escala é uma porcentagem da escala inicial. O movimento com alça em 2D preserva Z.

Com X inicial em 0,3, passo 1 e deslocamento 1,3, os resultados são 1,6 em Livre, 1,3 em Incrementos e 2 em Grade absoluta. Empates exatos arredondam para longe de zero.

## Vértices

Na ferramenta **Mover**, selecione uma caixa, um plano ou um cristal. Abra as opções da grade e ative **Encaixar vértices**, ou use V no perfil Unity. Aproxime o ponteiro de uma quina da seleção até aparecer o marcador amarelo. Arraste para um vértice de destino e solte quando o marcador estiver verde. Para mover a partir do pivô, pressione Shift ao iniciar o arraste. A saída sem destino válido conserva a posição anterior.

A busca usa os vértices projetados dessas três formas estáticas e tolerância de 16 pixels. O destino pode pertencer a um objeto sem colisor. Descendentes do grupo em movimento não servem de alvo. A escolha considera a distância na tela e usa a profundidade para desempatar, sem teste de oclusão por outras malhas. Em 2D, a posição Z é preservada. Modelos importados, malhas deformadas e ajuste à superfície de colisores com Ctrl+Shift ficam fora desta etapa.

## Atalhos do perfil Unity

| Ação | Atalho |
| --- | --- |
| Alternar encaixe | Tecla de barra invertida |
| Alinhar seleção XYZ | Ctrl + barra invertida |
| Abrir Grade e encaixe | Ctrl + Shift + barra invertida |
| Encaixar enquanto segura | V |
| Alternar modo de vértices | Shift+V |

O perfil Somnium conserva os atalhos existentes. Em **Editar → Atalhos de teclado**, é possível atribuir essas ações a outras teclas, inclusive à barra invertida ABNT quando o teclado a reporta como uma tecla diferente.

## No editor Web

Na aba **Cena**, clique no número junto ao ímã e escolha o intervalo. Volte a esse menu e use **Alinhar à grade X**, **Y** ou **Z**. A ação conjunta usa **XY** em cenas 2D para preservar a profundidade e **XYZ** em 3D. Com várias raízes selecionadas, marque **Manter distâncias do grupo** antes de alinhar para deslocar todas pelo centro da caixa de posições. A configuração fica na vista atual.

O encaixe de vértices e o painel de ajustes por tipo de transformação são exclusivos do editor Windows.
