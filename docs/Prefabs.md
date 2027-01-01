# Prefabs

Um **prefab** guarda um objeto, seus componentes e seus filhos como modelo reutilizável. Cada cópia inserida em uma cena é uma **instância**. Você pode ajustar uma instância, usar suas alterações para atualizar o modelo ou transformá-la em um modelo independente.

## Montar e reutilizar um objeto

1. Em uma cena 3D, use **Objeto → Formas 3D → Cubo**. No Inspetor, dê ao cubo o nome `Poste`.
2. Clique com o botão direito em **Poste** na Hierarquia e escolha **Criar filho → Formas 3D → Esfera**. Renomeie a esfera para `Lâmpada` e ajuste sua posição Y para `1,5`.
3. Arraste **Poste** da Hierarquia para o painel **Projeto**. Você também pode selecionar a raiz e clicar no ícone **Salvar como prefab** ao lado do nome no Inspetor.
4. Dê ao modelo o nome `Lanterna` e clique em **Criar**. A raiz da primeira instância aparece em azul na Hierarquia. O Inspetor mostra o vínculo com **Lanterna**.
5. Abra **Projeto → Prefabs**. Arraste **Lanterna** para a cena ou dê dois cliques no arquivo. Mova a nova instância para o lado e renomeie a raiz para `Poste leste`.

Use **Ctrl + D** na raiz para duplicar uma instância inteira. Se duplicar apenas um filho, a cópia será uma adição local até você aplicar as alterações ao prefab.

## Encontrar uma instância

O nome do prefab no Inspetor abre sua pasta no Projeto e destaca o arquivo. Se estiver editando um filho, use **Raiz** para selecionar o objeto que controla o vínculo.

Em **Projeto → Prefabs**, o número na miniatura indica quantas instâncias existem nas cenas do projeto. Selecione o arquivo e clique na contagem no rodapé ou use o botão direito e **Localizar instâncias**. A lista mostra a cena, o nome do objeto e sua posição local. Clique em uma linha para abrir a cena e enquadrar a instância.

Na Hierarquia, a busca pelo nome do prefab também encontra raízes com nomes diferentes. Digitar `Lanterna` encontra tanto **Poste** quanto **Poste leste**.

## Aplicar e reverter alterações

Mude a cor de **Lâmpada** em uma das instâncias. Volte à raiz e escolha uma ação no Inspetor.

| Ação | Resultado |
| --- | --- |
| **Aplicar** | Atualiza o modelo com os componentes e filhos da instância selecionada. As próximas inserções usarão a nova cor. As instâncias que já existem continuam com os próprios ajustes. |
| **Reverter** | Restaura somente a instância selecionada a partir do modelo salvo. Para ver a nova cor em **Poste leste**, selecione sua raiz e use esta opção. |
| **Variante** | Cria um novo prefab independente a partir desta instância e a vincula ao novo arquivo. Os dois modelos podem evoluir separadamente. |
| **Opções do prefab → Desvincular instância** | Mantém o objeto, seus filhos e os valores locais na cena e encerra o vínculo com o modelo. |

Para distribuir a alteração por todas as cenas, clique com o botão direito no arquivo em **Projeto → Prefabs** e escolha **Atualizar todas as instâncias**. O mesmo comando fica no menu de três pontos do Inspetor. Revise a quantidade de instâncias, cenas e filhos afetados. Marque a caixa de confirmação e clique em **Atualizar todas**.

**Reverter e atualizar substituem os ajustes locais**, inclusive componentes, valores dos campos C#, rotação, escala e filhos. Filhos locais que ainda não fazem parte do prefab são removidos. Use **Variante** antes de atualizar se quiser guardar outra configuração.

O nome, o pai, o bloqueio de edição e a posição local de cada raiz são preservados. Em uma interface, o centro X e Y da raiz também é mantido. Aplicar uma mudança de posição da raiz conserva a posição original de inserção do modelo.

A variante guarda suas próprias propriedades e seus filhos. Recursos e arquivos C# podem continuar compartilhados entre os modelos. Editar o código de um arquivo afeta todos os objetos que o usam.

**Ctrl + Z** desfaz a operação inteira, inclusive uma atualização em várias cenas. **Ctrl + Y** refaz. Salve o projeto com **Ctrl + S**.

## Referências e proteção dos filhos

- **Dentro do modelo.** Se o campo `GameObject` de um componente C# aponta para **Lâmpada**, uma nova instância aponta para a própria lâmpada. O mesmo princípio vale para alvos de câmera, navegação e eventos.
- **Na cena.** O modelo é reutilizável em outras cenas. Um alvo fora da hierarquia fica na instância atual e precisa ser escolhido nas novas instâncias. Ao reverter, a Somnium mantém o alvo externo quando o campo correspondente continua disponível e o modelo não especifica um alvo interno.
- **De outros objetos para a instância.** Uma câmera ou script pode referenciar um filho que foi renomeado ou reordenado. O vínculo usa um identificador estável. Se uma atualização remover um filho ainda usado por outro objeto, a operação é interrompida antes de alterar qualquer cena. Troque o destino indicado no aviso e tente novamente.
- **Por nome.** Texto em scripts como `Game.Spawn("Lanterna", transform.position)` continua literal. Revise esses nomes ao renomear arquivos ou objetos.

Ao excluir o arquivo do prefab, as instâncias são desvinculadas e permanecem nas cenas. Remova antes os eventos que usam esse modelo para criar objetos.

## Limites e arquivos anteriores

Cada modelo aceita uma raiz e até 4.096 objetos, incluindo os filhos. Uma instância de outro prefab dentro dessa hierarquia precisa ser movida para fora ou desvinculada antes de aplicar ou reverter o grupo. O editor também evita atualizações que removeriam a câmera principal ativa ou excederiam o limite de objetos da cena.

Projetos anteriores podem ter raízes vinculadas sem identificadores dos filhos. Na primeira aplicação ou reversão, o editor identifica esses filhos pelo pai, pelo nome e pela ordem entre irmãos. Confira as referências na primeira atualização, especialmente se já existiam irmãos com o mesmo nome.
