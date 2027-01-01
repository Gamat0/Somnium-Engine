# Mirante do Sol

Um farol apagado guarda a entrada do porto. No cais, dois relógios controlam a ponte que leva ao astrolábio. O objetivo é alinhar as agulhas com as estrelas, atravessar a ponte e devolver a luz ao farol.

## Como jogar

- **WASD** move o guardião. Segure o botão direito e mova o mouse ou use **IJKL** para mirar.
- Aproxime-se de um relógio e pressione **E** quando aparecer o aviso. A agulha do relógio escolhido avança 90° no sentido horário. A outra avança 180°.
- O visor de cada lado mostra a hora atual e o alvo. O oeste deve marcar **9h** e o leste **3h**. Pressione **H** para consultar ou ocultar a quantidade de giros restantes. A dica acompanha as novas jogadas.
- A ponte sobe quando as duas agulhas acertam os alvos. Atravesse, mire a esfera armilar e pressione **E** para acendê-la. A barra mostra a carga de luz até a vitória.
- Cair no mar leva o guardião de volta ao ponto inicial. Os giros e a ponte permanecem como estavam. Reiniciar a partida volta os relógios às 6h.

## Como adaptar o projeto

O objeto **Astrolábio** tem o componente `MiranteSolar.cs`. No Inspetor, ajuste `velocidadePonte` em metros por segundo e `duracao` em segundos. A origem da ponte fica no nível do piso ao terminar a subida. A plataforma, os filetes e as cinco estrelas acompanham o mesmo objeto.

Os dois relógios compartilham `RelogioSolar.cs`. Cada um aponta para o astrolábio, e o campo `oeste` identifica o lado. As agulhas têm pivôs próprios. Ao mudar o desenho delas, mantenha os pivôs no centro dos mostradores e as pontas voltadas para baixo na posição inicial.

O **Guardião do farol** usa `RetornoAoCais.cs`. Mova o guardião para trocar o ponto de retorno. O campo `limite` controla a distância vertical da queda em relação a esse ponto. O componente zera a velocidade antes de recolocar o jogador no cais.

Os materiais da biblioteca vinculam peças repetidas. Experimente trocar **Esmalte petróleo** para mudar os dois relógios, as muretas e partes do pavilhão. Para mudar apenas uma peça, desvincule o material dela antes de editar.

As texturas já acompanham o projeto. No repositório da Somnium, o comando `node art/lookout/lookout-art.mjs` recria os oito PNG a partir das formas vetoriais originais. A cena usa um volume global de cor chamado **Luz de verão**, uma luz solar com sombras e uma luz pontual animada no astrolábio.

## Solução e teste de referência

A partir das 6h nos dois relógios, gire o oeste três vezes e o leste uma vez. A ordem pode variar. Os relógios travam ao completar o enigma.

O teste `tests/lookout.ts` usa a simulação a 60 passos por segundo. A partir da posição inicial, mantenha a câmera na orientação padrão. Os números ao lado das teclas indicam quantos passos mantê-las pressionadas.

| Etapa                      | Entrada                        |
| -------------------------- | ------------------------------ |
| Alcançar o oeste           | A 60, W 70                     |
| Ajustar o oeste            | E três vezes                   |
| Alcançar e ajustar o leste | D 120, E uma vez               |
| Cruzar a ponte             | A 60, W 189                    |
| Acender o astrolábio       | E uma vez, aguardar 150 passos |

O segundo percurso começa pelo leste, dá uma volta extra, testa uma queda e termina em inglês. O teste também confere as dicas, o bloqueio dos relógios, o placar, a animação de carga e a integridade do projeto ao salvar, reabrir e jogar.
