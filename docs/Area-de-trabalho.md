# Área de trabalho

O editor abre a **Hierarquia** à esquerda, as abas **Cena** e **Jogo** no centro, o **Inspetor** à direita e o painel **Projeto** embaixo. O nome do projeto e a cena aberta ficam na barra superior. Um asterisco indica alterações pendentes.

Ao abrir um projeto vazio, a seleção inicial é a própria cena. O **Inspetor** exibe **Ambiente** para ajustar a câmera, a cor de fundo, a iluminação e a gravidade. Experimente **Objeto → Formas 3D → Cubo** para criar o primeiro objeto em uma cena 3D. Clique no nome da cena na Hierarquia para voltar aos ajustes de ambiente.

## Organizar os painéis

Para acompanhar a partida enquanto edita o cenário, abra o seletor de layout à esquerda de **Exportar** e escolha **Cena e jogo**. Em uma janela pequena, experimente **Padrão**. **Horizontal**, **Vertical**, **Coluna dupla**, **Panorâmico** e **Programação** oferecem outras distribuições.

- Arraste uma aba até o centro do painel de destino para reunir as abas. Solte sobre uma aba para reordenar ou sobre a faixa de uma borda para dividir o painel. A prévia indica onde a aba ficará. Esc cancela o gesto.
- Clique com o botão direito na aba para abrir **Mover para** ou **Dividir painel**. O botão do meio fecha uma aba. **Cena** permanece disponível. Use o menu **Janela** para reabrir uma aba fechada.
- Arraste uma divisória ou use as setas quando ela estiver com foco. Shift aumenta o passo. Um duplo clique na divisória recupera a proporção inicial.
- Dê dois cliques na aba ou pressione **Shift + Espaço** para maximizar e restaurar o painel. As outras abas conservam suas posições.
- No seletor, use **Salvar layout…** e dê um nome à composição. A posição ativa e as composições salvas ficam no dispositivo. **Restaurar layout** volta ao padrão e mantém as cópias nomeadas. **Excluir layout** permite apagar uma delas.

Todos os painéis ficam na janela principal. Para alterar a divisão padrão no código, consulte [Modificar o editor](Paineis.md).

## Encontrar algo rapidamente

Pressione **Ctrl + K** no editor. Procure um objeto de qualquer cena, um script ou um recurso. Digite `> nova cena` para procurar um comando nos menus. Use Tab para percorrer as categorias, as setas para escolher e Enter para abrir. Em arquivos, **Shift + Enter** mostra o item em **Projeto**. Esc fecha a busca.

A busca ignora diferenças entre letras maiúsculas e minúsculas e entre palavras com ou sem acento. Combine termos no campo da Hierarquia ou do Projeto. Os filtros disponíveis dependem do item.

| Consulta | Resultado esperado |
| --- | --- |
| `tag:player c:Aparência` | Objetos com a tag e o componente |
| `t:cubo "Porta norte"` | Cubos que contêm a expressão no nome |
| `estado:oculto` | Objetos ocultos na vista da cena |
| `estado:inativo t:esfera` | Esferas desativadas |
| `t:script` | Arquivos de script no projeto |
| `t:prefab c:Aparência` | Prefabs com aparência |

## Objetos e hierarquia

Use o botão **+** na Hierarquia ou o menu **Objeto**. Na janela de criação, pesquise pelo nome e pressione Enter para criar o primeiro resultado. Selecione um objeto na árvore ou na vista da cena para editar sua transformação e seus componentes.

- Clique com o botão direito para criar filhos, adicionar componentes, enquadrar, renomear, duplicar, copiar ou excluir.
- Arraste um objeto até o centro de outra linha para torná-lo filho. Solte na borda superior ou inferior para mudar a ordem. Solte no nome da cena ou no espaço livre para voltar à raiz.
- Ao mudar de pai por arraste, a Somnium tenta preservar a transformação no mundo. Ela recusa ciclos e transformações que deformariam o objeto. Objetos com corpo físico ou navegação precisam permanecer na raiz.
- O **olho** esconde temporariamente o objeto e seus filhos na vista Cena. A câmera de jogo continua vendo o objeto. O botão de **ativação** altera o projeto e afeta a partida. O **cadeado** da linha impede selecionar ou transformar o objeto pela vista, mantendo o acesso pela árvore.
- As setas percorrem a árvore. Alt + clique na seta de um objeto expande ou recolhe os descendentes. Home e End vão ao início e ao fim.

## Selecionar e editar vários objetos

