# Mixer de áudio no Windows

O **Mixer de áudio** mostra as fontes da cena aberta. Selecione um objeto com som antes de abrir a janela para começar nele. Em uma cena vazia, escolha um objeto na lista ao lado da busca e clique em **+ Fonte**.

## Ouvir e ajustar

1. Escolha uma fonte. Na coluna da direita, selecione um clipe WAV do projeto ou um efeito curto da Somnium. Para acrescentar um WAV à biblioteca, use **Importar** no editor principal.
2. Pressione **Reproduzir** para ouvir a fonte. A forma de onda mostra a posição da pré-escuta. Clique ou arraste sobre ela durante a reprodução ou a pausa para mudar de posição.
3. Use o controle horizontal de cada faixa ou o campo **Volume (%)**. O controle **Master** afeta o projeto inteiro. A escala de ganho vai do silêncio a 0 dB. Os medidores L e R acompanham os picos recentes do canal esquerdo e do direito. O medidor superior mostra o maior pico individual das fontes em cada canal.
4. **Reproduzir todas** inicia as fontes ativas da cena com clipe ou efeito, independentemente da opção de reprodução automática. Use **Pausar**, **Continuar** ou **Parar** para controlar o grupo. Também é possível ouvir uma fonte isoladamente, inclusive a de um objeto inativo.
5. Clique em **Aplicar** ou pressione **Ctrl + Enter** para conferir as alterações e enviá-las ao projeto em uma única etapa. No editor principal, **Ctrl + Z** desfaz a mixagem aplicada e **Ctrl + S** grava o arquivo do projeto.

O painel usa uma saída local separada do jogo. Ajustar os controles da Somnium mantém o volume do Windows e dos outros aplicativos.

## Mudo e solo

**M** silencia uma faixa. **S** isola uma ou mais faixas e silencia as demais. **Limpar M / S** remove esses filtros. Eles duram apenas enquanto o Mixer está aberto e não entram no jogo exportado.

Há até 64 vozes simultâneas. Até esse limite, uma fonte silenciada continua avançando no tempo junto das outras. Para cenas maiores, use **Solo** para escolher um grupo antes de iniciar a pré-escuta.

Com a lista de fontes em foco, **↑** e **↓** mudam de faixa, **←** e **→** ajustam o volume em um ponto percentual, **M** e **S** alternam os filtros e **Espaço** reproduz ou para a faixa. **Ctrl + F** leva à busca por objeto ou clipe.

## O que o jogo usa

| Propriedade | Comportamento |
| --- | --- |
| Clipe ou efeito | Escolha um áudio importado, um efeito curto ou a opção sem clipe. |
| Tocar ao iniciar a cena | Aciona a fonte quando o objeto entra em atividade. |
| Repetir clipe WAV | Repete um áudio importado. Ao mudar essa opção, reinicie a pré-escuta da fonte. |
| Som espacial | Atenua o volume com a distância e distribui o sinal entre os canais conforme a posição horizontal. |

A pré-escuta usa as posições dos objetos na cena em edição. O ouvinte fica no primeiro objeto ativo com controlador ou, na ausência dele, na câmera principal. Sem câmera, usa a origem da cena. Para conferir mudanças de posição provocadas por física, animação ou scripts, teste o jogo.

A saída nativa aceita WAV PCM mono ou estéreo, de 8 a 192 kHz, com amostras inteiras de 8, 16, 24 ou 32 bits. Os quatro efeitos internos são curtos e não usam repetição.

## Verificação para contribuidores

Com o SDK local e os arquivos da distribuição de desenvolvimento Windows preparados, execute `node tests/windows-mixer.mjs`. O teste percorre os cinco jogos e o modelo, monta a janela em memória, simula controles e processa blocos PCM em modo mudo sem abrir um dispositivo de áudio.
