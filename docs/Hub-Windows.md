# Hub da Somnium

Abra **Somnium.Hub.exe** e use **Projetos** para retomar o trabalho. Você pode fechar o Hub depois de abrir um jogo. Cada projeto fica em um processo do editor. Selecionar um cartão em uso traz a janela existente para a frente.

Passe o ponteiro sobre o nome do projeto para conferir a versão do jogo e o editor que o Hub usará. **Abrir com** indica a instalação escolhida para abrir o projeto. Quando o perfil local tem um registro da última gravação, a dica mostra também qual editor o salvou. Abrir um projeto em outra versão só muda esse registro quando você o salva.

Se o registro local estiver ausente, confira a versão com quem enviou o projeto. Uma troca externa que preserve caminho, data e tamanho pode deixar a indicação antiga. Em projetos portáteis, o editor confere separadamente o conteúdo ao salvar.

## Reconhecer uma pasta da Unity

Arraste a raiz do projeto da Unity ou sua pasta `Assets` para o Hub. Também é possível usar **Projetos → Adicionar → Adicionar projeto em pasta**. Se houver `Assets` e `ProjectSettings` na raiz, o Hub mostra a versão do Editor encontrada em `ProjectSettings/ProjectVersion.txt` ou informa que ela é desconhecida. A pasta de origem e a lista de projetos permanecem intactas.

Para trazer o conteúdo, abra ou crie um projeto da Somnium em outra pasta e siga o [guia de importação da Unity](Importar-da-Unity-Windows.md). Se a pasta selecionada já contém o manifesto da Somnium, o Hub dá prioridade a ele.

## Escolher onde editar scripts

Em **Preferências → Editor de scripts C#**, selecione **VS Code** ou **Interno**. A opção **Localizar** permite escolher `Code.exe` ou retomar a detecção automática. O caminho exibido ajuda a conferir qual instalação será usada. A preferência é compartilhada pelos editores deste perfil e vale já na próxima abertura de um script. Veja [como sincronizar o código](Scripts-Windows.md).

## Criar o primeiro projeto

1. Clique em **Novo projeto** ou pressione **Ctrl + N**.
2. Escolha uma cena 2D ou 3D em **Básicos**. Em **Exemplos**, selecione um dos [oito jogos](Modelos-e-estilos.md), compare os estilos e pressione **F5** para experimentar sem criar o projeto. **Estudos** abre projetos com aulas no editor.
3. Informe um nome e o local de gravação. O caminho aparece antes da criação. Se já houver um item nesse destino, mude o nome ou escolha outra pasta.
4. Escolha **Pasta** para editar cenas, scripts e recursos como arquivos separados. Escolha **Portátil** para transportar o projeto em um único arquivo `.somnium`.
5. Clique em **Criar projeto**. O Hub grava a cópia com identidade própria e abre o editor. Use **Ctrl + S** para gravar as próximas alterações.

Use **Modelos → Importar** para reaproveitar um arquivo portátil. Para criar seu próprio modelo a partir de uma cena no editor, escolha **Arquivo → Salvar como modelo**. Os modelos pessoais ficam em **Modelos → Meus**. O original permanece intacto.

## Organizar a biblioteca

- **Adicionar** registra um arquivo ou uma pasta existente. Escolha a pasta que contém `Projeto.somnium.json`. Para abrir direto no editor, pressione **Ctrl + O** ou solte o projeto na janela.
- Em **… → Editar etiquetas**, digite até cinco nomes separados por vírgulas. Cada nome comporta até 24 caracteres. Pesquise por `#acao` para localizar jogos com a etiqueta **Ação**. Deixe o campo vazio para remover as etiquetas. Elas ficam no perfil local e não alteram o projeto.
- Clique em uma etiqueta na linha ou no cartão para filtrar pela etiqueta exata. Clique nela novamente para sair do filtro. O botão **+N** mostra as outras etiquetas daquele projeto.
- A barra lateral mostra as etiquetas mais usadas e o total de projetos de cada uma na biblioteca. Clique no título **Etiquetas** ou em **Filtrar → Etiquetas** para ver a lista completa em ordem alfabética. Escolha **Sem etiquetas** para encontrar projetos que ainda precisam de organização.
- Combine uma etiqueta com a busca, os favoritos e um filtro de tipo. Acima dos resultados, clique no **×** de um filtro para retirar só aquele critério. **Limpar tudo** também apaga a pesquisa e mantém a ordenação e o modo de exibição.
- A estrela marca um projeto como favorito. A estrela da barra superior filtra a biblioteca. Combine a pesquisa por nome ou caminho com um filtro de formato, dimensão ou uso.
- Em **Recentes**, escolha a ordem de exibição. As opções incluem abertura recente, nome crescente, nome decrescente e data de modificação. **Preferências** permite exibir os favoritos primeiro.
- A biblioteca começa em lista e guarda sua escolha entre lista e grade. Os dois botões ficam à direita da ordenação. Clique em **Nome do projeto** para alternar entre A–Z e Z–A. Clique em **Recentes** ou **Modificação** para trocar a data usada na ordenação.
- A coluna **Abrir com** mostra o editor padrão desta instalação. Clique na versão para escolher outro editor local. O Hub mostra **Em uso** quando o projeto já está aberto. O número exibido indica qual editor vai abrir o projeto, sem informar qual versão o salvou pela última vez.
- Confira o caminho abaixo do nome para distinguir projetos com títulos iguais. O menu **…** também oferece **Copiar caminho** e **Exibir no Explorador**.
- **Renomear título** preserva o caminho e guarda uma cópia do conteúdo anterior em `Documentos/Somnium/Backups`. Feche o editor desse projeto primeiro.
- **Duplicar** copia a última versão gravada e cria uma nova identificação. Salve as alterações pendentes antes de duplicar. A cópia pode usar outro formato. Em uma pasta, somente o conteúdo registrado no índice compõe a cópia.

