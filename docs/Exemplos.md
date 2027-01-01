# Oito jogos para desmontar

No Hub, abra Modelos. Cada criação começa com uma nova cópia. Você pode remover objetos, mudar os scripts ou exportar o jogo sem perder o modelo original.

## Jardim das Marés

Salte pelas ilhas, recolha cinco pérolas e entre no farol. Para estudar a margem de salto e a recuperação após uma queda, veja [o roteiro de Cora](Jardim-das-mares.md). Teste a fase com **Luar** e experimente outro movimento de câmera no componente **Panorama**.

## Mirante do Sol

Explore o porto em primeira pessoa. Girar um relógio também move o outro. Pressione **H** para consultar a dica, atravesse a ponte e acenda o astrolábio. [O roteiro do Mirante](Mirante-do-sol.md) explica os pivôs e o controle da ponte.

## Prisma

**Objetivo** · Colete os quatro cristais na arena 3D. Use WASD ou as setas para andar e Espaço para pular.

**Experimento** · Enquadre 01_Bloco_Verde com F. Reduza sua altura, pressione F5 e refaça o percurso. Ao sair, desfaça o ajuste e experimente trocar o material do bloco. Compare as abas Cena e Jogo.

**Código** · `editor/prism.ts` cria a cena e seus materiais. Consulte o capítulo Prisma no manual do Windows.

Na galeria offline, role até **Estudos guiados** e clique em **Jogar** ou **Projeto** para obter uma cópia editável. Na [Oficina de luz e movimento](Oficina-de-luz-Windows.md), experimente **Espaço**, **L** e **S** para controlar o motor e as sombras. Em **Tutoriais**, abra também a [Bancada de torque](Fisica-Avancada-Windows.md) para comparar o giro de três corpos. Use Espaço para aplicar o mesmo impulso a todos e I para alternar a interpolação. Em [Farol da Enseada](Skybox-Windows.md), gire a direcional ou controle o ciclo solar com 1 a 4, Espaço e as setas. O [Laboratório de luz](Passes-de-tela.md) reúne os perfis de imagem e Órbita de âmbar. O [Laboratório de impactos](Fisica-Avancada-Windows.md) mostra três cápsulas em movimento. [Faróis do Céu](Multiplayer-Windows.md) permite uma sessão local ou em rede. O [Bosque das Lanternas](Cenas-aditivas-Windows.md) combina três cenas e mantém o percurso do Prisma. O [Observatório e Vagalumes](Importar-da-Unity-Windows.md) reúne cenas 3D e 2D, instâncias com materiais, sprites e dois scripts convertidos. O [Hangar do Lume](FBX-Windows.md) usa clipes de um FBX. Gire o robô com A e D, suba ou desça com W e S e acene com Espaço.

## Eventos no Inspetor

Na galeria de exemplos, em **Eventos no Inspetor**, use **Jogar** para testar os três botões e o pulso. Com **Projeto**, abra uma cópia editável e selecione **Botão Âmbar**. Em **aoAlternar**, confira como o mesmo valor controla a cor e a luz. Desligue uma das chamadas para comparar os resultados e use **Ctrl + Z** para restaurá-la.

Os [vínculos persistentes](Eventos-no-Inspetor-Windows.md) ficam na instância do componente. O script **Pulso.cs** mostra como reutilizar doze partículas. Os contadores informam quantas estão em uso e quantas voltaram à reserva.

## As Duas Portas

**Objetivo.** Saia do santuário. Use WASD ou as setas para contornar o obstáculo. Pressione E perto de cada porta. A vermelha está trancada. A verde desliza para a direita. Atravesse a soleira.

**Onde investigar.** Hierarquia → Porta livre → Eventos. Há três regras para a mesma interação. Elas iniciam a animação, reproduzem o som e exibem uma mensagem. A posição X muda de 4,6 a 6,8 em 0,65 segundo. A soleira é um sensor independente e só declara vitória para a tag player.

**Experiência.** Desative Uma vez na regra de som. Segure E. Você ainda ouve um acionamento. Solte E e pressione novamente antes que a porta fique longe demais. Compare com o comportamento original. A entrada resolve um toque e a regra decide se pode ocorrer novamente.

**Código.** `doors` em editor/templates.ts, `Input` em engine/input.ts, `trigger` e `contact` em engine/world.ts.

## Rota das Estrelas

**Objetivo.** Salte com Espaço e avance com D ou a seta direita. Cada plataforma permite descansar antes do próximo salto. Ao cair, a cena reinicia.

**Onde investigar.** O Viajante combina controle de plataforma, corpo dinâmico, áudio, uma regra de pontuação e dois componentes C#. `SomDoSalto.cs` toca um efeito ao saltar. `LimiteDeQueda.cs` reinicia a fase quando a coordenada Y fica abaixo de −5,8.

Uma estrela recebe um componente de animação que faz seu Y oscilar. O colisor sensor emite o evento Ao tocar. As regras somam um ponto, reproduzem o sino e removem a instância. A condição de vitória fica no Viajante. O rótulo com {score} atualiza a contagem.