1. Clique no primeiro objeto na Hierarquia. Segure **Ctrl** e clique para incluir ou retirar itens. **Shift + clique** seleciona um intervalo da lista visível. Shift com as setas também altera o intervalo. Com foco na árvore, **Ctrl + A** seleciona as linhas visíveis. Na Cena, Ctrl ou Shift com clique alterna o objeto.
2. Pressione **F** para enquadrar a seleção. O contorno laranja indica as formas selecionadas. As alças de mover, girar e escalar usam o centro das raízes selecionadas. Se um filho e seu pai estiverem selecionados, as alças transformam a família uma única vez. Pressione Esc durante o gesto para cancelar.
3. No **Inspetor**, um traço no campo indica que os valores diferem. Digite uma coordenada para igualar esse eixo em todos os objetos ou arraste a letra para somar a mesma diferença. Os campos são locais a cada pai. Ative o elo de escala para preservar a proporção de cada objeto. Se a escala Y de um cubo é 2 e a de outro é 3, com X igual a 1 em ambos, mudar X para 2 leva Y a 4 e 6. A caixa de ativação, o bloqueio e a tag também se aplicam ao grupo.
4. Use **Adicionar componente** no Inspetor do grupo para adicionar um componente ou criar um script C# compartilhado. Cada objeto recebe uma instância com valores próprios. Um componente nativo que já existe conserva seus valores. Se o Inspetor estiver fixado em outro objeto, desafixe-o para voltar à seleção.
5. Use **Ctrl + D** para duplicar o grupo com seus filhos e preservar as referências entre as cópias. Ctrl + C, Ctrl + V e Delete também usam a seleção. Uma única ação de **Ctrl + Z** desfaz a operação. Clique em um único objeto para voltar à edição individual.

Se você mover três objetos juntos e depois clicar em apenas um deles, o primeiro **Ctrl + Z** recupera o grupo na posição nova. O segundo desfaz o movimento. Para repetir os dois passos, pressione **Ctrl + Y** duas vezes. A seleção recupera o objeto ativo e a origem do intervalo usado com **Shift**. Selecionar objetos por si só mantém o projeto salvo e conserva o comando **Refazer**.

As alças de grupo ficam indisponíveis se a seleção contiver objetos ocultos, bloqueados, de interface ou com transformação não invertível. Use os campos do Inspetor para ajustar os valores. O editor recusa deformações que os vetores de posição, rotação e escala não conseguem representar.

## Trabalhar no Inspetor

Use o cadeado na aba **Inspetor** para manter o objeto visível enquanto seleciona outro. Os campos continuam editando o objeto fixado. Desafixe para acompanhar a seleção. O menu da aba permite expandir ou recolher todos os componentes.

Arraste a letra X, Y ou Z de uma transformação para ajustar o valor. Use Shift para movimentos finos ou Ctrl para acelerar. Solte para confirmar em uma única operação de desfazer ou pressione Esc para cancelar. O elo ao lado da escala conserva a proporção dos eixos.

Abra os três pontos no cabeçalho do componente ou clique com o botão direito. Use **Copiar valores** e **Colar valores** em outro componente compatível da mesma cena. Para C#, use a mesma classe. O menu também permite redefinir os valores. Em **Adicionar componente**, digite parte do nome e escolha com as setas e Enter.

## Cena e jogo

Na aba **Cena**, use Q para deslocar a vista, W para mover, E para girar e R para alterar a escala. Arraste as alças coloridas de um eixo para restringir a transformação. Alterne entre **Global** e **Local** para usar os eixos do mundo ou do objeto. Para cancelar um arraste, pressione Esc antes de soltar o botão do mouse.

### Navegar com a câmera da Cena

Abra o layout **Cena e jogo** para comparar as duas vistas. A navegação controla só a câmera de edição. A imagem em **Jogo** continua seguindo o componente **Câmera** do projeto. Você pode navegar pela Cena até durante uma simulação. Clique no Jogo quando quiser devolver o teclado ao jogador.

