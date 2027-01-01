# Modelagem 3D no Windows

Abra **Ferramentas > Modelagem 3D…** ou **Recursos > Modelagem 3D…**. O comando também aparece no inspetor de malhas e no menu de contexto dos modelos do projeto. A janela C# usa Direct3D 12 e os shaders HLSL da Somnium. A geometria final é um GLB que pode ser usado pelos dois renderizadores, Windows e Web.

## Faça uma torre em poucos passos

1. Abra **Formas**, escolha **Coluna**, use oito segmentos e dimensões 1,8 × 2,3 × 1,8. Clique em **Substituir por coluna**. A face superior já vem selecionada.
2. Em **Editar**, escolha 12% de recuo, distância 0,09 e clique em **Relevo**. O topo terá uma borda inclinada. Use **Extrudar** com distância 0,29 para levantar o próximo trecho.
3. Em **Cor**, escolha uma cor de telhado e clique em **Aplicar à seleção**. Volte a **Editar**, defina recuo de 93% e distância de 0,88 e use **Relevo** novamente. Um pequeno topo resta para receber a ponta.
4. Selecione **Base no solo** e pressione **Espaço** para ver o resultado sem controles. Use **Home** se a torre tiver saído do enquadramento.
5. Escreva o nome, escolha **Criar recurso e novo objeto na cena** e clique em **Aplicar**. Salve o projeto para gravar as alterações em disco.

**Substituir** troca a geometria na janela de modelagem. **Adicionar à malha** cria uma peça ao lado da existente e seleciona as faces novas. Em ambos os casos, o histórico local permite desfazer a operação.

## Ações na vista

| Entrada | Ação |
| --- | --- |
| Botão direito ou Alt + esquerdo | Orbitar |
| Botão do meio | Deslocar a vista |
| Roda | Aproximar ou afastar em direção ao cursor |
| F ou Home | Enquadrar seleção ou malha inteira |
| Teclado numérico 1, 3 e 7 | Frente, lateral e topo. Com Ctrl, usar o lado oposto |
| Teclado numérico 5 | Alternar projeção. O centro do orientador XYZ também faz isso |
| 1, 2, 3, 4 na fileira superior | Objeto, vértice, aresta, face |
| Clique, Shift + clique ou Ctrl + clique | Selecionar ou alternar uma parte da seleção |
| Duplo clique numa face | Selecionar vizinhas coplanares. Com Shift, selecionar toda a parte conectada |
| Arrastar no vazio | Seleção retangular. Shift ou Ctrl adiciona à seleção. X alterna o alcance através da malha |
| Q, W, E, R | Navegar, mover, girar, escalar |
| T, B, C | Extrudar, recuar, pintar |
| G, S | Alternar grade e encaixe |
| Ctrl durante o arraste | Encaixar temporariamente no passo, em 15° ou em incrementos de 10% |
| Shift durante o arraste | Fazer ajustes finos |
| Espaço | Mostrar ou ocultar a prévia limpa |
| Ctrl+A, Ctrl+I | Selecionar tudo ou inverter a seleção |
| Ctrl+D, Delete | Duplicar faces ou remover faces ligadas à seleção |
| Esc | Cancelar um gesto, sair da prévia ou limpar a seleção |
| Ctrl+Z, Ctrl+Y | Desfazer e refazer uma edição inteira |
| Ctrl+O, Ctrl+Shift+S, Ctrl+Enter | Abrir arquivo, exportar GLB, aplicar ao projeto |

Clique na vista para usar os atalhos após digitar um valor. Arraste uma seta para restringir o movimento ao eixo. Use o quadrado central para mover no plano da tela ou escalar uniformemente. Os anéis controlam a rotação nos três eixos. O painel **Transformar seleção** aceita valores numéricos nas coordenadas locais da malha.

## Edição da geometria

- **Objeto** permite espelhar uma malha, chanfrar a superfície fechada e executar uma iteração de Catmull–Clark para subdividir e arredondar a forma. A opção **Normais suaves** altera somente a iluminação.
- **Vértice** permite soldar no centro, alinhar à grade, aplanar num eixo ou cortar cantos com um chanfro.
- **Aresta** permite dividir segmentos, cortar um anel de quadriláteros, fechar uma abertura ou criar uma ponte. Para ligar dois anéis, selecione uma aresta em cada borda livre. Escolha arestas correspondentes de dois contornos com o mesmo número de vértices. O chanfro local aceita arestas separadas com três arestas em cada extremo.
- **Face** permite extrudar regiões conectadas sem paredes internas, recuar cada polígono, criar relevo, subdividir, triangular, inverter a normal e unir vizinhas coplanares. Para abrir um rebaixo, recue a face antes de usar distância negativa. Em perfis côncavos, pode ser necessário triangular antes de subdividir ou recuar.
- **Cor** permite colher a cor de uma face, aplicar uma cor à seleção ou pintar por arraste. Cada pincelada inteira ocupa uma etapa no histórico.

O histórico local guarda até 48 estados, com redução automática para malhas pesadas. O editor rejeita faces degeneradas e operações incompatíveis com o contorno. Revise visualmente possíveis interseções entre partes distintas da malha.

## Destino e compatibilidade

| Destino | Resultado |
| --- | --- |
| Criar recurso e novo objeto | Adiciona o GLB ao projeto e insere um objeto na cena |
| Trocar malha do objeto escolhido | Cria uma cópia do recurso e aponta o componente de malha para ela. Mantém o objeto, sua transformação, scripts e demais componentes |
| Criar apenas o recurso | Adiciona o GLB à biblioteca |
| Atualizar GLB original | Disponível para modelos reeditáveis da Somnium. Conserva o identificador e atualiza os vínculos existentes |

O projeto é validado antes da aplicação. Uma falha mantém a janela de edição aberta. Após aplicar, o histórico da cena permite desfazer a alteração. Confira colisores, materiais e encaixes depois de trocar de malha. O GLB tem material próprio e a troca de malha desvincula um eventual material compartilhado ou folha de sprites do componente.

**Exportar GLB** grava uma cópia independente. O arquivo usa triângulos, posições, normais, UV planares e cores de vértice em glTF 2.0. Uma seção opcional em `meshes[0].extras.somniumModeling` aponta para os polígonos e índices de edição. Programas externos podem descartar essa seção ao reexportar. Preserve uma cópia do original para manter os polígonos editáveis.

**Abrir** lê OBJ diretamente com os polígonos originais, inclusive faces côncavas e índices negativos. A ferramenta recalcula UV e normais e ignora bibliotecas externas. Em modelos estáticos GLB e glTF, importa uma cópia triangulada das formas na cena ativa, aplica as transformações dos nós e aproxima as cores por face. Texturas, UV originais, materiais avançados, esqueletos, animações e morph targets ficam fora da edição geométrica. Use [a gestão de recursos](Recursos-Windows.md) para manter materiais e animações.

Cada malha admite até 100 mil vértices, 60 mil faces, 300 mil cantos e até 512 lados por polígono. A importação e a exportação respeitam os 32 MiB por recurso e o projeto admite até 96 MiB.

## Verificar a implementação

Em uma cópia da Somnium com o build nativo disponível, execute `node tests/windows-modeling.mjs --both`. O teste isolado cria uma pasta em `build/modeling-check-*`, exercita a edição e a validação do projeto, captura o viewport e a cena em hardware e WARP e confere posições, índices, cores, normais e UV com o GLTFLoader do Three.js.
