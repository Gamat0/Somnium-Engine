# Campos C# no Editor Windows

No Inspetor de uma cena ou em **Prefab → Ações → Campos**, clique no valor para editar. Enter ou a saída do campo confirma a edição. Em `Multiline` e `TextArea`, Enter insere uma linha e sair do campo aplica o texto. Esc cancela. Apenas abrir e sair preserva o valor original, inclusive quando o script fornece o valor inicial e o componente não tem uma substituição.

| Campo | Comportamento |
| --- | --- |
| `int` | Inteiros de −2.147.483.648 a 2.147.483.647. O editor não converte o valor para `float`. |
| `float` | Precisão simples de C#, incluindo valores finitos muito pequenos ou acima de um milhão. |
| `double` | Precisão dupla. Por exemplo, 1234567,123456789 e 0,1234567890123 podem ser editados e reabertos. |
| `string` | Até 65.536 unidades UTF-16. Um emoji como 🧩 ocupa duas. Durante a edição, CRLF do Windows corresponde a uma quebra LF no projeto. |

Os números aceitam ponto ou vírgula decimal e notação científica, sem separador de milhares. `[Range]` e `[Min]` continuam válidos. Se a entrada for incompatível, não finita, pequena demais para ser representada ou fora do intervalo declarado, o editor avisa e mantém o último valor gravado. No Inspetor, use o botão de restaurar para remover uma substituição e voltar ao valor inicial do script.

O desenho de um texto longo mostra somente uma prévia. A caixa de edição recebe o conteúdo completo. Textos com o caractere nulo U+0000 ficam protegidos contra edição porque a caixa nativa do Windows não consegue representá-los por inteiro.

## Verificação

A rotina nativa `VerifyScriptLayout` chama `VerifyScriptPrecision`. Ela usa um componente C# compilado, edita os controles, salva um projeto temporário, reabre o projeto e testa os campos de uma cópia de prefab. Veja também como o importador trata os [campos serializados](Campos-serializados.md). A validação do esquema e a execução no Player têm verificações próprias.
