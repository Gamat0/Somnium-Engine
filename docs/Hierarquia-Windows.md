# Hierarquia do editor para Windows

O painel **Hierarquia**, à esquerda, lista os objetos da cena aberta. O número ao lado de **Nome** conta as linhas de objetos visíveis no painel. As guias conectam cada filho ao ramo do pai. Os cubos azuis identificam instâncias de prefab e seus objetos vinculados.

## Desfazer e refazer uma edição em grupo

Selecione dois ou mais objetos e mova o grupo na Cena. Use **Ctrl + Z** para desfazer a edição e **Ctrl + Y** para refazê-la. O histórico acompanha a seleção múltipla, o objeto ativo e a âncora usada com **Shift**. Ao excluir um grupo, desfazer recupera os objetos e a seleção que estava em uso.

Cada clique que muda a seleção na Hierarquia ou na Cena ocupa uma etapa. Um intervalo com **Shift** ou um retângulo de seleção também conta como uma única etapa. Clicar de novo no mesmo objeto já selecionado individualmente mantém o histórico.

Por exemplo, mova três objetos juntos e clique só no segundo. O primeiro **Ctrl + Z** seleciona os três na posição nova. O segundo devolve cada um à posição anterior. Use **Ctrl + Y** ou **Ctrl + Shift + Z** duas vezes para reaplicar o movimento e voltar ao segundo objeto. Uma simples escolha depois de desfazer preserva a opção de refazer. A navegação pelas setas do Inspetor continua independente.

## Navegar e buscar

Clique em uma linha para levar o objeto ao Inspetor. Com uma seleção única, o rodapé mostra o caminho até o objeto. Clique ali para localizá-lo na árvore, inclusive depois de uma busca. Um clique no nome da cena retorna aos ajustes da cena.

| Ação | Como fazer |
| --- | --- |
| Ir ao objeto anterior ou seguinte | ↑ ou ↓ |
| Abrir um ramo ou entrar no primeiro filho | → |
| Recolher um ramo ou voltar ao pai | ← |
| Abrir ou recolher todos os ramos abaixo de um objeto | Alt e clique na seta |
| Avançar ou voltar uma página | Page Down ou Page Up |
| Ir ao primeiro ou último objeto da lista | Ctrl + Home ou Ctrl + End |
| Selecionar um intervalo | Shift e clique, Shift + ↑ ou Shift + ↓ |
| Adicionar ou retirar um objeto da seleção | Ctrl e clique |
| Incluir todos os descendentes | Botão direito e **Selecionar ramo** |
| Enquadrar na vista Cena | Duplo clique ou Enter |

Pressione **Ctrl + F** para buscar. Experimente **nome:Porta**, **estado:filho**, **estado:prefab** ou **estado:bloqueado**. Combine critérios, por exemplo **estado:filho nome:Porta**. O botão de filtro dá acesso aos componentes, camadas e etiquetas. Os resultados incluem objetos de ramos recolhidos.

Na busca, pressione **↓** para ir ao primeiro resultado ou **↑** para ir ao último. Com o foco na lista, pressione **→**, **←** ou **Esc** para limpar a consulta e revelar a seleção na árvore. Para evitar mudanças de ordem ambíguas, as operações de arraste e reordenação de objetos ficam indisponíveis durante a busca.

## Guardar e recuperar seleções

Selecione as luzes de uma sala e pressione **Ctrl + Shift + 1**. Selecione outro objeto e use **Ctrl + 1** para voltar às luzes. Os números de **0 a 9** da fileira superior oferecem dez posições por cena. Guardar outra seleção com o mesmo número substitui os membros e preserva o nome escolhido.

Abra a estrela da Hierarquia ou pressione **Ctrl + Alt + S** para ver os **Conjuntos de seleção**. Use as setas para escolher a posição e **Enter** para recuperar. **Ctrl + S** guarda ou atualiza na paleta, **F2** renomeia e **Del** limpa a posição após confirmação. **Esc** cancela. Limpar um conjunto preserva os objetos.

Os conjuntos ficam nas preferências locais do projeto e da cena. A recuperação procura os objetos pelo ID, inclusive depois de uma mudança de nome ou de pai. A árvore abre os ramos, limpa a pesquisa e seleciona os membros disponíveis sem revelar objetos ocultos na vista Cena. Se todos tiverem sido excluídos, a seleção atual é preservada. Desfazer a exclusão torna os membros disponíveis novamente.

## Renomear em lote

Selecione vários objetos e pressione **F2**. Em **Nome base**, mantenha o campo vazio para conservar o nome individual ou digite um nome comum. Em **Substituir texto**, indique o trecho a procurar e o novo texto. A busca distingue maiúsculas de minúsculas.

Para obter **Cais_Lanterna_008**, **Cais_Lanterna_009** e os próximos nomes, use o prefixo **Cais_**, a base **Lanterna** e marque **Numerar**. Escolha **8** como início, **3** dígitos e **_** como separador. A tabela mostra o resultado antes da aplicação. Os itens visíveis seguem a ordem da Hierarquia. Seleções fora do filtro ou em ramos fechados vêm depois, na ordem da cena.

