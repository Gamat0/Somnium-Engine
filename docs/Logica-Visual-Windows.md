# Lógica visual com blocos

Pare o jogo, selecione um objeto e abra **Ferramentas → Lógica visual**. A janela do Windows permite montar o comportamento do objeto sem escrever scripts. As partidas no Windows e na Web interpretam o mesmo grafo salvo no arquivo `.somnium`. O editor de grafos é exclusivo do Windows nesta versão.

Também é possível criar o grafo com **Adicionar componente → Comportamento → Lógica visual**. No Inspetor, a seção **Lógica visual** permite ativar ou desativar o fluxo e abrir seus blocos com **Editar fluxo**.

## Primeiro exemplo em três cliques

1. Selecione uma malha sem grafo. Clique em **Criar exemplo de três cliques** no painel direito.
2. Escolha a variável `cliques` na área de teste. Mantenha **Inicial** em zero.
3. Use **Disparar** duas vezes. O caminho verde passa pela saída **Não** e a mensagem mostra a contagem.
4. Clique em **Disparar** pela terceira vez. A saída **Sim** muda a cor da malha para verde. Em objetos sem malha, o exemplo exibe uma mensagem de sucesso.
5. Clique em **Reiniciar**. Altere o valor inicial de `cliques` para 2. O primeiro disparo já deve chegar à saída **Sim**.
6. Use **Aplicar** para incorporar o grafo ao objeto. Salve o projeto e execute a cena para conferir a interação com o mouse. O clique precisa atingir um alvo visível que aceite cliques no jogo.

A variável é compartilhada pela partida. Para contadores independentes, escolha um nome diferente em cada grafo e atualize a comparação e a mensagem correspondentes.

## Criar e conectar

Selecione um bloco e use os botões da barra para inserir o próximo passo. Arraste a porta da direita até o bloco de destino. Solte numa área vazia para criar um novo passo. Também é possível escolher o destino no painel **Próximos blocos**. Uma saída vazia encerra o caminho.

| Bloco | Comportamento |
| --- | --- |
| **Evento** | Inicia um fluxo ao iniciar, clicar, interagir, pressionar uma entrada, entrar ou sair de contato, alcançar uma pontuação ou completar um intervalo. |
| **Ação** | Executa uma das 18 [ações de regras](Regras-Windows.md#ações), incluindo somar pontos, mover, mudar a cor, instanciar um prefab ou abrir uma cena. |
| **Se** | Compara dois valores por igualdade, diferença, maior, menor, maior ou igual, menor ou igual. O resultado escolhe **Sim** ou **Não**. |
| **Variável** | Define, soma, subtrai, multiplica, divide ou mantém o menor ou maior entre o valor atual e o de entrada. |
| **Espera** | Retoma o fluxo no primeiro passo ativo após o intervalo, de 0,01 a 3.600 segundos. Outras entradas continuam funcionando durante a espera. |

Cada valor de entrada pode vir de um número, uma variável, pontos, vida, tempo da cena, posição local por eixo, velocidade total ou por eixo e contato com o chão. O apoio no chão vale 1 e a ausência de apoio vale 0. Variáveis novas começam em zero. Use nomes com até 80 letras sem acento, algarismos, ponto, traço ou sublinhado. Os nomes `score`, `health` e `time` são reservados. Mensagens e ações numéricas aceitam referências como `{moedas}`.

No evento de tecla, use **Entrada** para escolher um comando do projeto, inclusive uma ação personalizada. Para registrar uma tecla diretamente, selecione **Tecla específica** e use **Capturar tecla**.

A partida compartilha as variáveis com as regras e com o [controlador de animação](Controlador-de-Animacao-Windows.md). Elas persistem ao mudar de cena e são zeradas ao reiniciar a partida. Ações de vitória, derrota, troca de cena, reinício ou desativação e remoção do próprio objeto interrompem o caminho.

## Edição e ordem de execução

- As regras individuais do objeto recebem o evento antes dos blocos. Dois blocos do mesmo evento seguem a ordem da lista. Use **Antes** e **Depois** no painel do evento para alterá-la.
- **Uma vez por instância** limita o disparo daquela entrada. O início sempre ocorre uma vez. O evento de pontuação continua disparando a cada passo em que a condição é verdadeira se a opção estiver desmarcada.
- **Ativa** liga ou desliga o grafo na partida. As regras individuais seguem independentes. Clique na grade vazia para acessar **Remover grafo deste objeto**.
- Use o botão direito sobre uma linha para mudar ou desligar seu destino. Arraste os blocos para editar a disposição. **Organizar** distribui os blocos pela ordem de execução.
- O botão central arrasta a grade. A roda muda o zoom. **F** enquadra o conjunto. Com a grade em foco, **Ctrl + D** duplica sem as ligações e **Delete** apaga o bloco selecionado.
- **Ctrl + Z** e **Ctrl + Y** percorrem até 80 edições locais. **Aplicar** ou **Ctrl + S** reúne as mudanças numa única operação do histórico principal. **Cancelar** descarta as mudanças.

## Testar antes de jogar

Escolha o evento em **Teste** e informe os valores iniciais de pontos ou variáveis. **Disparar** executa a entrada manualmente, mesmo com o grafo desativado. A cópia substitui o gatilho escolhido por um clique de teste. Essa etapa serve para conferir as ações e as condições internas. Verifique os filtros de contato, as teclas, os temporizadores e a interação entre objetos na partida.

A prévia executa a simulação numa cópia da cena, sem carregar scripts, extensões de comportamento, regras de autoria, progresso salvo nem grafos dos demais objetos. O som permanece silenciado. O objeto de origem e seus pais devem estar ativos. A física e as animações continuam funcionando. A vista **Objeto** acompanha a origem. A vista **Jogo** ajuda a observar deslocamentos e efeitos em outros objetos.

Confira os blocos percorridos e o valor **Atual**. Use **+ Quadro**, **+ 1 s** ou **+ 5 s** para avançar esperas e animações. Na grade, **Espaço** dispara, **→** avança um passo e **Home** reinicia a prévia. Editar o grafo também encerra a cópia de teste.

## Diagnóstico e limites

Clique na lista de diagnósticos para localizar um bloco. Erros impedem aplicar e testar. Os avisos incluem ações sem receptor, blocos não alcançáveis e componentes ausentes. Prefabs remapeiam os destinos internos. Se uma referência externa perder o vínculo, a ação fica desligada até escolher um destino. Isso evita que uma ação de destruição passe a remover o próprio emissor.

O campo opcional `logic` de cada objeto usa a versão 1. As conexões são locais ao grafo e não podem formar ciclos. Para repetir, use um evento de intervalo. A execução limita cada grafo a 128 blocos e 24 eventos. Por passo são permitidas até 256 visitas por objeto e 8.192 no conjunto da cena. Há até 32 esperas por objeto e 1.024 simultâneas na cena. Exceder um limite interrompe o caminho excedente e gera aviso. Divisão por zero e resultados de operações de variável acima de um bilhão em módulo preservam o valor anterior.

## Verificação

Após a compilação nativa, execute `node tests/logic.mjs --x64` para validar os caminhos em WebAssembly e x64. O comando `node tests/windows-authoring.mjs --logic-only` exercita a janela, o histórico, o salvamento e a reabertura, o isolamento da prévia, o remapeamento em prefabs e o resultado renderizado em Direct3D 12 com WARP. A captura fica em `build/authoring-*/Logic.png`.
