# Luz local 2D no Windows

Use **GameObject → Luz local 2D** para iluminar uma área da cena. Para um fundo uniforme, adicione também uma **Luz global 2D**. Os dois tipos afetam apenas sprites em que você ativou **Receber luz 2D**.

## Testar com um sprite

1. Selecione o sprite. Em **Malha**, marque **Receber luz 2D** e mantenha **ID de ordenação** em 0.
2. Crie uma **Luz local 2D** perto do sprite. A nova fonte começa branca, com intensidade 1 e raio externo 5. Mova a luz em X e Y para observar o alcance.
3. No Inspetor da luz, ajuste **Ângulo ext. (°)** para 90 e **Ângulo int. (°)** para 50. O cone aponta na direção +Y local. Gire o objeto em Z para apontá-lo para o sprite.
4. Ajuste **Raio interno** para 1 e volte os dois ângulos a 360° para experimentar uma luz circular.

## Ajustar a distribuição

| Campo | Valor inicial | Efeito |
|---|---|---|
| Raio externo | 5 | Distância máxima em unidades da cena. |
| Raio interno | 0 | Região central que mantém a intensidade antes da queda radial. |
| Ângulo externo | 360° | Abertura total do cone. |
| Ângulo interno | 360° | Abertura central antes da transição angular. |
| Atenuação | 0,5 | Controla a queda da luz na faixa de transição, entre 0 e 1. |

O renderizador limita o raio e o ângulo internos aos respectivos limites externos. O Inspetor mantém os valores digitados para que você possa ampliar o cone ou o alcance depois. A luz local de sprites não projeta sombras 3D.

Com a luz selecionada e as alças visíveis, a vista **Cena** mostra o alcance, a abertura externa e os limites internos de transição. O contorno acompanha a rotação dos pais e continua disponível se você zerar a intensidade para posicionar a fonte. Para conferir a imagem sem as guias, abra a aba **Jogo**.

## Escolher camadas

Em **Camadas 2D**, escolha **Todas**, **Nenhuma** ou **Escolher IDs…**. Para atingir duas camadas, por exemplo, digite `0, -125`. São aceitos até 256 identificadores inteiros de 32 bits com sinal. O campo usa a camada de ordenação do sprite, independente da máscara de renderização da câmera.

Também é possível editar a luz em **Ferramentas → Luzes e efeitos** ou no modo de edição de Prefab. No diálogo de IDs, use `*` para todas as camadas e deixe o campo vazio para nenhuma. Desfazer recupera a configuração anterior.

Se o sprite ficar preto, confira se há uma luz ativa cobrindo sua posição e sua camada. Confira também a intensidade, a orientação e a distância. Para comparar com a cor original, desative a iluminação da vista da Cena.
