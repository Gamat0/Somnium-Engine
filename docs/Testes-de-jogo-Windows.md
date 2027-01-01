# Testes de jogo no Windows

O painel **Ferramentas → Testes de jogo** registra uma sequência de entradas dentro da Somnium e reproduz a partida desde a cena inicial escolhida. O arquivo de testes fica separado do projeto. Cada execução usa uma sessão nova do simulador, com áudio desligado e sem ler nem gravar o progresso do jogador.

## Gravar e repetir

1. Escolha um nome, a cena inicial e o idioma. Use **Novo cenário** para manter outras partidas na lista.
2. Clique em **Gravar**. A janela de jogo usa Direct3D 12. Jogue normalmente. Em primeira pessoa, arraste com o botão direito para olhar.
3. Use **Esc** para pausar e **Continuar** para retomar. Use **F8** ou **Concluir** para encerrar a gravação. Vitória, derrota e o limite de tempo também encerram a gravação. **Descartar** mantém o roteiro anterior.
4. Clique em **Reproduzir** ou pressione **F5**. Confira as diferenças na coluna da direita. Uma execução que reproduz uma derrota esperada pode ser aprovada.
5. Use **Salvar como** ou **Ctrl+S** para conservar a lista em um arquivo local `.somniumtest`. Use **Abrir** ou **Ctrl+O** para carregar os cenários novamente.

A captura só ocorre na área da partida que você iniciou com **Gravar**, enquanto ela tem o foco. Trocar de janela pausa a gravação e limpa os botões pressionados. São armazenados os códigos e vetores de `GameInput` usados pelo jogo. O painel não controla outros aplicativos nem registra a área de trabalho. Durante a reprodução a entrada gravada vai diretamente para a simulação.

## Editar o roteiro

Cada linha equivale a um envio de entradas ao simulador. O relógio à esquerda mostra minutos, segundos e passos dentro do segundo. Há 60 passos por segundo. Um envio pode reunir de 1 a 8 passos. Entradas idênticas consecutivas ficam agrupadas por quantidade de repetições. A reprodução conserva essas divisões.

Clique duas vezes em uma linha ou use **Editar** para ajustar seus valores. **+ Entrada** insere depois da seleção. Use as setas para alterar a ordem. Na lista, **Insert** adiciona, **Enter** edita, **Ctrl+D** duplica e **Delete** remove.

| Campo | Uso |
| --- | --- |
| Mantidas | Códigos ativos durante o envio, como `KeyW`, `ShiftLeft`, `Mouse0` e `pad:jump` |
| Toques | Pressões novas, como `Space` ou `KeyE`. Um toque ainda pode existir depois de soltar a tecla |
| Cliques | IDs de objetos ou botões da cena na ordem dos cliques. `$aim` consulta a mira atual |
| Ponteiro | Coordenadas normalizadas de −1 a 1, com Y positivo para cima |
| Visão | Deslocamento em pixels acumulado ao arrastar com o botão direito |
| Analógicos E e D | Pares de valores do controle entre −1 e 1 |

Para testar uma [ação adicional](Acoes-de-entrada.md), grave ou digite seus códigos físicos. Por exemplo, para `Esquiva` associada a `KeyQ,Mouse3,pad:y`, use `KeyQ` em **Mantidas** e **Toques** no primeiro passo. Remova o código das duas colunas na linha seguinte para simular a soltura. O jogo consulta o mapa de ações do projeto durante a reprodução.

Uma repetição reaplica **todos** os campos da linha. Para andar por um segundo com uma única pressão inicial, crie uma linha de um passo com `KeyW` em **Mantidas** e **Toques**. Em seguida, insira outra linha de um passo com `KeyW` somente em **Mantidas** e 59 repetições.

Um objeto criado durante a partida pode receber outro identificador a cada execução. Para cliques nesses objetos, a gravação usa a posição na lista da cena e uma assinatura do nome e da etiqueta. O teste interrompe a reprodução se o alvo gerado divergir.

## Avaliar os resultados

Uma gravação concluída sem erros define a referência inicial. Para um roteiro criado à mão, abra **Critérios** e preencha os campos relevantes. Também é possível reproduzir uma vez e usar **Usar resultado como referência**. A troca explícita de referência só produz uma comparação na execução seguinte.

A referência completa registra estado, cena final, texto de resultado, pontuação, vida, quadro, quantidade de objetos e uma assinatura das poses, aparência e textos. A cada segundo, no fim do envio que alcança esse instante, o teste amostra a cena, o estado, o quadro, a vida, os pontos e a posição do jogador ou câmera. O painel indica a primeira amostra divergente. A comparação numérica de amostras tolera 0,0001. A assinatura da cena arredonda os componentes numéricos a quatro casas. Os critérios manuais substituem a referência completa e ignoram campos vazios.

**Verificar todos** ou **F6** executa os cenários em sequência sem abrir a prévia. Clique em **Interromper** ou pressione **Esc** para cancelar. **Relatório** salva um JSON local com resultados, diferenças, erros e tempos de execução. O tempo inclui o preparo da sessão. O relatório contém os dados de verificação e dispensa as entradas brutas e o código-fonte.

Os testes comparam o comportamento simulado. O painel não compara imagens, desempenho nem áudio. Scripts que usam aleatoriedade, relógio externo ou dados variáveis podem produzir divergências. Use entradas e condições iniciais reproduzíveis.

## Projeto alterado

O arquivo registra o ID e uma assinatura do projeto. O instante da última edição fica fora dessa assinatura. Uma lista de outro projeto é recusada. Quando o mesmo projeto muda, revise o roteiro, a cena e o idioma antes de escolher **Revalidar**. A opção vincula o cenário à nova revisão e mantém os critérios anteriores. Os destinos de clique são conferidos durante a execução. Abrir um arquivo de testes não executa a partida.

O formato `somnium-playtests` versão 1 aceita até 64 cenários, dez minutos por cenário, trinta minutos somados e 32 MiB por arquivo. Uma gravação iniciada sobre um cenário existente requer confirmação. O arquivo de resultados tem formato `somnium-playtest-report` versão 1.

## Verificação da implementação

Com o SDK local, o pacote Windows de desenvolvimento e a API gerenciada compilados, execute `node tests/windows-playtests.mjs` na raiz da Somnium. A suíte usa entradas de jogo em memória. Verifica as seis rotas de exemplo, a comparação de divergências, o cancelamento, a validação do arquivo e a renderização em uma superfície fora da tela com Direct3D 12 WARP.
