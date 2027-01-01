# Somnium • Scripts C#

Abra pela Somnium um script do seu jogo ou abra no VS Code a pasta que contém `Somnium.json`, `Somnium.dll`, `Projeto.csproj` e `Scripts`. Se recebeu um ZIP, extraia o conteúdo antes de abrir a pasta.

A extensão lê a API daquele projeto e analisa os arquivos C# com Roslyn em WebAssembly. Funciona localmente no VS Code para computador, sem exigir um SDK .NET instalado. A análise não executa o jogo, os scripts, os geradores ou as tarefas do projeto.

## Experimente

- Em um arquivo novo dentro de `Scripts`, digite `somcomponente` e pressione **Ctrl+Espaço**. Se preferir o adaptador da Unity, use `somunity`.
- Dentro da classe, experimente `FixedUpdate`, `OnTriggerEnter2D`, `somcampo`, `somcorpo2d` e `somcorpo3d`. Dentro de um método, use `somtecla` ou `somlog`.
- Depois de `transform.`, consulte os membros disponíveis. Passe o mouse sobre um nome para ver sua assinatura. Use **Ctrl+Shift+Espaço** dentro dos parênteses para consultar os parâmetros.
- Pressione **F12** para ir à declaração de um componente ou consultar a referência da API. A referência é somente para leitura.
- Use **Ctrl+.** sobre um erro para conferir uma sugestão de importação ou uma correção de grafia de um membro.
- Clique em **Somnium** na barra de status ou abra **Somnium: Consultar API do projeto** na paleta de comandos.
- Confira **Problemas** com **Ctrl+Shift+M**. O comando **Somnium: Verificar scripts C#** lê novamente a pasta, preservando as edições ainda abertas.

## Compatibilidade

A extensão funciona com projetos de scripts da Somnium, incluindo originais com `using UnityEngine;` e `MonoBehaviour` dentro do subconjunto compatível. A compilação e a execução final continuam na Somnium. A análise considera os arquivos diretamente em `Scripts`. Os arquivos de saída em `Gerados` ficam fora da análise.

As opções `somnium.suggestions`, `somnium.signatures` e `somnium.diagnostics` permitem ajustar a integração com outros provedores de C#. Se a API do projeto mudar, use **Somnium: Recarregar assistência C#**. Não é necessário editar o arquivo de projeto nem executar comandos de compilação para receber sugestões.