## Recuperar um projeto movido

Se um disco estiver desconectado ou faltar o arquivo do projeto ou da cena inicial, o cartão de **Recentes** continua na biblioteca. Reconecte o disco e use **Verificar**. Se mudou o arquivo de lugar, use **Localizar** e escolha o documento do mesmo projeto e formato. Uma cópia criada com **Duplicar** tem outra identificação.

O Hub conserva o favorito e tenta reunir as etiquetas. Se a união ultrapassar cinco, confira o aviso e as etiquetas do destino. O Hub bloqueia a edição e o descarte de projetos indisponíveis. Se o documento já estiver aberto por um caminho equivalente, a janela existente volta ao primeiro plano.

## Remover, restaurar ou excluir

Clique em **…** no cartão ou use o botão direito do mouse. Confira o título e o local do projeto antes de confirmar uma operação.

**Remover da lista** oculta o cartão e mantém todos os arquivos onde estão. Para exibi-lo novamente, use **Desfazer**, **Adicionar** ou abra o projeto de novo.

**Mover para a lixeira** retira o arquivo portátil ou a pasta de sua localização original. Você pode desfazer a operação pelo aviso na parte inferior da tela ou usar **Lixeira → Restaurar** mais tarde. A restauração não substitui outro item no destino. Se houver conflito, mova o item existente e tente novamente.

A lixeira pertence ao Hub. A Somnium guarda o projeto no mesmo disco, em uma subpasta oculta chamada `.Somnium-Lixeira`, ao lado do caminho original. A ficha de restauração fica em `Documentos/Somnium/Lixeira`. Mantenha ambos e conecte o disco de origem para restaurar um projeto externo. O espaço em disco continua ocupado enquanto o item estiver na lixeira.

**Lixeira → Excluir…** apaga a cópia de forma definitiva. A confirmação exige digitar o título exato e vale somente para o item selecionado. Os backups anteriores, os modelos e as cópias independentes continuam disponíveis em seus próprios locais.

O Hub bloqueia a movimentação de projetos abertos, de caminhos com links ou junções e de pastas com arquivos fora do índice. Um repositório com diretório `.git` é um exemplo de pasta protegida. Use **Remover da lista** para ocultar o cartão sem tocar nesse conteúdo. A opção **Recuperação** dá acesso às cópias de trabalho que o editor mantém em caso de interrupção.

## Editores, estudos e preferências

A página **Editores** mostra a instalação atual e procura outras distribuições da Somnium com editor separado em pastas vizinhas. Use **Localizar** para informar a pasta extraída de outra versão. Com o projeto fechado, escolha **… → Abrir com versão** no cartão para selecionar um editor local. O Hub pede confirmação antes de iniciar um executável externo. Use uma cópia do projeto ao testar versões diferentes. **Esquecer instalação** retira um local adicionado manualmente da lista e preserva os arquivos.

Em **Aprender**, escolha um dos nove estudos e crie sua cópia para seguir a aula correspondente. Na [Oficina de luz e movimento](Oficina-de-luz-Windows.md), compare um motor e uma mola angular e ajuste as sombras durante a partida. Na [Bancada de torque](Fisica-Avancada-Windows.md), aplique impulsos aos três volantes e compare o giro de cada um. Em [Farol da Enseada](Skybox-Windows.md), experimente o céu e as sombras com uma luz direcional. O guia e os estudos são locais. Em **Preferências**, configure a pasta de criação, o formato inicial, a prioridade dos favoritos e o modo de exibição. A opção de renderização por software usa Direct3D 12 WARP nos próximos editores iniciados pelo Hub. Pode ser mais lenta que a GPU. Trocar a pasta padrão preserva os projetos anteriores.

## Atalhos do Hub

| Teclas | Ação |
| --- | --- |
| Ctrl + N | Criar projeto |
| Ctrl + O | Abrir arquivo no editor |
| Ctrl + K ou Ctrl + F | Focar a busca |
| Setas, Home e End | Selecionar cartão ou linha |
| Enter | Abrir a seleção ou confirmar um campo válido de criação |
| Ctrl + B | Alternar favorito no projeto selecionado |
| Ctrl + D | Preparar uma cópia |
| F2 | Editar título |
| Delete | Abrir a confirmação de envio à lixeira |
| Esc | Limpar a busca ou voltar |
| F5 | Atualizar a biblioteca |
| F1 | Abrir o guia |

Os atalhos de edição funcionam sobre a seleção. Quando o cursor está em um campo de texto, os comandos de digitação continuam disponíveis.
