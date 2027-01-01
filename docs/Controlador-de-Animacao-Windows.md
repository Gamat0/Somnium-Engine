# Controlador de animação no Windows

O controlador permite desenhar o comportamento de um objeto como estados e transições. Cada estado guarda seu próprio [clipe de animação](Animacao-e-Prefabs-Windows.md). Uma seta define para onde ir e em que circunstâncias.

Selecione um objeto com o jogo parado e abra **Ferramentas → Controlador de animação**. A janela aceita objetos com ou sem clipe individual.

## Exercício de dois estados

1. Em um objeto sem controlador, escolha **Criar Parado e Movimento**. A ferramenta cria dois estados e duas transições. O movimento de exemplo pulsa a escala Y do objeto.
2. Deixe as velocidades X, Y e Z dos parâmetros de teste em zero. Clique em **Reproduzir**. O contorno verde indica o estado em execução.
3. Mude X para 2. O controlador entra em **Movimento** quando o módulo da velocidade ultrapassa 0,1. A volta ocorre abaixo de 0,05. Os dois limites evitam trocas repetidas perto de uma mesma velocidade.
4. Selecione uma seta para ver cada condição, o valor atual e a prioridade. Clique em **Pausar** e em **Passo** para avançar 1/60 de segundo.
5. Volte X para zero. O objeto retorna ao repouso e recupera a escala inicial. Dê dois cliques em um estado para editar suas chaves.
6. Aplique e teste a cena no jogo. No jogo a velocidade vem do corpo físico. Adicione um colisor com movimento em [Física e navegação](Fisica-e-Navegacao-Windows.md) para experimentar o exemplo ou use outra condição.

## Desenhar seu próprio grafo

- **+ Estado** cria um nó. Se o objeto tiver clipe individual, o primeiro estado recebe uma cópia. Os demais começam vazios. No painel do estado, **Copiar** traz as chaves de um clipe disponível, de outro estado ou de um bloco da direção de cena.
- A entrada verde aponta para o estado inicial. Selecione o nó e clique em **Inicial** para alterar esse ponto. O estado de entrada tem uma faixa laranja. **Testar estado** inicia a prévia no nó selecionado sem trocar a entrada do jogo.
- Arraste a porta à direita de um nó até o destino. Também é possível selecionar a origem, clicar em **+ Transição** e depois no destino. **+ Global** cria uma transição a partir de **Qualquer estado**. Uma ligação global ignora o próprio destino quando ele já está ativo.
- Em **Tempo mínimo**, indique quanto tempo precisa passar antes da troca. **Após 1 ciclo** usa a duração atual do clipe, incluindo a volta se essa opção estiver marcada. O valor fica em segundos. Recalcule-o se mudar a duração do clipe. **Retornar ao inicial após um ciclo** cria a seta de volta.
- **Mistura** interpola os canais do clipe de destino a partir da pose de saída. A saída fica congelada e o clipe de entrada avança. A interpolação é suave e segue o arco curto das rotações. Para trocar imediatamente, use duração zero. Novas transições aguardam o fim da mistura.
- **Organizar** distribui os nós a partir da entrada. A roda aproxima ou afasta, o botão central desloca a grade e **F** enquadra o grafo. Arraste os nós para ajustar suas posições. Segure **Shift** para ignorar o encaixe. **Esc** cancela um arraste ou conexão em andamento.
- A tecla **Insert** adiciona um nó. **T** inicia uma transição. **Ctrl + D** duplica a seleção. **Delete** exclui uma seta ou um estado junto com as setas ligadas a ele. **Ctrl + Z** e **Ctrl + Y** percorrem o histórico da janela.

## Condições e prioridade

Todas as condições de uma transição precisam valer no mesmo passo. Para aceitar alternativas, crie duas transições para o mesmo destino. O menor número tem prioridade, inclusive nas ligações globais. Mude a ordem pelos botões de prioridade. A simulação permite no máximo uma troca por passo. Uma transição sem condições e sem tempo mínimo será elegível no próximo passo.

| Parâmetro | Valor no jogo |
| --- | --- |
| Velocidade | Módulo do vetor de velocidade do corpo, ou zero quando não há colisor |
| Velocidades X, Y e Z | Componentes com sinal da velocidade do corpo |
| No chão | 1 quando o núcleo detectou apoio e 0 nos demais casos |
| Tempo no estado | Segundos desde a entrada no nó atual |
| Ciclos | Tempo no estado dividido pela duração de uma passagem completa, incluindo a volta se habilitada |
| Pontos e vida | Valores atuais da partida |
| Variável | Valor numérico da variável informada, ou zero quando ausente |

Use **Variável** para integrar [Regras](Regras-Windows.md) ao movimento. Por exemplo, uma regra pode definir `porta=1` ao interagir. A transição para o estado de abertura deve comparar a variável `porta` com 1. A caixa de nome sugere variáveis definidas pelas regras da cena. Os nomes distinguem maiúsculas de minúsculas. As comparações numéricas usam tolerância absoluta de 0,0000001. A ação **Iniciar animação** reinicia o controlador ativo pelo estado inicial.

## Prévia, compatibilidade e limites

Os parâmetros de teste, a câmera de prévia e o estado de execução pertencem apenas à janela. A prévia usa o núcleo C++ de animação e Direct3D 12. Ela não executa scripts, regras ou a física do projeto. Use **Reiniciar** para voltar à entrada com os parâmetros de teste atuais. O jogo executa as transições na simulação compartilhada dos alvos Web e Windows.

**Aplicar** ou **Ctrl + S** na janela grava o controlador no documento aberto em uma operação do histórico. **Cancelar** descarta a edição. Salve o projeto com **Ctrl + S** na janela principal.

O campo opcional `stateMachine` preserva o `animator` individual. Desmarcar **Ativo** ou remover o controlador volta a usar o clipe individual. Uma faixa ativa com chaves em [Direção de cena](Direcao-de-Cena-Windows.md) tem prioridade e suspende o controlador. Desativar ou remover a faixa restaura o controlador anteriormente ativo, salvo se você o tiver desativado. O comportamento de projetos sem controlador permanece igual.

Cada objeto aceita até 64 estados, 256 transições e 8 condições por ligação. A espera máxima é de 3.600 segundos e a mistura pode durar até 60 segundos. Os clipes conservam as opções de repetição e ida e volta. A entrada no estado sempre inicia o clipe, independentemente da opção de início automático do clipe individual. Um estado sem repetição mantém a pose final enquanto aguarda uma transição. Propriedades sem chaves conservam o valor anterior. O controlador opera uma camada de estados por objeto. Não oferece máscaras esqueléticas, árvores de mistura ou camadas simultâneas.

## Testar

Após compilar a Somnium no Windows, execute `node tests/state-machine.mjs --x64` para verificar as transições em C++ WebAssembly e C++ x64. Em uma máquina sem o módulo Windows, `node tests/state-machine.mjs` cobre WebAssembly.

Use `node tests/windows-authoring.mjs --states-only` para testar gravação, leitura, validação, mistura, retorno, prioridade da direção, reinício por regra e 191 passos de partida comparados à prévia C#. O teste também exercita a janela em uma instância isolada e grava duas capturas Direct3D 12 em WARP em uma pasta temporária dentro de `build`.
