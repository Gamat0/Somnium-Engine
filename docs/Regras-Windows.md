# Eventos de jogo no editor do Windows

Selecione um objeto na hierarquia e abra **Regras** com o jogo parado. A janela permite associar um evento, uma condição e uma ação sem escrever um script. O arquivo `.somnium` continua usando a lista `rules` de cada objeto.

Para encadear várias ações, testar condições e aguardar um intervalo entre etapas, abra [Lógica visual](Logica-Visual-Windows.md). Os dois modos podem coexistir no mesmo objeto.

## Experimento com um item colecionável

1. Adicione um colisor ao item. Configure o personagem com a tag `player`.
2. Escolha o modelo **Coletar um ponto** e clique em **+ Regra**. Confira o filtro da tag, o valor e **Somente uma vez**.
3. Adicione **Remover ao coletar** depois da regra de pontos. **Subir** e **Descer** definem a ordem das ações que compartilham o mesmo evento.
4. Em outro objeto que continuará na cena, adicione **Vencer com 3 pontos**. O evento de pontuação verifica o limite a cada passo da simulação.
5. Use **Aplicar** em cada janela. Salve o projeto e jogue para conferir as colisões. A pontuação e a vitória podem ser verificadas separadamente com **Testar uma vez**.

## Eventos

| Evento | Condição |
| --- | --- |
| Ao iniciar | Primeira ativação do objeto, inclusive ao instanciar um prefab |
| Ao entrar ou sair de contato | Filtre pelo nome ou tag exata do outro objeto. Deixe vazio para qualquer objeto |
| Ao interagir | Ação de interação perto de um objeto ou na direção da mira em primeira pessoa |
| Ao clicar | Clique enviado ao objeto ou elemento da interface |
| Ao pressionar | Nome de uma ação de entrada, como `jump`, ou código de tecla, como `KeyF`. **Capturar tecla** preenche o código e Esc cancela a captura |
| A cada intervalo | Tempo em segundos a partir da ativação. O intervalo mínimo é um passo de 1/60 s |
| Ao atingir a pontuação | Dispara em cada passo com pontuação igual ou superior ao limite. Marque **Somente uma vez** para evitar repetições |

## Ações

- **Mostrar mensagem**, **Vencer o jogo** e **Perder o jogo** aceitam texto com `{score}`, `{health}`, `{time}` e variáveis. Use `@chave` para mensagens traduzidas.
- **Somar pontos**, **Aplicar dano** e **Definir variável** alteram o estado. Dano negativo recupera vida. Escreva uma atribuição como `moedas=17` e leia o valor em outra mensagem com `{moedas}`.
- **Ativar objeto**, **Desativar objeto**, **Alternar ativação** e **Destruir objeto** atuam sobre o próprio objeto, o jogador ou uma referência da cena.
- **Deslocar objeto** e **Definir velocidade** usam até três componentes, como `0 1.5 -2`. Separe eixos com espaços e use ponto para casas decimais no vetor. O destino precisa de colisor para receber velocidade.
- **Alterar cor** e **Tocar som** usam a malha e o áudio do destino. O seletor de cor produz `#RRGGBB`.
- **Iniciar animação** reinicia o [controlador de animação](Controlador-de-Animacao-Windows.md) ativo no estado inicial. Quando não há controlador ativo, reproduz o clipe individual do destino.
- **Abrir cena**, **Instanciar prefab** e **Reiniciar jogo** usam os dados do projeto. A criação de um prefab parte da posição do objeto emissor.

A lista de destinos guarda identificadores mesmo quando os objetos têm o mesmo nome. Uma referência ausente bloqueia a aplicação e indica a regra a corrigir. Avisos sobre componentes faltantes permitem concluir o restante da criação do objeto.

## Teste isolado e histórico

**Testar uma vez** usa outra sessão da simulação com uma cópia do projeto, sem executar scripts, tocar som ou acessar o progresso salvo. A prévia testa só a regra escolhida. Para teclas e cliques injeta a entrada correspondente. Para a condição de pontos configura a pontuação inicial. Temporizadores de até 9,9 segundos avançam os passos do jogo até o primeiro disparo. Em contatos, interações e intervalos maiores, a prévia avisa que executará apenas a ação ao iniciar. Confirme a condição e a interação entre regras no modo de jogo.

| Atalho | Operação |
| --- | --- |
| Ctrl + N | Adicionar o modelo selecionado |
| Ctrl + D | Duplicar a regra |
| Ctrl + C e Ctrl + V | Copiar e colar entre objetos do mesmo projeto quando o foco está na lista |
| Ctrl + ↑ e Ctrl + ↓ | Subir ou descer a regra |
| Delete | Excluir a regra selecionada na lista |
| Ctrl + Z e Ctrl + Y | Desfazer e refazer na janela |
| Ctrl + S | Aplicar ao projeto aberto |

Cada objeto aceita até 200 regras. As edições ficam na janela até **Aplicar**. A confirmação inteira é uma única operação de desfazer no editor principal. **Cancelar** preserva o objeto original.

## Verificação

Depois do build nativo, execute `node tests/windows-authoring.mjs`. A suíte verifica as combinações dos oito eventos com as 18 ações, as regras presentes nos cinco exemplos, entradas inválidas, reordenação e histórico. Também salva um projeto de teste e executa clique, tecla, pontuação, variável e temporizador no runtime. As imagens das janelas de edição são gravadas na pasta temporária indicada pelo comando.