Objetos bloqueados mantêm o nome e não consomem números. Nomes repetidos entre irmãos geram um aviso. Um nome vazio, com quebra de linha ou acima de 256 caracteres impede a aplicação. **Esc** cancela e **Ctrl + Z** desfaz todo o lote. Com um único objeto selecionado, **F2** mantém a edição individual.

## Organizar a cena

Use o botão direito em um objeto para acessar os comandos de parentesco. A busca rápida **Ctrl + K** também aceita termos como **>pai vazio**, **>colar como filho** e **>conjuntos**.

| Ação | Resultado |
| --- | --- |
| **Ctrl + Shift + G** · Criar pai vazio | Insere um pai no lugar do primeiro irmão selecionado. O centro usa as posições locais dos irmãos e as poses no mundo são preservadas. |
| **Mover para a raiz** | Retira os ramos selecionados do pai atual e conserva as poses no mundo quando a transformação é representável. |
| **Ctrl + C**, escolher um destino e **Ctrl + Shift + V** | Cola como filho e conserva a pose no mundo do instante da cópia. |
| **Colar como filho mantendo posição local** | Reutiliza a posição, rotação e escala locais. É útil para repetir detalhes em suportes diferentes. |
| **Ctrl + D** | Duplica a seleção sem substituir os objetos guardados por **Ctrl + C**. |

Para criar um pai vazio, escolha um objeto ou vários irmãos. Selecionar um antepassado e um dos seus filhos mantém o ramo unido. Para reunir objetos de pais diferentes, use **Agrupar seleção**. Para inserir um pai entre filhos vinculados de um prefab, edite o prefab ou desvincule a instância primeiro.

Ao colar, escolha um único destino desbloqueado. A cópia recebe novos IDs, preserva os vínculos internos e inclui os volumes de seus objetos. Se qualquer ramo ultrapassar os 64 níveis ou a transformação mundial exigir uma deformação incompatível, a operação inteira é recusada. A colagem local dispensa a inversão da escala do destino.

### Criar vários objetos sob o mesmo pai

Escolha **Definir como pai padrão** no menu do objeto. O alfinete marca onde aparecerão os próximos objetos criados pelo menu, incluindo recursos instanciados pelo painel Projeto. A escolha continua valendo ao selecionar outra linha. Clique no alfinete ou use **Limpar pai padrão** no menu **…** da Hierarquia para voltar à raiz.

O editor lembra um pai por cena enquanto o projeto está aberto. Bloquear ou excluir o pai desfaz a escolha. Objetos que exigem a raiz, como os corpos físicos, continuam nela. Para evitar instâncias aninhadas, um prefab criado enquanto o pai padrão pertence a outro prefab também vai para a raiz. Criar um filho vazio, inserir um pai vazio ou colar como filho usa a seleção explícita.

### Mover e reordenar

Para criar um objeto na origem local de outro, selecione apenas o pai e use **Ctrl + Shift + N** ou clique com o botão direito e escolha **Criar filho vazio**. Com o painel em foco, use o ponteiro para mover um objeto ou uma seleção.

| Destino do arraste | Resultado |
| --- | --- |
| Centro da linha | O objeto passa a ser filho do destino |
| Borda superior ou inferior | O objeto passa a ser irmão do destino e fica antes ou depois dele |
| Nome da cena ou área livre após a lista | O objeto volta à raiz |
| Contorno vermelho | O destino é inválido |

Pressione **Esc** durante o arraste para cancelar. Use **Alt + ↑** ou **Alt + ↓** para reordenar irmãos. As ações preservam a ordem relativa dos itens selecionados. Se pai e filho forem selecionados juntos, o ramo se move uma vez. Cada mudança de ordem ou de pai ocupa uma etapa no histórico de **Ctrl + Z** e **Ctrl + Y**.

Ao trocar o pai, a Somnium recalcula a transformação local para preservar posição, rotação e escala no mundo. O editor recusa ciclos, escalas não invertíveis e transformações que introduziriam cisalhamento. Colisores, controladores, agentes e mapas de blocos sólidos precisam permanecer na raiz. Reordenar os filhos de um prefab mantém os vínculos. Retirar um filho vinculado da instância desvincula esse ramo do prefab.

## Inspecionar sem alterar o jogo

Passe o ponteiro sobre a linha para acessar o olho e o cadeado. O cadeado protege a seleção na vista e impede mover o objeto pela árvore. O olho controla a visibilidade na vista Cena. Um olho riscado em tom mais claro identifica o objeto ocultado diretamente. Os descendentes herdam essa ocultação.

- **H** oculta a seleção. Use **H** novamente em um objeto oculto para revelar também os pais.
- **Shift + H** isola a seleção, seus descendentes e os pais necessários para exibi-la. O rodapé azul indica o isolamento. Use **Shift + H** outra vez ou o X do rodapé para recuperar a visibilidade anterior.
- O olho do cabeçalho revela todos os objetos e encerra o isolamento. Os controles de camada e o estado ativo de cada objeto continuam valendo.

Os atalhos locais funcionam com foco na Hierarquia. Os atalhos globais personalizados têm prioridade. Em **Editar → Atalhos de teclado**, procure **Hierarquia** para mudar as combinações dos conjuntos, do pai vazio e da colagem. Quando uma tecla já estava personalizada em um perfil anterior, o editor conserva o comando escolhido pelo usuário.
