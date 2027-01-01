# Física no editor Web

Escolha um objeto na raiz da Hierarquia com um colisor. Pare a partida antes de editar. Para experimentar com uma cena pronta, abra o arquivo **Oficina de luz e movimento.somnium** do pacote de exemplos.

## Monte uma dobradiça

1. Use um corpo dinâmico. No Inspetor, expanda **Junta** e selecione **Dobradiça** em **Tipo de junta**.
2. Em **Conectar a**, escolha **Mundo** para fixar o pivô à cena ou selecione outra raiz com colisor. A troca preserva a posição da âncora no mundo. Se o alvo tiver escala zero, corrija a escala antes de conectar.
3. Ajuste **Pivô local** e clique em **Ajustar à posição atual**. Em 3D, use o eixo local (0, 0, 1) para girar no plano XY. Em 2D, **Prender o pivô** controla se o vínculo também restringe o deslocamento.
4. Ative **Limitar giro** para definir os batentes relativos à pose inicial. Experimente −45° e 45°. Ligue **Motor** com 30 °/s e torque suficiente para a massa do corpo.
5. Em 3D, desligue o motor e ative **Mola angular**. Escolha alvo de 25°, rigidez 24 e amortecimento 4. Compare o retorno com e sem **Compensar a inércia**. Quando ambos estão ativos, o motor prevalece.

A lista também oferece **Fixa**, **Distância**, **Corda** e **Mola**. Essa última controla uma distância entre corpos. Para remover a junta, selecione **Nenhuma**.

## Compare dois materiais

Em **Material físico**, ajuste **Atrito** e **Restituição**. Em 3D, marque **Separar atrito estático** para definir a resistência inicial. Use os controles **Combinar atrito** e **Combinar restituição** para escolher como cada par de coeficientes participa do contato. Consulte a [tabela de combinações](Fisica-Avancada-Windows.md#como-combinar-superfícies).

## Gere uma superfície com recortes

Em uma cena 3D, selecione uma forma ou modelo GLB compatível e escolha um corpo **Estático**. Use **Gerar malha de colisão**. Confira o número de triângulos. Solte uma esfera dinâmica sobre uma parte sólida e depois sobre um vão.

A geometria é uma cópia local. Mover, girar ou redimensionar o objeto transforma o colisor junto. Para trocar a geometria de origem, use **Atualizar malha**. Em modelos animados a cópia usa o início do clipe. **Remover malha** restaura a forma anterior e libera a escolha de outro tipo de corpo.

O projeto preserva as edições ao salvar. Cada raiz admite um colisor e uma junta. A malha precisa permanecer estática e admite até 65.536 posições e 131.072 triângulos.

[Como a dobradiça funciona](Dobradicas.md) · [Consultas em malhas](Consultas-de-malha.md) · [Oficina de luz e movimento](Oficina-de-luz-Windows.md)