| Gesto na Cena | Resultado |
| --- | --- |
| **F** | Enquadra a seleção visível e coloca o pivô no centro do conjunto. |
| **Alt + botão esquerdo** e arraste | Orbita o pivô mantendo a distância. Experimente logo depois de pressionar F. |
| **Botão do meio** e arraste | Desloca a vista e o pivô juntos. |
| **Roda** ou **Alt + botão direito** e arraste | Aproxima ou afasta em torno do cursor no plano do pivô. |
| **Botão direito** em 3D ortográfico | Orbita o pivô sem mudar o zoom. Use **F** para escolher o centro da órbita. |
| **Botão direito** em perspectiva | Olha ao redor sem sair do lugar. |
| **Botão direito** em 2D | Desloca a vista no plano XY. |
| **W/A/S/D** durante o voo em perspectiva | Voa para frente, esquerda, trás ou direita, acompanhando a orientação da vista. |
| **Q/E** durante o voo | Desce ou sobe na vertical do mundo. |
| **Shift** durante o voo | Triplica a velocidade enquanto Shift estiver pressionado. |
| **Roda** durante o voo | Ajusta a velocidade. Role para a frente para acelerar. |

Na edição Web, o botão direito em 3D solicita ao navegador o bloqueio do ponteiro. Com a permissão ativa, o cursor fica oculto e você pode girar várias voltas sem atingir a borda da tela. O navegador libera o cursor ao soltar o botão, pressionar **Esc**, trocar de aba ou sair do editor. Se a permissão for recusada ou o navegador não oferecer o recurso, continue arrastando e reposicione o mouse ao chegar à borda. A navegação 2D e a pintura dispensam essa permissão.

A velocidade inicial é de 5 unidades por segundo. O indicador mostra a velocidade efetiva, inclusive com Shift. A base ajustável vai de 0,05 a 500 unidades por segundo. Solte o botão direito ou pressione Esc para encerrar o voo. **Restaurar vista** recupera o enquadramento inicial e a velocidade padrão. A posição da vista e a velocidade ficam na sessão de edição da cena.

No gizmo de orientação, clique em uma ponta para ver a cena por esse eixo. A seta abaixo do gizmo oferece as seis direções, inclusive a oposta à atual. Clique no cubo central ou no nome abaixo dele para alternar entre **Perspectiva** e **Ortográfica**. A escala no plano do pivô é preservada. Em 3D ortográfico, solte o botão direito para mudar a escala com a roda. **Salvar vista inicial** guarda a distância até o pivô para você poder retomar a órbita ao reabrir o projeto.

Ao soltar um recurso na vista frontal ou traseira, ele entra no plano XY à profundidade do pivô. Nas laterais, entra no plano ZY. Nas vistas superior e inferior, entra no chão XZ. A grade indica o plano de inserção.

Em **2D**, o botão direito desloca a vista no plano XY. Em **Pintar blocos**, o botão direito apaga. Pressione W fora de um gesto para voltar à ferramenta Mover e retomar a navegação 3D.

### Ferramentas e sobreposições

A vista 2D, o céu do editor, a grade, os colisores e a exibição em arame preservam a câmera e a dimensão da cena. O ímã ativa o encaixe. Ao lado dele, defina o intervalo de deslocamento. Segure Ctrl ao iniciar um arraste para usar o encaixe temporariamente. Com um mapa de blocos selecionado, pressione B, escolha a cor e arraste. Segure Shift ou use o botão direito para apagar.

Arraste a alça pontilhada da barra de ferramentas para encaixá-la em uma borda ou soltá-la sobre a cena. Clique na alça para girar a barra. No menu **Sobreposições**, controle a barra, os gizmos, o contorno de seleção, os marcadores, a orientação e a prévia de câmera. Para localizar uma barra perdida, use **Restaurar sobreposições**.

## Conferir a câmera e testar

1. Selecione a câmera principal na Hierarquia. Clique na miniatura da cena para abrir a aba **Jogo**. Na prévia de edição, arraste rótulos, botões e outros elementos da interface para reposicioná-los.
2. No seletor de proporção, experimente **Projeto**, **Livre**, **16∶9**, **9∶16** ou **Personalizar tamanho…**. Cada dimensão personalizada aceita de 144 a 8192. Essa escolha afeta só a prévia. Para mudar a resolução de autoria, abra as configurações do projeto.
3. Ajuste a escala. Quando a imagem exceder a área disponível, arraste com o botão do meio para deslocá-la. Clique na porcentagem para ajustar ao painel. A barra permite silenciar a prévia, exibir estatísticas e maximizar ao jogar.
4. Pressione **F5**. Se o navegador permitir a captura, uma seta aparece na imagem do jogo. **Esc** solta o mouse sem interromper a partida. Clique na imagem para tentar a captura novamente. Use **Prender mouse ao jogar** na barra de Jogo para desativar essa opção.
5. Use a barra superior para pausar, avançar um passo ou reiniciar. A aba Cena permite observar a simulação por outro ângulo. Experimente outro formato durante a partida. **F5** encerra o teste e restaura a organização de edição.

