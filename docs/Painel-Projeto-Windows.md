# Painel Projeto no editor do Windows

O painel **Projeto** reúne os recursos do projeto aberto. Para remover um projeto da lista ou excluir seus arquivos, use o Hub. As pastas de **Assets** no editor agrupam os recursos por categoria. O caminho exibido no rodapé identifica o recurso dentro da Somnium.

## Localizar e organizar

- Clique em **Assets** para ver as pastas. Dê dois cliques em uma pasta para abri-la. As setas **Voltar** e **Avançar** recuperam a pasta, a pesquisa, a seleção e a posição da rolagem.
- Digite parte do nome para procurar na pasta atual. Escolha **Assets** ao lado do campo para incluir outras pastas. Uma busca feita na raiz já examina todas as categorias. O botão **×** encerra a busca.
- Clique em **Tipo** para escolher uma categoria ou escreva um filtro da tabela. Filtros de tipo pesquisam em todas as categorias. Vários tipos na mesma busca funcionam como alternativas. Todos os termos de nome precisam estar presentes, sem distinção de acentos ou maiúsculas.
- O botão de ordenação à direita de **Tipo** oferece a ordem do projeto, por nome ou por tipo e nome. Cada opção admite os dois sentidos.
- Alterne **Lista** e **Grade** pelos ícones no rodapé. Arraste o controle de tamanho ou use **Ctrl + roda do mouse** sobre os recursos. A grade mostra prévias das texturas e dos modelos GLB estáticos compatíveis. As miniaturas dos modelos são geradas em segundo plano para os itens visíveis. Modelos animados ou incompatíveis com o leitor de malhas estáticas podem aparecer com o ícone padrão. As esferas dos materiais aproximam a cor e o brilho. Use a prévia do Inspetor para conferir o material com seus mapas.
- O botão de colunas no canto superior direito mostra ou oculta a árvore. Arraste a divisória vertical para ajustar a largura. O painel preserva a pesquisa ao abrir o Console e voltar.
- O editor lembra automaticamente o último modo e o tamanho escolhido em **Lista** e **Grade**, mesmo ao abrir outro projeto ou reiniciar. O zoom fica no perfil do usuário, sem modificar a cena ou o histórico de edição.
- **Salvar layout…** guarda a largura das pastas, as colunas, o modo de exibição, os tamanhos e a ordenação. **Carregar layout…** restaura essas escolhas na sessão. Ao iniciar o editor, o último zoom ajustado manualmente tem prioridade sobre o layout inicial. Os favoritos continuam separados por projeto.

| Pesquisa | Resultado |
| --- | --- |
| `tipo:Material ceramica` | Materiais com “cerâmica” no nome |
| `t:Texture2D t:Script` | Texturas e scripts C# |
| `t:Scene` ou `t:Prefab` | Cenas ou prefabs |
| `t:Model` ou `t:AudioClip` | Modelos ou áudio |
| `t:Animation` ou `t:UI` | Objetos animados ou elementos de interface da cena ativa |
| `t:Tutorial` | Tutoriais disponíveis no editor |

## Salvar e reabrir pesquisas

1. Abra uma pasta, escolha o escopo e digite a consulta. Por exemplo, use `t:Texture2D t:Script` para reunir texturas e scripts.
2. Clique no **+** de **Favoritos** ou na seta ao lado da estrela e escolha **Salvar pesquisa como…**. Dê um nome à busca, como **Texturas e scripts**. Para aceitar um nome automático com um clique, use a estrela.
3. Clique no nome na árvore ou abra o menu da estrela com **Alt + ↓** no painel Projeto. O menu separa **Pesquisas salvas** de **Pastas favoritas** e funciona também no modo de uma coluna.

Cada pesquisa restaura a pasta de origem, o escopo e o texto com os filtros. Os resultados refletem os recursos disponíveis ao reabrir a busca. Uma pesquisa por nome em **Scripts** pode coexistir com a mesma pesquisa em **Assets**. Use **Voltar** e **Avançar** para alternar entre as consultas e as pastas visitadas.

Para renomear ou remover um favorito, clique com o botão direito no nome na árvore. Com a árvore oculta, abra o favorito e use a seta da estrela. Remover o favorito mantém a busca aberta. A estrela dourada também remove o favorito atual com um clique.

As preferências locais guardam até 32 favoritos por identificador de projeto, incluindo as pastas. Cada nome aceita até 80 caracteres e cada consulta até 512. Os favoritos ficam fora dos arquivos do jogo e do histórico de edição.

## Localizar referências na cena

1. Em **Prisma**, clique com o botão direito em **Materiais → Material_Dourado** e escolha **Localizar referências na cena**. A lista mostra os sete objetos que usam o material. A mesma ação aparece na [busca rápida](Busca-e-paineis-Windows.md) com o item selecionado.
2. Digite `t:MeshRenderer tampa` para filtrar as três tampas douradas. Compare os caminhos para distinguir os pais de cada uma.
3. Use **Enter** para enquadrar o resultado ou **Ctrl+Enter** para localizá-lo na Hierarquia. **Shift+Enter** seleciona todos os objetos que passaram pelo filtro. Use **Esc** para sair sem mudar a seleção.

A consulta funciona com materiais, scripts, texturas, modelos, áudio, prefabs e cenas. Também aparece no menu de um objeto da Hierarquia. Nesse caso, inclui filhos diretos, câmeras, juntas, agentes, ações e campos `GameObject` dos scripts com metadados disponíveis. Compile os scripts para atualizar os tipos dos campos.

A lista mostra uma linha por objeto da cena em edição. A coluna da direita identifica o vínculo. Um objeto pode usar a mesma textura na malha e no material. Referências da própria cena, como a imagem do céu, e vínculos construídos por código durante o jogo ficam fora desta lista.

## Trabalhar com um recurso

Selecione um resultado e clique no caminho do rodapé para revelá-lo na pasta. Clique com o botão direito no caminho para copiá-lo. O botão direito sobre o recurso abre ações específicas de sua categoria. Para aplicar um material ou anexar um script, arraste-o até o objeto da cena ou sua linha na Hierarquia.

Com o foco no painel, **Ctrl + F** ativa a pesquisa. As setas, **Home**, **End**, **Page Up** e **Page Down** percorrem os resultados. **Enter** na pesquisa passa à seleção e **Enter** na seleção abre o recurso ou executa a ação de duplo clique. Use **Alt + ←** e **Alt + →** para voltar e avançar. **Esc** encerra a pesquisa ou devolve o foco à cena.

**F2** renomeia materiais, cenas e prefabs ou abre o gerenciamento de scripts, texturas, modelos e áudio. **Ctrl + D** duplica materiais e cenas. **Delete** e os atalhos sem uma operação direta abrem o menu do recurso. Apertar **Delete** no painel não exclui o objeto selecionado na cena.
