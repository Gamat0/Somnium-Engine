# Câmera no Inspetor do Windows

Selecione uma câmera na Hierarquia. No Inspetor, clique no título de cada grupo para recolher ou abrir as opções. A caixa ao lado de **Câmera** ativa o componente. Se o objeto ou um de seus pais estiver inativo, ative-o também na Hierarquia.

## Enquadre a cena

1. Clique em **Olhar** para levar a vista Cena até a câmera selecionada. Você pode navegar livremente e experimentar outro ângulo sem alterar o projeto.
2. Para aproveitar o novo ângulo, clique em **Alinhar**. A câmera recebe a posição, a rotação e a projeção da vista. Se o botão estiver ausente, desbloqueie a transformação do objeto.
3. O cadeado mantém uma prévia dessa câmera ao selecionar outros objetos. O olho oculta ou mostra a prévia. Para conferir a pilha e os efeitos de tela da principal, abra a aba **Jogo**.

## Escolha a projeção

Em **Perspectiva**, escolha o eixo vertical ou horizontal do campo de visão (FOV). O campo aceita graus. Digite o valor ou arraste a barra. O eixo horizontal usa a proporção definida em **Saída**. Em um projeto de 1.280 × 720, por exemplo, 90° na horizontal equivalem a cerca de 58,72° na vertical.

A câmera guarda o ângulo vertical de 5° a 165°. Trocar o eixo do Inspetor apenas converte a leitura. Alterar a proporção do projeto preserva o ângulo vertical e muda a largura visível.

Em **Ortográfica**, **Tamanho** é a metade da altura visível em unidades do mundo, como em `Camera.orthographicSize`. Digite 5 para ver 10 unidades de altura. O intervalo vai de 0,05 a 5.000. Projetos anteriores conservam o enquadramento, pois o arquivo continua guardando a altura inteira. O ângulo de perspectiva fica guardado ao alternar as projeções.

Na edição Web, o Inspetor também aceita os dois eixos do FOV, o tamanho em meias alturas e os planos de corte. Trocar apenas o eixo de exibição preserva a imagem.

Os **cortes próximo e distante** delimitam a faixa visível em profundidade. Se um objeto desaparecer ao chegar perto da câmera, reduza o corte próximo. Câmeras antigas sem cortes gravados continuam usando 0,01 e 5.000. Clique em **Restaurar planos de corte** para usar 0,3 e 1.000, os valores de uma câmera nova. **Ctrl+Z** desfaz os dois ajustes juntos.

No menu do componente, **Restaurar padrão** recupera a lente de criação da cena. Em 3D ela usa perspectiva com 60° na vertical. Em 2D ela usa projeção ortográfica com tamanho 5. A restauração conserva o tipo Base ou Sobreposição e a ordem da pilha.

## Combine camadas, luzes e efeitos

- **Renderização** define as camadas visíveis e as sombras. Para receber sombras, ative-as também nas configurações gráficas do projeto e na luz direcional.
- **Pilha de câmeras** permite à Base compor até oito sobreposições. Se a sobreposição já existe, selecione-a e use **Adicionar à pilha de uma Base…**. Escolha pelo menos uma camada para que ela desenhe objetos. Consulte [Pilha de câmeras](Pilha-de-cameras.md) para ajustar a profundidade e a ordem.
- **Ambiente** reúne a cor de fundo, os volumes e a origem usada para medir as distâncias até eles. Em cenas com céu, **Editar o céu da cena…** abre os ajustes gráficos compartilhados. Escolha **Cor de fundo** no campo **Céu** para ver a cor sem o panorama.
- A Base aplica os efeitos à composição. Desativar **Pós-processamento** suspende o FXAA, os volumes e os [passes de tela](Passes-de-tela.md). Reative a opção para voltar a editá-los com os valores anteriores.

## Salve o quadro de uma câmera

Em **Saída**, clique na resolução para abrir as [configurações do projeto](Configuracoes-Windows.md). A mudança se aplica ao projeto inteiro. Para experimentar outra proporção somente na prévia, use o seletor da [vista Jogo](Vista-Jogo-Windows.md).

Clique em **Salvar imagem da câmera…** para gravar um PNG na resolução do projeto. A imagem usa a Base selecionada, suas sobreposições e efeitos ativos. A captura usa a cena em edição, sem executar scripts e sem incluir a interface do jogo, a grade ou os controles do editor. Você pode capturar uma Base secundária sem torná-la principal.

## Acompanhe um objeto

Em **Acompanhamento**, escolha **Seguir** e selecione o alvo. Ajuste o deslocamento e a suavização. O valor zero aplica o deslocamento imediatamente. Acompanhe o resultado em **Jogar** com a câmera Base em uso. Para voltar à câmera fixa, escolha **Nenhum**.

Os grupos e a escolha do eixo seguem a [referência do Inspetor de câmera da Unity 6.7](https://docs.unity.com/en-us/engine/6000.7/manual/cameras/urp/camera-components-reference/camera-component-reference). A Somnium usa seu próprio renderizador e oferece os controles descritos neste capítulo.
