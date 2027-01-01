# Edite os scripts no Visual Studio ou VS Code

No Windows, **Scripts → Abrir projeto no VS Code** abre a sessão de edição do jogo. Ao exportar um projeto C# para editar em outro computador, leve a pasta inteira. A extensão **Somnium • Scripts C#** usa a `Somnium.dll` dessa pasta para conhecer os tipos e as assinaturas disponíveis naquela versão da engine.

O projeto C# contém os scripts e a referência à engine. Cenas, objetos, materiais e valores configurados no Inspetor permanecem no projeto `.somnium`. Guarde também uma cópia desse arquivo.

## Assistência no VS Code

1. Em uma distribuição Windows que inclui a extensão, escolha **Scripts → Editor de scripts → Instalar assistência C# no VS Code**. Também é possível abrir **Extensões** no VS Code com **Ctrl+Shift+X**, usar o menu de reticências e escolher **Instalar do VSIX...**. Selecione o arquivo `Somnium-CSharp.vsix` em `VSCode` ou o pacote avulso `somnium-csharp-1.0.0.vsix`.
2. Abra um script pela Somnium ou extraia o projeto de código e abra a pasta que contém `Projeto.csproj`, `Somnium.json`, `Somnium.dll` e `Scripts`. A extensão também reconhece um arquivo `.cs` aberto diretamente nessa pasta `Scripts`.
3. Em `Scripts/Motor.cs`, digite `somcomponente`, pressione **Ctrl+Espaço** e aceite a sugestão. O modelo cria a classe `Motor`. Use **Tab** para navegar entre os campos. Dentro da classe, digite `FixedUpdate` para criar o método de física.
4. Dentro do método, escreva `var corpo = GetComponent<Rigidbody2D>();` e, na linha seguinte, `corpo.`. Procure `AddTorque` ou `simulated`. Para executar esse exemplo, anexe um corpo dinâmico 2D ao objeto. Salve o script com **Ctrl+S** e volte à Somnium.

| Atalho ou comando | O que faz |
| --- | --- |
| **Ctrl+Espaço** | Sugere membros do tipo atual, classes do jogo e modelos adequados ao cursor |
| **Ctrl+Shift+Espaço** | Mostra sobrecargas e destaca o parâmetro atual de uma chamada |
| **F12** | Abre a declaração no script ou uma referência somente para leitura da API |
| **Ctrl+Shift+M** | Mostra erros e avisos com a origem Somnium, inclusive antes de salvar |
| **Ctrl+.** | Propõe uma importação ausente ou uma correção de grafia quando há um único membro próximo |
| **Somnium** na barra de status | Pesquisa tipos públicos da biblioteca local |
| **Somnium: Verificar scripts C#** | Lê os arquivos da pasta e mantém as alterações feitas nas abas abertas |
| **Somnium: Recarregar assistência C#** | Reinicia a análise após trocar a referência da engine |

Para iniciar com a sintaxe de compatibilidade da Unity, digite `somunity` em um arquivo vazio. Nos dois formatos, experimente `somcampo`, `somcorpo2d`, `somcorpo3d` ou `OnTriggerEnter2D` no corpo da classe. Use `somtecla` e `somlog` em um método. Os modelos de eventos evitam repetir métodos que o script já declara.

O serviço usa Roslyn localmente em WebAssembly. A assistência funciona sem instalar o SDK .NET e sem executar scripts, tarefas ou geradores do projeto. Ela analisa os originais em `Scripts`, inclusive os arquivos com `using UnityEngine;` que usam o subconjunto da Somnium. A compilação final e a execução do jogo continuam no editor da engine.

Se outro provedor C# apresentar sugestões ou avisos repetidos, ajuste as opções `somnium.suggestions`, `somnium.signatures` e `somnium.diagnostics` nas configurações da pasta. Se o indicador Somnium não aparecer, confira se o modo de linguagem do arquivo é **C#**, se os três arquivos da raiz estão presentes e se o script está diretamente em `Scripts`.

## Abra uma cópia exportada

1. Na Somnium, abra o projeto e a aba **C#**. Clique em **Exportar projeto C#**.
2. Extraia o ZIP inteiro em uma pasta. Mantenha `Somnium.dll` e `Projeto.csproj` no mesmo diretório.
3. Abra `Projeto.csproj` no Visual Studio com o SDK .NET 10 ou abra a pasta inteira no VS Code com a extensão Somnium.
4. Edite os arquivos em `Scripts`. Para conferir as sugestões da IDE, abra um componente e digite `transform.` dentro de um método.
5. Se também quiser compilar a biblioteca fora do editor, use o SDK .NET 10 e execute o comando abaixo na pasta extraída.

```powershell
dotnet build Projeto.csproj
```

