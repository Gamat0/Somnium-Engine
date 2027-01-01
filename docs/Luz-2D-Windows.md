# Luzes 2D no Windows e na Web

Uma luz global colore todos os sprites que recebem luz nas camadas escolhidas. Sua posição na cena não muda o resultado. Objetos 3D, interface, textos e sprites existentes sem **Receber luz 2D** conservam a aparência.

## Experimente em uma cena 2D

1. No Windows, abra **GameObject → Luz global 2D**. No editor Web, abra **Objeto → Arte 2D → Luz global 2D**. A nova luz começa branca, com intensidade 1.
2. Selecione um sprite. No Inspetor, marque **Receber luz 2D** e defina **ID de ordenação** como 7.
3. Selecione a luz e escolha uma cor. No Windows, abra **Camadas 2D → Escolher IDs…**. Na Web, desmarque **Todas as camadas**. Digite 7 e confirme.
4. Duplique o sprite e deixe a cópia ao lado. Troque apenas o ID da cópia para 8. Como a luz atende somente a camada 7, a cópia fica preta. Adicione 8 à lista da luz ou desmarque **Receber luz 2D** na cópia.
5. Confira o resultado na vista Jogo. O botão de iluminação da vista Cena permite conferir as cores originais sem mudar a cena salva.

Se um sprite escurecer, confira se a luz e seus pais estão ativos. Uma lista vazia não atende camada alguma. A opção de iluminar todas as camadas é diferente de uma lista vazia. O ID padrão é 0. Ele identifica a camada de ordenação da origem, independentemente da máscara usada para escolher os objetos visíveis pela câmera. Trocar o ID aqui não altera a ordem de desenho no eixo Z.

## Iluminar uma área

Crie **GameObject → Luz local 2D** no Windows ou **Objeto → Arte 2D → Luz local 2D** na Web. Ajuste o ângulo externo para 90° e o interno para 50°. A luz aponta para o eixo +Y local. Gire em Z para mudar a direção. Com 360° a fonte fica circular. O raio interno define onde começa a queda de intensidade. A vista Cena mostra os contornos com a luz selecionada e as alças visíveis.

Cada camada de ordenação recebe as primeiras oito luzes locais ativas e aplicáveis na ordem da cena. Luzes distantes podem ocupar vagas. As globais são somadas separadamente. Consulte os [controles no Windows](Luz-local-Inspector.md) e o [cálculo por pixel](Luzes-locais-D3D12.md).

Em um componente C# da fonte, use `var luz = GetComponent<Light2D>();`. Para apontar um cone, escolha `luz.lightType = Light2D.LightType.Point;` e ajuste `pointLightOuterAngle`, `pointLightInnerAngle`, `pointLightOuterRadius`, `pointLightInnerRadius` e `falloffIntensity`. O tipo `Light2D.LightType.Global` cobre a camada inteira. O acesso pelo componente `Light` continua disponível.

## Luzes do Cais

No pacote de exemplos, abra **Estudos → Luzes do Cais.html** e pressione **1** para diminuir o luar sobre a água, as casas e o barco. **2** ajusta as lanternas e seus reflexos. **3** apaga a luz do mastro. Observe como o facho afeta a vela e a água próxima ao barco. Repita cada tecla para restaurar a intensidade. A lua no céu conserva a aparência. O exemplo funciona sem conexão.

Para experimentar no editor, abra **Projetos → Luzes do Cais.somnium**. Selecione **Luz das lanternas**, mude a cor e confira o resultado. Troque a lista de IDs de `2` para `1, 2` para ver a segunda luz atingir também a baía. O componente C# `LuzesDoCais` guarda a intensidade inicial de cada luz ao começar a partida.

## Tamanho e orientação

No Inspetor Web, ajuste **Largura do sprite** e **Altura do sprite** em unidades locais. **Inverter X** e **Inverter Y** espelham a imagem de forma independente. A escala do objeto, os filhos e os colisores ficam intactos. As dimensões e inversões que vieram da importação no Windows são editáveis nesses mesmos controles.

## O que chega da Unity

O [componente Light 2D da URP](https://docs.unity.com/en-us/engine/6000.0/manual/unity2d/2d-urp/2d-index/2dlight-properties) admite vários tipos e estilos. O importador Windows reconhece os tipos Global e Spot (Point) e trata o estilo 0 como multiplicação sem máscara. Traz cor, intensidade, ativação e até 256 identificadores de camada de 32 bits com sinal por luz. Uma lista inválida é sinalizada e fica sem camadas.

Os materiais reconhecidos como Sprite-Lit recebem iluminação. Sprite-Unlit e materiais desconhecidos conservam a cor própria. Se o relatório indicar material ausente, inclua o arquivo `.mat` com seu `.meta` ou marque **Receber luz 2D** manualmente. Luzes Freeform, máscaras de mistura, mapas de normal de sprites, sombras 2D e estilos de mistura personalizados requerem adaptação.

A Somnium soma as contribuições das luzes globais e locais da mesma camada em RGB linear e multiplica a cor do sprite pelo resultado. O alfa da textura e a opacidade do material permanecem independentes. Na origem, uma combinação de estilo e camada deve ter apenas uma luz global. Uma sobreposição pode produzir mais brilho na Somnium e gera aviso durante a importação.

## Testes

Depois de compilar, execute `node tests/web-sprite-light.mjs`, `node tests/web-local-lights.mjs`, `node tests/windows-viewport.mjs --warp` e `node tests/unity-package.mjs`. Os ensaios verificam leitura de pixels, iluminação seletiva, hierarquia inativa, materiais sem luz, cores e limites do arquivo.
