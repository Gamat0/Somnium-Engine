# Monitor C# no Windows

Abra **Janela → Monitor C#** ou **Ferramentas → Scripts C# → Monitor C#**. O comando também está na busca rápida. Durante o jogo, a barra superior mostra o botão **C#** quando há espaço.

| Ao abrir | O que acontece |
| --- | --- |
| Durante a edição | A Somnium compila o projeto e inicia a cena em uma sessão isolada, sem áudio e sem ler ou gravar progresso em disco. **Reiniciar** volta ao início da cena. |
| Durante o jogo | A prévia pausa no estado atual. As mudanças experimentais acompanham essa partida. **Retomar a prévia ao fechar** decide se o jogo continua ao sair. Uma condição atingida desmarca essa opção para permitir a inspeção do quadro. |

Nos dois modos, os passos do monitor usam entrada neutra. Para testar comandos do jogador, feche o monitor e controle a prévia pela janela de jogo. O arquivo do projeto só muda quando você salva a edição.

## Experimente uma pausa no quadro 5

1. Selecione um objeto ativo da cena e crie `Medidor.cs` conforme o [guia de scripts](Scripts-Windows.md). Aplique o código abaixo.
2. Antes de jogar, abra o monitor. Selecione a instância de `Medidor` no painel esquerdo e o campo `passos` na tabela.
3. Em **Pausa condicional**, escolha `>=`, digite `5` e pressione **Definir condição**.
4. Clique em **+ 60 passos**. A execução para no quadro 5. Confira `passos` igual a 5 e `distancia` igual a 10.
5. Escolha `velocidade`, digite `3,5` e pressione **Aplicar na sessão**. Avance com **Passo**. A distância passa a 13,5, e a cena de edição mantém a velocidade original.

```csharp
using Somnium;

public class Medidor : SomniumBehaviour
{
    [SerializeField, Range(1, 10), Tooltip("Unidades por passo")]
    private float velocidade = 2;
    private int passos;
    public float distancia;

    void Update()
    {
        passos++;
        distancia += velocidade;
    }
}
```

## Navegação e campos

- Use **Ctrl+F** para filtrar por objeto, classe ou identificador. Se duas instâncias da mesma classe estiverem no mesmo objeto, confira o identificador curto ao lado da classe. A dica mostra os identificadores completos.
- Dê dois cliques na instância para abrir o arquivo C#. Na tabela, o duplo clique procura o nome do campo no código. Se houver erro de compilação, **Abrir diagnóstico .cs** leva à linha e à coluna indicadas. Abrir o editor de código durante a prévia exige confirmar a parada do jogo.
- **F5** executa ou pausa. **F10** avança um passo lógico de 1/60 de segundo. O gráfico numérico exibe até 96 amostras do campo selecionado. Durante a execução contínua, a tabela e o gráfico são atualizados a cada seis passos.
- As condições comparam o campo ao fim de **cada passo**, mesmo quando o gráfico é atualizado com menor frequência. Use **Mudou** para comparar com o valor no momento da definição. Todos os tipos compatíveis aceitam igualdade e diferença. Números aceitam também `>`, `>=`, `<` e `<=`. A igualdade é exata. Para um limite com ponto flutuante, prefira `>=` ou `<=`.
- A condição vale para a instância escolhida mesmo se você selecionar outra linha. Ela se encerra ao ser atingida, ao reiniciar a sessão ou quando a instância sai da cena. É possível removê-la manualmente.

Os campos do Inspetor ficam editáveis em pausa. A validação respeita `[Range]`. Para vetores, separe os componentes com ponto e vírgula, como `1; 2,5; -3`. Cores aceitam quatro canais ou `#RRGGBBAA`. Para uma referência `GameObject`, use a lista de objetos da cena. **Reverter** descarta o texto ainda pendente na caixa de edição.

O monitor também lê campos privados, ocultos ou somente leitura de tipos compatíveis, incluindo enumerações, inteiros de 64 bits, `decimal`, `Vector4`, `Quaternion` e `Color32`. Ele ignora propriedades, constantes, campos estáticos, coleções e tipos de usuário sem representação simples. Objetos inativos desde o carregamento podem ainda não ter uma instância. Textos acima de 4.096 caracteres aparecem truncados. Dados incompletos e números não finitos ficam disponíveis apenas para consulta.

## Leve um ajuste para a cena

Marque as caixas dos campos na tabela, ou use **Marcar editáveis** para selecionar os campos copiáveis da instância. A cópia usa os valores do quadro atual. Clique em **Copiar para a cena** ou em **Parar e copiar** durante a prévia. Confira o objeto e os valores antes de confirmar.

O editor valida uma cópia do projeto antes de alterar a cena e registra o lote em uma única operação. Use **Ctrl+Z** para desfazer tudo. Salve o projeto para gravar as alterações. É possível manter a nova velocidade do exemplo sem copiar a distância percorrida.

Somente componentes que existem na cena original podem receber valores. Referências a objetos criados durante o jogo, textos acima de 2.048 caracteres, valores nulos de texto e números fora dos limites do projeto ficam de fora ou impedem a validação do lote. Nesse caso, ajuste a seleção e tente novamente.

## Verificação local

Com o SDK local, a distribuição Windows e o runtime C# compilados, execute `node tests/windows-monitor.mjs --examples` na raiz da Somnium. O teste usa o processo de simulação local e janelas fora da tela. Ele compila e executa o trecho deste guia, verifica os controles do painel, a edição por instância, os campos somente leitura, a pausa no quadro exato, as referências, a validação da cópia, os diagnósticos e o uso da mesma sessão da prévia. A opção `--examples` também abre e inspeciona os jogos de exemplo.
