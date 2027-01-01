# Animação e linha do tempo

Uma trilha anima uma propriedade do objeto selecionado. Cada losango representa um quadro-chave com tempo, valor e interpolação até o próximo quadro. A régua indica o tempo em segundos.

## Anime um objeto

1. Em uma cena 2D, adicione um **Retângulo** e selecione-o na hierarquia. Na aba **Animação**, clique em **Criar animação em Retângulo**.
2. Escolha **Posição X**. No instante zero, clique em **Quadro-chave**. O editor grava o valor do Inspetor.
3. Clique na régua e pressione **End** para ir ao fim dos dois segundos. Insira outro quadro-chave. Na segunda linha da lista, defina **Valor** como 4.
4. Na primeira linha, escolha **Suave** na coluna **Curva**. Clique em **Voltar ao estado original** e em **Reproduzir prévia**. O movimento começa devagar, acelera e freia ao chegar ao destino.
5. Ative **Ida e volta na animação** para que o objeto retorne pelo mesmo percurso. Ative **Repetir animação** para manter o ciclo. A ida dura dois segundos e a volta leva outros dois.

Para combinar movimentos, escolha **Posição Y** e grave mais dois quadros em instantes diferentes. A nova trilha compartilha a régua com **Posição X**. Se a lista estiver oculta, use **Lista de quadros** à direita da barra.

## Edite a prévia

Arraste na régua ou no espaço livre de uma trilha para percorrer a animação. O campo de tempo na barra permite saltar para um instante exato. O número à direita do nome da trilha mostra o valor calculado nesse instante.

A prévia usa uma cópia do objeto. **Voltar ao estado original** interrompe a prévia e devolve o controle da transformação à cena. Os quadros continuam gravados. Para substituir o valor de um quadro, edite a coluna **Valor** ou ajuste a propriedade no Inspetor e clique em **Quadro-chave** no mesmo instante.

- **Trilhas** mostra os quadros alinhados por propriedade. Arraste um losango na horizontal para mudar o tempo. Cada arraste conta como uma única edição no histórico.
- **Curvas** mostra também os valores. Arraste um losango na vertical para alterá-los. Cada trilha tem sua própria escala.
- **Encaixar na régua** aproxima o losango das marcas da escala. Segure **Shift** durante o arraste para posicioná-lo livremente.
- Use as lupas para ampliar ou reduzir a escala. Clique na porcentagem para exibir o clipe inteiro.
- Dê dois cliques em uma área vazia da trilha para registrar uma chave. Dois cliques em um losango abrem a lista para edição.

## Escolha a interpolação

A curva da chave à esquerda controla o trecho até a seguinte. Para comparar os modos, comece em 0, termine em 4 e observe o valor após um quarto do percurso.

| Curva | Resultado | Valor após um quarto |
| --- | --- | --- |
| Linear | Mantém a velocidade constante. | 1 |
| Suave | Acelera na saída e desacelera na chegada. | 0,625 |
| Degrau | Mantém o primeiro valor até a próxima chave. | 0 |

Antes do primeiro quadro e depois do último, a trilha mantém o valor da extremidade mais próxima. Confira **Duração (s)** no componente **Animação** do Inspetor. Se encurtar o clipe, os quadros além da duração permanecem no projeto.

## Atalhos

Selecione um losango para usar os atalhos da linha do tempo. Durante a digitação em um campo, o teclado controla o próprio campo.

| Ação | Atalho |
| --- | --- |
| Reproduzir ou pausar a prévia | Espaço |
| Mover o quadro em 0,01 segundo | Seta esquerda ou direita |
| Mover o quadro em 0,1 segundo | Shift + seta esquerda ou direita |
| Duplicar em uma posição livre | Ctrl + D |
| Copiar valor e curva | Ctrl + C |
| Colar no cursor da trilha ativa | Ctrl + V |
| Remover o quadro selecionado | Delete |
| Cancelar um arraste | Esc |
| Desfazer ou refazer | Ctrl + Z ou Ctrl + Y |
| Ir ao início ou ao fim da régua com foco nela | Home ou End |

A cópia fica disponível enquanto você edita a animação do mesmo objeto. Se o instante de destino já estiver ocupado, a colagem procura um espaço livre. Arrastar uma chave sobre outra da mesma trilha preserva ambas nas posições originais.

## Use a animação no jogo

No Inspetor, **Ao iniciar** executa o clipe quando o objeto entra em cena. Para dispará-lo por interação, desmarque essa opção e use a ação **Animar** de uma regra ou chame `Game.PlayAnimation("Porta livre")` em um script C#.

Abra o modelo **As Duas Portas** e selecione **Porta livre** para ver esse fluxo. Na prévia, a porta se move de X igual a 4,6 até 6,8 em 0,65 segundo. Ao jogar, aproxime-se e pressione **E** para iniciar o mesmo movimento.

O teste `node tests/animation.mjs` verifica os gestos no editor compilado, os três modos de interpolação, o histórico e os pontos finais da reprodução com e sem retorno.
