# Configurações do projeto no Windows

No menu de arquivo ou no Inspetor do projeto, escolha **Configurar projeto**. Use **Ctrl + F** para buscar uma categoria. É possível procurar por um termo relacionado, como “gravidade”, “sombras” ou “teclas”.

As alterações ficam numa cópia até você usar **Aplicar** ou **Ctrl + Enter**. A Somnium valida o projeto antes de substituir os dados em edição. Se houver um problema, a janela permanece aberta. Clique no aviso do rodapé para ler a mensagem completa. No editor principal, **Ctrl + Z** desfaz o conjunto de alterações e **Ctrl + S** grava o arquivo `.somnium`.

| Categoria | O que você pode ajustar |
| --- | --- |
| Geral | Nome, autor, versão, objetivo e cena inicial do jogo exportado. O identificador permanece estável. |
| Resolução | Largura, altura e predefinições de tela. A grade mostra a proporção de referência. Inverter eixos alterna paisagem e retrato quando as duas dimensões cabem nos limites. |
| Gráficos | Sombras do projeto e, para cada cena, céu, cor de fundo, luz ambiente, intensidade e névoa. |
| Áudio | Volume geral de 0 a 100%. Os volumes individuais pertencem às fontes de som. |
| Física | Gravidade no eixo Y da cena escolhida. Também é possível copiar o valor para todas as cenas. |
| Entradas | Teclado, mouse e controle para as sete ações da engine e até 64 ações adicionais. |
| Eixos de entrada | Até 256 entradas de teclado, mouse e controle. Ajuste os botões, a gravidade, a sensibilidade, a zona morta e o sentido. [Veja como criar um eixo](Acoes-de-entrada.md). |
| Localização | Idiomas, textos traduzidos, tabela CSV e idioma padrão. |

Em **Gráficos** e **Física**, troque a cena na lista do topo. Isso permite ajustar várias cenas sem sair do painel. A opção **Cena inicial** pertence a **Geral**. Ela decide onde o jogo exportado começa. O editor inicia o teste na cena aberta.

## Configurar entradas

Clique em **Capturar** na linha de uma ação e pressione uma tecla. **Esc** cancela a captura. Para associar botões do mouse ou do controle, abra **Dispositivos**. Também é possível editar os códigos, separados por vírgulas. Por exemplo, `KeyA,ArrowLeft` permite mover para a esquerda com A ou com a seta.

Use **+ Nova ação** para criar um comando com nome próprio. Por exemplo, associe `Esquiva` a `KeyQ,Mouse3,pad:y` e leia `Input.GetButtonDown("Esquiva")` no script. Veja [o guia de ações de entrada](Acoes-de-entrada.md) para configurar, testar e exportar o projeto.

O painel avisa quando duas ações compartilham a mesma tecla. O atalho de pausa e outras teclas do editor e do jogo podem ter prioridade sobre uma ação. O direcional e os botões A, B e X mantêm os vínculos das ações da engine mesmo se o campo for limpo.

## Traduzir um jogo

1. Abra **Localização**, digite `en-US` e clique em **Adicionar idioma**.
2. Clique em **+ Chave** e digite `iniciar`. Preencha as colunas com `Começar` e `Start`. Use **Editar** para abrir um texto com várias linhas. **Vazios** procura células sem tradução.
3. Use o texto `@iniciar` nos elementos de interface do jogo. Para começar um texto com um arroba literal, escreva `@@`.
4. Escolha um idioma e use **Tornar padrão**. A primeira coluna de idioma é usada ao iniciar a prévia e como alternativa para traduções ausentes. As traduções acompanham a coluna quando a ordem muda.
5. Aplique, salve e teste. Durante a partida, **F7** alterna os idiomas.

A tabela aceita até 32 idiomas e 4.096 chaves. Use letras sem acento, números, sublinhados e hífens nas chaves. O limite é de 80 caracteres por chave e 2.048 por tradução.

## Trocar textos com tradutores

**Exportar CSV** grava uma cópia da tabela em edição em um arquivo novo, mesmo antes de clicar em Aplicar. O CSV utiliza UTF-8, colunas separadas por vírgula e uma primeira linha com `key` e os códigos dos idiomas. Importe as colunas como texto na planilha para preservar códigos e pontuação.

```csv
key,pt-BR,en-US
iniciar,Começar,Start
boas_vindas,"Olá, viajante!","Hello, traveler!"
```

**Importar CSV** combina os dados por chave e por código de idioma, independentemente da ordem das colunas. Células vazias e chaves ausentes preservam as traduções existentes. Confira a contagem de textos substituídos antes de confirmar. Para apagar deliberadamente uma tradução, limpe a célula no painel. A importação recusa cabeçalhos, chaves e colunas inconsistentes sem alterar a tabela. O limite do CSV é de 64 MiB.

## Verificação para contribuidores

Com o SDK local e a distribuição de desenvolvimento Windows preparados, execute `node tests/windows-settings.mjs` na raiz. O teste valida os dados dos cinco jogos e do modelo, monta os sete painéis em memória, altera os campos, percorre as traduções e verifica a importação e exportação de CSV.