O projeto usa C# 14, gera uma biblioteca chamada `Somnium.Game.dll` e referencia a API local. Para executar o jogo, atualize os scripts na Somnium e use **F5**. Compilar no computador ajuda a encontrar erros de código. O editor também verifica se os tipos necessários estão disponíveis no ambiente do jogo.

## Traga as alterações de volta

Salve o código em UTF-8. Compacte a **pasta Scripts** em um ZIP, mantendo o nome da pasta dentro do arquivo. No PowerShell, use um nome novo para cada revisão.

```powershell
Compress-Archive -LiteralPath .\Scripts -DestinationPath .\Revisao-01.zip
```

Na aba **C#**, clique em **Atualizar scripts**, escolha o ZIP e confira os arquivos novos e modificados antes de confirmar. Compile e teste. Para anexar uma nova classe, selecione um objeto e abra **Adicionar componente** no Inspetor.

| Mudança na IDE | Efeito ao atualizar |
| --- | --- |
| Alterou o código de `Porta.cs` | A Somnium mantém o ID do arquivo e as referências dos objetos |
| Criou `Painel.cs` | Um novo arquivo aparece em Projeto → Scripts |
| Omitiu ou apagou `Chave.cs` | A cópia no projeto permanece |
| Renomeou `Luz.cs` para `Lampada.cs` | A atualização cria o novo arquivo e mantém o anterior |
| Alterou apenas maiúsculas e minúsculas do nome | O editor conserva a grafia e o ID anteriores |

Ao renomear um arquivo, evite manter a mesma classe em duas fontes. Se for trocar a classe de um componente, confira os vínculos e campos da cena antes de excluir a versão antiga. Ao renomear um campo, o valor salvo no Inspetor pode precisar de nova associação.

## Experimente com a Estação Boreal

Exporte o exemplo **Estação Boreal**. Em `Scripts/BorealAntenna.cs`, procure `degreesPerSecond` e troque o padrão `16f` por `32f`. Compile o projeto na IDE, compacte `Scripts` e atualize o exemplo. A prévia deve mostrar apenas `BorealAntenna.cs` se nenhum outro arquivo mudou.

Selecione **TX · Transmissor** e confira o novo valor. Se a velocidade já tiver sido definida no Inspetor, essa escolha da instância continua valendo. Ajuste o campo diretamente para observar a nova velocidade. Os vínculos da antena e dos relés permanecem no projeto.

## Conteúdo e limites do ZIP

| Caminho | Uso |
| --- | --- |
| `Projeto.csproj` | Projeto de biblioteca .NET 10 com referência local e inclusão de `Scripts/*.cs` |
| `Somnium.dll` | Tipos e métodos da engine disponíveis no IntelliSense |
| `Scripts/` | Fontes editáveis do jogo |
| `Somnium.json` | Versão da engine, versão e ID do projeto, nomes e IDs dos scripts na exportação |
| `LEIA-ME.txt` e `LICENCA-Somnium.txt` | Instruções e licença da biblioteca |
| `.gitignore` | Regras para deixar arquivos de compilação e configurações locais fora do controle de versão |

A atualização lê o texto de arquivos `.cs` diretamente em `Scripts`. Também aceita uma pasta externa, como `Minha revisão/Scripts/Porta.cs`. Use uma única pasta `Scripts`. As pastas `bin` e `obj` podem estar no ZIP. O importador ignora os binários, o arquivo de projeto e os metadados. Ele não grava a árvore de diretórios no computador nem executa o conteúdo do ZIP.

Use um ZIP comum, sem senha, com Deflate ou sem compressão. O limite é de 64 MiB para o pacote, 4.096 entradas e 32 MiB de fontes descompactadas. O jogo comporta 512 arquivos C# com até 250 mil caracteres cada. Escolha nomes com até 80 letras, números ou sublinhados antes de `.cs`. Comece por uma letra ou sublinhado. Evite nomes reservados pelo Windows, como `CON` e `NUL`.

A Somnium recusa arquivos repetidos, caminhos inválidos, código fora de UTF-8 e pacotes corrompidos. Se o pacote estiver grande, compacte somente a pasta `Scripts`.

## Linha de comando

Na pasta de desenvolvimento da Somnium, com as ferramentas já compiladas, exporte o código e aplique a revisão a uma nova cópia do jogo.

```powershell
npm.cmd run somnium -- scripts jogo.somnium Fontes.zip
npm.cmd run somnium -- atualizar jogo.somnium Revisao-01.zip JogoNovo.somnium
```

Mantenha o projeto original e o resultado em caminhos diferentes. Ao atualizar a própria engine, exporte o projeto C# de novo para obter a referência correspondente à nova versão.