**Experiência.** Com gravidade de magnitude 22 e impulso 10, a altura ideal de um salto é aproximadamente 10² dividido por 44, ou 2,27 unidades. O integrador discreto aproxima esse resultado. Com impulso 6, a altura ideal cai para 0,82. A diferença de altura entre as duas primeiras plataformas é 1,35. Compare a previsão com o teste.

**Código.** `stars` em editor/templates.ts e `control` em engine/world.ts. O contato com o chão vem de native/physics.cpp.

## Ilhas de Âmbar

**Objetivo.** Recolha os cristais e caminhe até o portal. Use Espaço para saltar as muretas. Se cair da ilha central, o jogo reinicia.

**Onde investigar.** Expanda o Guardião na hierarquia. A cápsula tem colisor e controle. Viseira, olhos e cachecol usam transformações locais. Expanda o Jardim para ver a composição do cenário. Os anéis são filhos dos cristais. Tente entrar no portal antes do terceiro cristal para verificar a mensagem de progresso.

**Componentes.** O Guardião reutiliza `LimiteDeQueda.cs` com limite −6. Os três cristais usam `Giro.cs`. Experimente ajustar a velocidade de um deles para −90. `Portal.cs` recebe a quantidade necessária pelo Inspetor e usa `OnTriggerEnter` para avaliar a coleta.

**Experiência.** Selecione o Guardião e mude Controle do jogador para Primeira pessoa. Ao jogar, arraste com o botão direito para olhar ou use J, L, I e K. A câmera assume a posição dos olhos e o avatar é ocultado. Ao parar, a câmera de autoria continua intacta. Para voltar à versão do modelo, selecione Caminhar 3D.

**Código.** `archipelago` em editor/templates.ts, `firstPersonCamera` em engine/world.ts e `raycast` em engine/ray.ts.

## Órbita Zero

**Objetivo.** Clique em Iniciar missão ou pressione Enter. Mova a nave com A e D. Mantenha Espaço ou F pressionado para disparar. Intercepte seis sondas antes de perder três pontos de escudo.

**Onde investigar.** Em Cenas, a primeira tela se chama Entrada. O botão Começar usa `Entrada.cs` para iniciar a partida por clique ou Enter. Abra Setor 7 e examine o componente `Piloto.cs` na aba C#.

- Piloto limita o movimento à faixa inferior e espaça disparos em 0,22 segundo.
- Ondas escolhe a faixa horizontal de cada sonda em uma lista e cria uma a cada 1,25 segundo.
- O prefab Pulso tem velocidade positiva em Y e se destrói 1,1 segundo depois de nascer.
- O prefab Sonda reage a contatos, registra o melhor resultado e causa dano quando atravessa o setor.
- A máscara física do disparo inclui as sondas e ignora o jogador. Assim, o tiro não atinge a nave de origem.

**Experiência.** Altere o intervalo para 0,95 em Ondas. Compare a quantidade de projéteis com a quantidade de sondas em Desempenho. Para ler o código de um prefab, escolha Sonda.cs ou Pulso.cs no seletor de arquivos da aba C#.

**Código.** `editor/orbit.ts` monta as duas cenas e os dois prefabs usando os mesmos componentes disponíveis no editor.

Veja o percurso e os exercícios no capítulo [Órbita Zero](Orbita.md).

## Estação Boreal

**Objetivo.** Ligue três relés, repare a transmissão e peça resgate na estação orbital. Use WASD, arraste o botão direito para olhar e pressione E diante de um painel. Há dois registros opcionais para encontrar.

**Onde investigar.** `BorealRelay.cs` conecta os relés. `BorealMission.cs` acompanha o estado da missão. `BorealAntenna.cs` transmite o pedido de socorro e `BorealArchive.cs` guarda os registros. A interface usa chaves de texto. Durante o jogo exportado, pressione P e altere o idioma.

**Experiência.** Mude a velocidade de rotação da antena no componente BorealAntenna. Repita a missão com e sem os dois registros. Compare as mensagens finais.

**Código.** `editor/boreal.ts` cria a cena. `art/boreal` guarda as classes C# e o gerador de texturas. O capítulo [Estação Boreal](Boreal.md) explica como conduzir as experiências.

## Como repetir as verificações

Os testes em `tests/unit.ts` movimentam os personagens por comandos de entrada. O cenário de portas confirma uma interação por toque. O jogo de plataforma completa três saltos. O percurso 3D contorna e pula obstáculos. O teste espacial acompanha as ondas, confere a pontuação, reinicia e testa uma derrota.

Os testes em `tests/routes.mjs` enviam teclas ao HTML exportado de Jardim das Marés, Mirante do Sol, Prisma, Portas, Estrelas, Ilhas e Estação Boreal com o relógio controlado. Em `tests/orbit.mjs`, o navegador confere o menu, a pontuação e o recorde ao recarregar, depois repete os percursos de vitória e derrota.