## Projeto e console

**Projeto** mostra os arquivos do projeto atual. **Cenas**, **Scripts** e **Prefabs** são agrupamentos do arquivo `.somnium`. As imagens, os sons e os modelos GLB aparecem na raiz **Recursos**. Use Ctrl + F no painel para buscar. Percorra os arquivos com as setas, Enter para abrir e F2 para renomear. Use Alt + seta esquerda ou direita para navegar pelo histórico e Backspace para subir um nível.

Arraste arquivos do computador ou use **Importar**. Dê dois cliques para inserir um recurso ou prefab, abrir uma cena ou editar um arquivo C#. Você também pode arrastar um recurso para a cena. Arraste um objeto da Hierarquia para Projeto para guardar um prefab com seus filhos.

Clique na mensagem do rodapé para abrir o **Console**. Use os contadores para filtrar mensagens, avisos ou erros. **Agrupar** reúne ocorrências iguais. Selecione uma linha para ler e copiar o detalhe. Um duplo clique ou Enter em um diagnóstico C# com origem leva à linha do arquivo. O Console permite limpar ao jogar e pausar a partida ao detectar um erro.

A aba **Animação** edita quadros-chave. Depois de iniciar um teste, abra **Desempenho**, selecione uma métrica e passe o mouse no gráfico para comparar uma amostra com a média. **Congelar** preserva o gráfico enquanto a simulação continua. **Retomar** mostra as amostras mais recentes.

## Scripts C# como componentes

1. Crie um cubo em **Objeto → Formas 3D → Cubo** ou selecione um cubo da cena. No **Inspetor**, clique em **Adicionar componente → Novo script C#**. Outra opção é **Componente → Novo script C#**.
2. Em um projeto novo, dê à classe o nome `Girar` e clique em **Criar e adicionar**. A aba **C#** se expande para editar o código. O modelo inicial já gira o objeto.
3. Após a compilação, procure **Girar (C#)** no Inspetor. Altere **Velocidade** para `90` e pressione **F5**. O cubo gira 90 graus por segundo. Pressione **F5** de novo para voltar à edição.
4. Crie outro objeto e mova-o para o lado do cubo. Na aba **Projeto**, abra **Scripts** e arraste `Girar.cs` sobre o nome dele na **Hierarquia**. Se o objeto já estiver selecionado, solte o arquivo diretamente no **Inspetor**. Também é possível escolher o arquivo em **Adicionar componente**.
5. Ajuste a velocidade no segundo objeto. Ambos compartilham o mesmo código e cada um guarda seus próprios valores. Clique no nome do arquivo no Inspetor para editar o código compartilhado.

A caixa de seleção do componente ativa ou desativa aquela instância. A seta circular restaura os valores do script. O **X** remove o componente daquele objeto e conserva o arquivo em **Projeto → Scripts**.

Use **Ctrl + Enter** na aba C# para compilar. F5 também aguarda a compilação. Se houver erro, consulte a mensagem abaixo do código e o **Console**. Projetos antigos podem usar **Janela → Lua (compatibilidade)**.

## Atalhos

| Ação | Teclas |
| --- | --- |
| Salvar projeto | Ctrl + S |
| Nova cena | Ctrl + N |
| Importar arquivos | Ctrl + I |
| Exportar | Ctrl + B |
| Desfazer e refazer | Ctrl + Z e Ctrl + Y |
| Adicionar objeto | Ctrl + Shift + A |
| Criar script C# | Ctrl + Shift + N |
| Busca global e comandos | Ctrl + K |
| Buscar no painel | Ctrl + F |
| Maximizar ou restaurar painel | Shift + Espaço |
| Seleção múltipla ou intervalo na Hierarquia | Ctrl + clique ou Shift + clique |
| Selecionar as linhas visíveis da árvore | Ctrl + A |
| Renomear e excluir | F2 e Delete |
| Duplicar | Ctrl + D |
| Copiar e colar objetos | Ctrl + C e Ctrl + V |
| Enquadrar seleção | F |
| Cena, Jogo, Projeto, Console e C# | Ctrl + 1 a Ctrl + 5 |
| Iniciar ou encerrar o teste | F5 ou Ctrl + P |
| Pausar ou continuar | Ctrl + Shift + P |
| Avançar um passo | Ctrl + Alt + P |
| Abrir o manual | F1 |
| Acessar o menu | F10 |
