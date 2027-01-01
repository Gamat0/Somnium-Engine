# Scripts C# no Windows

Para travar a mira, liberar o mouse nos menus ou criar uma seta personalizada, veja [Cursor por C#](Cursor-CSharp-Windows.md).

Para ligar um botão a uma função ou editar uma lista de chamadas persistentes, consulte [Eventos no Inspetor](Eventos-no-Inspetor-Windows.md).

## Primeiro componente

1. Selecione um cubo na Hierarquia e abra **Scripts → Novo script C#**. Em janelas pequenas, procure **Scripts C#** em Ferramentas.
2. Digite `Rotacao`. A Somnium cria `Rotacao.cs` com uma classe de exemplo. Para experimentar o Inspetor, substitua o conteúdo pelo código abaixo.
3. No VS Code, salve com **Ctrl+S** e volte à Somnium. O novo componente já está anexado ao objeto selecionado. Sem seleção, o arquivo entra apenas na pasta de scripts. Se estiver usando o editor interno, clique em **Aplicar** para criar o arquivo e o vínculo.
4. A Somnium analisa os scripts assim que o código muda. Para conferir o projeto novamente, pressione **Ctrl+Enter** na Somnium. Dê dois cliques em um erro no Console para abrir o arquivo na linha e coluna indicadas.
5. No Inspetor, ajuste a velocidade. Anexe o mesmo script a outro objeto e altere a velocidade dele. Cada instância mantém seu próprio valor. Salve o projeto e use **F5** para jogar.

```csharp
using Somnium;

public class Rotacao : SomniumBehaviour
{
    [Header("Movimento")]
    [SerializeField, Range(-180, 180), Tooltip("Graus por segundo")]
    private float velocidade = 60f;
    public bool girar = true;

    void Update()
    {
        if (girar)
            transform.Rotate(0, velocidade * Time.deltaTime, 0);
    }
}
```

## Editar no Visual Studio Code

Em **Scripts → Editor de scripts**, use **Instalar assistência C# no VS Code** se essa opção estiver disponível. Para instalar em outra máquina, leve o arquivo `VSCode/Somnium-CSharp.vsix` junto do projeto de código. Consulte o [guia de assistência](IDE.md#assistência-no-vs-code) para instalar o pacote avulso.

Dentro de um método, digite `transform.` e pressione **Ctrl+Espaço**. Passe o mouse sobre um nome para ler a assinatura. Com **F12**, abra a declaração do script ou a referência da API. O comando **Somnium: Consultar API do projeto** pesquisa os tipos da versão em uso.

No editor do Windows, abra **Projeto → Scripts** e dê dois cliques em um arquivo `.cs`. Também é possível clicar no nome do arquivo no Inspetor ou selecionar um objeto na Hierarquia e usar **C#** no rodapé. Quando há vários scripts no objeto, escolha um da lista.

**Visual Studio Code** é a opção inicial. A Somnium procura a instalação normal e a versão Insiders, inclusive em outros discos. Para indicar uma instalação portátil, escolha **Scripts → Editor de scripts → Localizar Code.exe**. Para usar sempre o editor integrado, selecione **Editor interno** nesse menu. O botão direito em um arquivo permite abrir qualquer um dos dois sem mudar a preferência. Na falta do VS Code, a edição padrão recorre ao editor interno.

| Onde | O que fazer |
| --- | --- |
| VS Code | Salve o `.cs` em UTF-8 com **Ctrl+S** e volte à janela da Somnium. |
| Somnium | Confira os campos no Inspetor e os erros no Console. **Ctrl+Z** desfaz o lote importado. **Ctrl+S** salva o projeto com as cenas e o código. |
| Durante o jogo | Pare a prévia para importar as edições. Inicie outra partida com **F5** para executar o novo código. |
| Arquivo criado no VS Code | Use **Scripts → Revisar alterações do VS Code**. Confira e aplique o arquivo, depois anexe a classe ao objeto. |
| Duas versões alteradas | Compare as versões no mesmo comando. O conflito começa desmarcado. Marque o arquivo para usar a versão externa. Para manter a versão da Somnium e preservar a outra em disco, desconecte a pasta e abra o script de novo. |

**Scripts → Abrir projeto no VS Code** abre a pasta de trabalho completa, com `Projeto.csproj`, a API local e os arquivos em `Scripts`. Cada sessão usa uma pasta em `Documentos/Somnium/VSCode`. A cópia fica separada do arquivo `.somnium` e da árvore original de um projeto em pasta. Se você editar internamente, renomear um arquivo ou desfizer uma importação, a próxima abertura poderá criar outra pasta para preservar o conteúdo anterior.

Use **Scripts → Editor de scripts → Mostrar pasta de scripts** para localizar a sessão ativa e **Desconectar pasta do VS Code** para encerrar o vínculo. Depois de fechar a janela da Somnium, as alterações feitas na antiga pasta ainda podem ser recuperadas com **Importar da IDE**. Remover um arquivo externo preserva a cópia do projeto.

## Edição e salvamento no editor interno

O editor mostra os arquivos do projeto à esquerda. Um asterisco identifica alterações pendentes. É possível abrir vários arquivos e verificar todo o conjunto antes de aplicar. Cada arquivo guarda o próprio histórico enquanto a janela está aberta.

| Ação | Atalho dentro do editor C# |
| --- | --- |
| Compilar o texto atual em memória | Ctrl + Enter |
| Aplicar ao projeto em memória | Ctrl + S |
| Aplicar e salvar o arquivo `.somnium` | Ctrl + Shift + S |
| Sugerir tipos, membros ou eventos da Somnium | Ctrl + Espaço |
| Escolher e inserir uma sugestão | ↑ e ↓, depois Tab ou Enter |
| Localizar ou substituir | Ctrl + F ou Ctrl + H |
| Próxima ocorrência ou anterior | F3 ou Shift + F3 |
| Próximo diagnóstico | F4 |
| Ir para uma linha | Ctrl + G |
| Próximo arquivo | Ctrl + Tab |
| Recuar ou remover recuo do bloco | Tab ou Shift + Tab |
| Comentar ou descomentar linhas | Ctrl + / |
| Desfazer ou refazer | Ctrl + Z ou Ctrl + Y |

A busca ignora diferenças entre maiúsculas e minúsculas. Para testar sugestões, escreva `transform.Rot` ou `Time.de` e pressione Ctrl + Espaço. Em uma linha vazia de uma classe, procure `Update` para inserir o evento completo. As sugestões consultam os nomes da API local e reconhecem declarações simples. Use o compilador para conferir tipos e argumentos.

**Aplicar** aceita código em andamento, inclusive com erros. Ao fechar com alterações pendentes, você pode aplicá-las, descartá-las ou continuar editando. O comando **Salvar projeto** grava todas as alterações do projeto, inclusive as da cena. No editor principal, Ctrl + Z desfaz a última aplicação.

## Campos no Inspetor

São editáveis campos públicos de instância e campos privados marcados com `[SerializeField]`. Os tipos aceitos são `int`, `float`, `double`, `bool`, `string`, `Vector2`, `Vector3`, `Color` e `GameObject`. Referências de objeto apontam para a cena atual. As cores usam `#RRGGBB` ou `#RRGGBBAA`. Um ajuste apenas de RGB preserva o alfa anterior.

`[Header]` agrupa visualmente os campos, `[Tooltip]` fornece ajuda e `[Range]` limita valores numéricos. Campos estáticos, constantes, somente leitura, `[HideInInspector]` e `[System.NonSerialized]` ficam de fora.

Use `[Space(12)]` para deixar 12 pixels antes de um campo. Em textos, `[Multiline(3)]` reserva três linhas na coluna de valores e `[TextArea(2, 5)]` cria uma área que cresce de duas a cinco linhas com quebra automática. **Enter** insere uma linha, **Esc** cancela e sair do campo confirma a edição. O limite de exibição é de 12 linhas. Cada campo de texto aceita até 65.536 unidades UTF-16. Consulte [campos serializados](Campos-serializados.md) para saber como a importação trata campos ocultos, nomes anteriores e precisão de números.

Veja como criar [categorias e dependências de componentes](Componentes-Windows.md).

O compilador obtém os valores iniciais que consegue calcular sem executar os scripts. Uma expressão que depende do jogo pode mostrar um valor provisório no Inspetor. Enquanto o campo não for alterado, o jogo mantém o valor calculado pelo código. Redefinir o campo remove a substituição daquela instância.

## Inspeção durante o jogo

Abra **Janela → Monitor C#** para observar as instâncias da prévia ou iniciar uma sessão de teste separada. Veja [como pausar por condição e copiar ajustes para a cena](Monitor-CSharp-Windows.md).

## Exportar uma cópia independente para outra IDE

1. Escolha **Scripts → Exportar para IDE** e selecione uma pasta. Cada exportação cria uma subpasta nova com `Projeto.csproj`, `Somnium.dll`, `Somnium.json`, a licença e as fontes em `Scripts`.
2. Abra o projeto no Visual Studio ou a pasta no VS Code com suporte a C#. Com o SDK .NET 10 instalado, `dotnet build Projeto.csproj` permite verificar a biblioteca local. Para executar o jogo, use a Somnium. O ambiente de simulação oferece um subconjunto das APIs do SDK.
3. Grave os arquivos `.cs` em UTF-8 diretamente em `Scripts`. Preserve o manifesto `Somnium.json` para a comparação com a versão exportada.
4. Em **Scripts → Importar da IDE**, selecione a pasta exportada ou a subpasta `Scripts`. Confira as versões lado a lado. Arquivos alterados nos dois lugares começam desmarcados. Marcar um conflito escolhe o conteúdo externo para aquele arquivo.
5. Pressione **Compilar e importar**. A Somnium compila uma cópia do projeto inteiro antes de aplicar a seleção. Se a compilação falhar, o projeto permanece intacto. Corrija os arquivos na IDE e tente novamente.

A exportação independente usa sincronização manual. Os vínculos são preservados pelo nome do arquivo. Um nome novo cria outro script. Remover um arquivo externo preserva a cópia na Somnium. A importação ignora binários e instruções do `.csproj`. Guarde o `.somnium` completo, pois a exportação de código não inclui as cenas e os recursos do jogo.

Limites da ferramenta externa incluem 512 arquivos, 250 mil caracteres por arquivo e 32 MiB de fontes no total.

## Verificação para contribuidores

Na raiz do repositório, com o SDK local e a distribuição de desenvolvimento Windows preparados, execute `node tests/windows-scripts.mjs`. O teste usa uma pasta temporária. Ele confere a compilação dos cinco jogos e do modelo, os diagnósticos, os campos por instância, as sugestões, a edição, os conflitos e o build do projeto externo.
