# Componentes no editor para Windows

## Adicionar e localizar

Selecione um objeto na Hierarquia. Abra **Componente** no menu superior, clique em **Adicionar componente** no Inspetor ou use **Ctrl+Shift+A**. A janela mostra os grupos disponíveis para a seleção atual. Em cenas 2D, por exemplo, **Física 2D** oferece formas de caixa, círculo e cápsula.

Busque por categoria, nome em português ou nome conhecido da API. A busca aceita `fisica capsula`, `corpo rigido`, `UnityEngine.Rigidbody2D`, `SpriteRenderer` e `AudioSource`. Os nomes em inglês ajudam a localizar os recursos da Somnium. Os projetos continuam a usar o formato nativo da engine.

| Ação | Atalho na janela |
| --- | --- |
| Percorrer a lista | ↑ e ↓ ou Page Up e Page Down |
| Abrir a categoria | → ou Enter |
| Adicionar o item selecionado | Enter |
| Voltar à lista anterior | Alt+← ou Backspace com a busca vazia |
| Selecionar o texto da busca | Ctrl+F |
| Marcar ou desmarcar a estrela | Ctrl+D |
| Ver categorias, favoritos ou recentes | Ctrl+1, Ctrl+2 ou Ctrl+3 |
| Fechar a janela | Esc |

Os favoritos e os 16 componentes mais recentes ficam no perfil local em `Somnium/Preferencias/Componentes.json`. A janela mostra as opções pertinentes ao objeto selecionado. Os scripts C# são identificados por projeto. Para desmarcar um favorito, clique novamente na estrela.

## Filtrar os componentes de um objeto

Selecione um objeto e clique em **Filtrar componentes** no alto do Inspetor. Com o foco nesse painel, **Ctrl+F** seleciona o texto da busca. O contador mostra quantas seções correspondem à busca e quantas o objeto tem ao todo.

- Use `fisica` para reunir corpo e colisor, `corpo rigido` para ver apenas o corpo ou `UnityEngine.CapsuleCollider2D` para encontrar um colisor de cápsula em uma cena 2D.
- Busque por `SpriteRenderer`, `AudioSource`, `refletor` ou pelo nome de um script, como `Girar.cs`. A busca por `C#` mostra os scripts do objeto. Cada instância aparece em sua própria seção.
- Use **↑** e **↓** para percorrer os resultados e **Enter** para abrir a seção escolhida. **Esc** ou o **×** limpa o filtro e recupera a rolagem anterior no mesmo objeto. As seções abertas ou recolhidas por você mantêm esse estado.

Na seleção múltipla, a busca usa as seções do objeto principal e mantém a seleção. Para comparar objetos, troque a seleção sem limpar o filtro. O cadeado do Inspetor mantém a busca no objeto fixado. Ao abrir as propriedades da cena ou de um material, o editor limpa o filtro e oculta o campo.

## Voltar a uma seleção

No alto do Inspetor, use as setas ao lado do cadeado para voltar ou avançar entre objetos, grupos e materiais. O relógio abre o **Histórico de seleções**. A marca de seleção indica o item atual. Ao voltar a um grupo, o editor recupera também o objeto principal. Os filtros da Hierarquia e do Projeto continuam ativos.

O histórico guarda até 32 seleções distintas na memória da janela. Quando você volta e escolhe outro objeto, o novo caminho substitui os destinos seguintes. A fixação suspende a navegação até você soltar o cadeado. Trocar de cena ou abrir um projeto reinicia a lista. O histórico de edições e o arquivo do projeto permanecem intactos.

## Consultar os dados em Depuração

No menu **⋮** do Inspetor, escolha **Depuração**. A árvore mostra as chaves e os valores JSON do objeto, do material ou da cena em modo somente leitura. Na seleção múltipla, ela mostra o objeto principal. Para consultar a cena sem trocar de aba, escolha **⋮ > Propriedades da cena**. O cadeado e o histórico de seleções continuam disponíveis.

Clique na seta de um campo para abrir ou recolher os filhos. Use **Ctrl+F** no painel para buscar por nome ou caminho, como `mesh.shape` ou `position[0]`. Pressione **Enter** para revelar um resultado na árvore ou **Esc** para limpar a busca. O símbolo `$` representa o item inspecionado. Por exemplo, `$.entities[0].name` consulta o nome do primeiro objeto quando você inspeciona uma cena. O primeiro índice de uma lista é zero.

Clique com o botão direito em uma linha e escolha **Copiar caminho** ou **Copiar valor JSON**. Com a linha selecionada, **Ctrl+Shift+C** copia o caminho e **Ctrl+C** copia o valor. As aspas de textos fazem parte do JSON. O botão de atualizar ao lado do nome relê os dados.

As coleções usam páginas de 64 itens. Uma busca comum examina até 4.096 campos, com até 1.024 linhas exibidas e 32 níveis de profundidade. Quando aparecer **Busca parcial**, use um caminho completo iniciado por `$` para consultar diretamente um índice distante. O painel abrevia textos longos na tela. Se o valor ultrapassar 65.536 caracteres ou os limites de percurso, copie um campo menor ou o caminho. O editor avisa quando não consegue copiar o valor inteiro.

