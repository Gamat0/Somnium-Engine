# Pincel de objetos no Windows

Abra **Ferramentas > Pincel de objetos…** em uma cena com pelo menos uma superfície 3D estática visível. A janela mostra uma cópia da cena em Direct3D 12. Os scripts da cena ficam parados durante a pintura.

## Plantar uma fileira de árvores

1. Prepare um [terreno](Terreno-e-Mapas.md) e coloque uma árvore na cena. Você pode importar um [modelo GLB ou glTF estático](Recursos-Windows.md) ou criar uma [malha na Modelagem 3D](Modelagem-Windows.md).
2. Selecione a árvore e abra o pincel. Em **Superfície de pintura**, escolha o terreno. Em **Origem da cópia**, escolha a árvore. As duas listas aceitam busca sem distinção de acentos. Outra opção é usar o conta-gotas ao lado de cada lista e clicar na malha da prévia.
3. Arraste a miniatura da árvore para examiná-la. Clique em **Ajustar pincel** para calcular um raio e um espaçamento iniciais pelo tamanho da origem. Reduza **Por toque** para 1 e desative **Alinhar à normal** se quiser manter os troncos verticais.
4. Clique ou arraste sobre o terreno. O anel acompanha o relevo. A caixa tracejada indica os limites aproximados da próxima cópia. Uma indicação amarela assinala um impedimento no centro do pincel.
5. Mantenha **Shift** e arraste sobre as árvores que quiser retirar. Use **Prévia** para ver a composição sem a grade e os controles da vista.
6. Dê um nome ao grupo e clique em **Aplicar grupo**. A Somnium valida o projeto e insere uma entidade pai com as cópias como filhas. **Ctrl+Z** no editor principal desfaz toda a aplicação. **Cancelar** descarta a pintura da janela.

Se a cena contiver apenas o terreno, experimente as formas **Seixo**, **Quartzo** e **Arbusto**. Também é possível alternar as origens ao longo da pintura para misturar árvores e pedras no mesmo grupo.

## Ajustes

| Controle | Efeito |
| --- | --- |
| Superfície | Escolhe um terreno, uma malha 3D ou a superfície mais próxima entre todas as elegíveis. As cópias em edição ficam fora das superfícies de apoio. |
| Só visível | Bloqueia os contatos cobertos por outras superfícies elegíveis vistas da câmera. Desative para pintar através de uma malha. A verificação usa triângulos e ignora a transparência das texturas. |
| Raio | Tamanho do disco de pintura e da área de remoção em unidades da cena. |
| Espaçamento | Distância mínima entre os pontos de contato das cópias da sessão. Objetos maiores podem se sobrepor. As posições existentes permanecem intactas quando o valor muda. |
| Por toque | Máximo de cópias por amostra do traço. Com 1, a origem segue o centro do pincel. Com valores maiores, o pincel tenta posições adicionais no disco. O espaço disponível, as bordas e a inclinação podem reduzir a quantidade final. |
| Semente | Controla o sorteio das posições, escalas e ângulos. Repita a mesma sequência de traços sobre a mesma geometria para reproduzir a distribuição. Desfazer restaura também a sequência de sorteio. Limpar reinicia a sequência. |
| Escala e giro | Intervalos do multiplicador uniforme e do giro aleatório em graus. Use valores mínimos e máximos iguais para fixar o resultado. |
| Inclinação | Ângulo máximo da face em relação ao plano horizontal. Use 90° para aceitar paredes e 180° para admitir superfícies voltadas para baixo. |
| Alinhar à normal | Inclina a orientação de origem conforme a face atingida. Desative para manter a orientação vertical original. |
| Apoiar a base | Posiciona o ponto mais baixo da malha no plano de contato. Desative para usar o pivô do objeto. |
| Elevação | Desloca a cópia no eixo de apoio. Valores negativos enterram parte do objeto. |
| Apagar somente esta origem | Restringe a borracha ao tipo escolhido. A borracha e **Limpar pintura** só afetam a sessão aberta. |

## Navegação e edição

| Ação | Atalho |
| --- | --- |
| Pintar, apagar ou mover a vista | B, E ou Q |
| Apagar temporariamente | Shift e botão esquerdo |
| Escolher a origem na vista, inclusive por uma cópia pintada | I e clique, ou Ctrl+clique |
| Escolher a superfície na vista | T e clique, ou Ctrl+Shift+clique |
| Orbitar | Botão direito ou Alt e botão esquerdo |
| Deslocar e aproximar | Botão do meio e roda |
| Ajustar raio | Ctrl e roda, ou colchetes |
| Enquadrar alvo ou todas as superfícies | F ou Home |
| Ver de frente, de lado ou de cima | Num 1, Num 3 ou Num 7 |
| Alternar entre projeção ortográfica e perspectiva | Num 5 ou centro dos eixos XYZ |
| Alternar grade e prévia | G e P |
| Cancelar o gesto atual | Esc |
| Desfazer e refazer traços | Ctrl+Z e Ctrl+Y |
| Aplicar grupo | Ctrl+Enter |

## O que fica no projeto

Cada cópia é uma entidade comum da Somnium. A malha conserva o visual, a camada de renderização e as referências a modelos, materiais e texturas. A escala e a orientação consideram a hierarquia da origem. Se ela produzir cisalhamento que impeça a decomposição em escala e rotação, escolha uma origem sem essa distorção.

O grupo usa como pivô o centro dos limites das posições. Os filhos recebem identificadores próprios. Scripts, eventos, colisores, áudio, controladores, tags, bloqueios e vínculos de prefab ficam com a origem. Depois de aplicar, edite ou remova as cópias pela Hierarquia. A pintura usa uma amostra da geometria e permanece na posição definida se o terreno for alterado depois.

O pincel lê as malhas 3D estáticas visíveis, respeitando objetos ocultos e camadas da vista. Modelos GLB com clipes, esqueletos vinculados ou alvos de deformação ficam fora da lista. A cena admite até 8.192 entidades, contando o grupo e os objetos que já existiam. O projeto completo continua sujeito ao limite de 96 MiB.

## Verificação

Com a versão nativa gerada, execute `node tests/windows-scatter.mjs --both`. A suíte usa uma pasta própria em `build`, gera um terreno e um GLB de conífera, testa gestos, histórico, máscaras, agrupamento e carregamento em jogo. Também consulta uma cena de 6.400 instâncias, compara capturas de GPU e WARP e confere as matrizes de transformação no Three.js.