Clique em **Normal** para voltar à edição e recuperar o filtro de componentes. Também é possível alternar entre os modos pela busca de comandos com **Ctrl+K**.

## Configurar o Inspetor

- Clique no título de uma seção para abrir ou recolher os campos. **Alt+clique** deixa apenas aquela seção aberta. O menu do Inspetor permite expandir ou recolher todas, inclusive os scripts.
- Use o menu de três pontos do componente ou o botão direito no título para consultar as ações disponíveis. Nos scripts C#, a caixa no cabeçalho controla a ativação, mesmo com a seção fechada. **Mover para cima** e **Mover para baixo** reorganizam os scripts do objeto.
- Para configurar um objeto físico, adicione uma forma de colisor e depois **Corpo dinâmico**. Se o objeto ainda não tiver colisor, a Somnium cria um automaticamente. A física exige objetos na raiz da cena.
- A seção **Corpo** controla movimento, massa, gravidade, arrasto, velocidade e travas de posição. **Colisor** reúne forma, centro, tamanho, gatilho, camadas e material de contato. Em cenas 2D, as travas são X e Y. Em 3D, há também Z.
- Corpo e colisor compartilham os dados físicos do objeto. Copiar ou restaurar o conjunto afeta ambos. Use **Remover corpo e manter colisor** no menu do corpo para deixar a forma estática. Use **Ctrl+Z** para desfazer.

Em **Interface**, escolha diretamente um botão, imagem, barra ou texto. Em **Renderização**, selecione o tipo de luz desejado. É possível editar os valores iniciais no Inspetor logo após a inclusão.

## Editar uma transformação

Em **Transformação**, clique com o botão direito no nome **Posição**, **Rotação** ou **Escala** para copiar, colar ou redefinir os três valores. O mesmo menu sobre uma letra ou um número atua naquele eixo. O texto copiado pode ser usado em outra janela. Para colar um vetor, separe os números por vírgulas e use ponto decimal, como `1.5, 0, -2`. Um eixo sozinho também aceita `1,5`.

Clique na corrente ao lado de **Escala** para manter as proporções. Numa escala de `2, 3, 4`, digitar `6` em X produz `6, 9, 12`. A corrente fica azul enquanto estiver ativa na janela. Para sair, clique nela novamente. Se o eixo de partida estiver zerado, desligue a corrente antes de alterá-lo. Colar o vetor inteiro e redefinir um eixo aplicam os valores exatos.

Com vários objetos selecionados, um traço indica os eixos com valores diferentes. **Copiar** usa o objeto principal. Digitar ou colar aplica o valor aos objetos desbloqueados, e a corrente calcula as proporções de cada objeto separadamente. Se o objeto principal estiver bloqueado, desbloqueie-o primeiro. **Ctrl+Z** desfaz a operação inteira.

## Reutilizar valores de um script C#

No menu **⋮** do script, escolha **Copiar componente C#**. Em outro objeto, abra o menu de uma instância do mesmo script e use **Colar valores**. Cada destino mantém seu identificador. Se houver dois componentes do mesmo script e você escolher o segundo, a operação atualiza o segundo em cada objeto. Se faltar essa instância em algum destino, o grupo permanece intacto.

Para anexar outra cópia, escolha **Colar como novo componente** no menu de um script ou procure **Colar** na janela **Adicionar componente**. Para editar o arquivo, escolha **Abrir no VS Code** ou **Abrir no editor interno**.

## Organizar a paleta pelo código

Crie um arquivo `Motor.cs` sem selecionar um objeto. Insira o código abaixo, salve e aguarde a análise C#. Na cena 3D, selecione um objeto vazio na raiz, pressione **Ctrl+Shift+A** e abra **Veículos → Motor do carro**. A Somnium inclui a cápsula, o corpo e o script juntos. **Ctrl+Z** desfaz o conjunto.

```csharp
using Somnium;

[AddComponentMenu("Veículos/Motor do carro", -10)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Motor : SomniumBehaviour
{
    [Range(0, 200)] public float potencia = 60;
    [Space(8), TextArea(2, 4)] public string instrucoes = "Ajuste a potência.";
}
```

O caminho em `AddComponentMenu` define a categoria e o título. Os níveis anteriores ao último nome aparecem juntos na categoria. Números menores vêm antes na ordenação. Uma cadeia vazia oculta o script da paleta. Você ainda pode editá-lo na pasta **Scripts**.

Com a análise concluída, `DisallowMultipleComponent` impede uma segunda instância na paleta, no arraste e na colagem como novo. `RequireComponent` pode incluir outros scripts do projeto e componentes nativos compatíveis, como luz, áudio, câmera, renderizador, corpo e colisor. O editor preserva a configuração dos componentes existentes e recusa uma forma de colisor incompatível. Em 2D, use os tipos correspondentes, como `Rigidbody2D` e `CircleCollider2D`.

As regras de autoria se aplicam ao anexar um script já analisado. Alterar os atributos de um script já vinculado não reescreve os objetos existentes. Dependências circulares ou incompatíveis impedem a inclusão no grupo inteiro.
