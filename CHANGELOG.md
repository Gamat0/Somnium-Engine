# Histórico da Somnium

## 0.19.0 Beta

- Cenas em branco começam com gravidade de −9,81 m/s² em Y. Ajuste cada eixo no Windows ou na Web, salve e use Desfazer para comparar. Os oito jogos de exemplo e os documentos existentes conservam os próprios valores.
- Em 2D é possível definir a distância máxima por passo. Em cenas com esse limite ou com movimento importado, `MovePosition` calcula o trajeto na simulação. O contato do círculo com uma face reta ganhou correção de posição e proteção contra a travessia em avanços longos.
- Nas cenas importadas em 3D, os sensores entre primitivas avaliam a pose inicial. Entrada e permanência podem ocorrer no mesmo passo. A exportação conserva essa regra.
- Um corpo distante deixou de alterar o voo livre de outro. A gravidade, o arrasto e o limite de velocidade 3D passam a respeitar o passo completo. Melhoramos o apoio de caixas sob gravidade inclinada e a detecção de repouso de corpos isolados.
- Em 3D, a área de contato e a combinação dos materiais influem na partida e na frenagem de peças com rotação travada. O deslizamento de peças finas sobre um piso livre conserva o passo inteiro quando o trajeto permanece sobre a base e longe de outras colisões.
- O importador lê a gravidade da cena a partir da configuração local, informa diferenças no passo físico e reconhece configurações de gradação de cor compatíveis.
- A iluminação direta das câmeras URP respeita melhor a rugosidade e a resposta dos metais. Câmeras URP e HDRP usam perfis próprios para luzes próximas. Também ajustamos névoa, recorte de materiais, mistura de transparências e a proteção contra estouro de brilho em HDR.
- Em luzes pontuais e holofotes 3D, **Raio HDRP (m)** controla a intensidade perto da fonte. O Windows importa o raio explícito da luz. Windows e Web preservam o valor zero e usam 0,025 m quando o campo está ausente.
- O Hub mantém projetos indisponíveis nos recentes. Use **Localizar** para indicar o novo caminho ou **Verificar** para tentar de novo. Ao abrir o mesmo arquivo por caminhos equivalentes, o Hub procura a janela já aberta.

## 0.18.0 Beta

- No Windows, salvar detecta se um projeto portátil mudou em outro programa, mesmo com a mesma data e o mesmo tamanho. Na Web, se duas abas editarem o mesmo projeto, é possível guardar uma cópia sem perder a outra edição.
- O Hub distingue o último editor conhecido pelo perfil local da versão escolhida para abrir o projeto. Um índice de cenas danificado não impede que a biblioteca mostre os outros projetos.
- As sombras do sol acompanham a câmera. Luzes ligadas a objetos com escala negativa ou desigual preservam a direção. Holofotes que apontam para longe da câmera deixam espaço para as sombras visíveis. Na Web, as sombras acompanham a transparência dos materiais.
- Um corpo com um eixo travado deixou de saltar lateralmente quando apoiado em uma rampa quase plana. A resposta aos impactos também considera o centro de massa deslocado. Alterações de atividade e posição durante a atualização dos objetos entram na simulação daquele passo.
- Na conversão de scripts, `Physics.Linecast` evita o próprio corpo na origem. As consultas 3D de caixa e cápsula distinguem os contatos iniciais do primeiro impacto à frente. Os filtros 2D de ângulo também foram corrigidos.

- A busca por componentes nos filhos agora parte do objeto consultado mesmo quando ele está inativo. A busca padrão ignora cada ramo desativado abaixo desse ponto.
- Nas curvas de animação, mover uma chave para um tempo já ocupado devolve `-1` e preserva o valor anterior. O editor e o Player tratam de forma consistente tempos repetidos, tangentes infinitas e o fim de um ciclo.

## 0.17.0

- Na [Oficina de luz e movimento](docs/Oficina-de-luz-Windows.md), compare dois pêndulos, mude o motor e a iluminação durante a partida e observe a esfera sobre uma superfície de triângulos. O projeto inclui o script C# editável.
- [Dobradiças 2D e 3D](docs/Dobradicas.md) agora têm âncoras, limites angulares, motor e leitura de torque. Em 3D, a mola angular admite amortecimento e modo de aceleração. Também é possível separar o atrito estático do dinâmico e combinar coeficientes pela média geométrica.
- As [malhas estáticas de colisão](docs/Malhas-de-Colisao-Windows.md) preservam vãos e recortes. A detecção contínua considera o movimento angular e escolhe o primeiro impacto entre malha e terreno. As [consultas 3D](docs/Consultas-de-malha.md) informam o triângulo e as coordenadas baricêntricas dos raios. Caixas 2D consideram a margem mundial em distância e ponto mais próximo.
- Holofotes e luzes pontuais projetam sombras em [Direct3D 12](docs/Sombras-locais-D3D12.md) e [WebGL 2](docs/Sombras-locais-Web.md). Ajuste a força, as bordas e os modos de projeção de cada malha.
- O Hub e o editor Windows receberam ajustes de contraste, foco e leitura. Os diagnósticos mostram as fontes no atlas da câmera e os corpos físicos da cena. O [Inspetor Web](docs/Fisica-no-Editor-Web.md) permite editar juntas, materiais e a geometria de colisão.
- A [importação da Unity](docs/Importar-da-Unity-Windows.md) reconhece materiais físicos, dobradiças, colisores de malha estáticos e opções de sombra. Consulte o relatório de importação para os recursos que exigem adaptação.

## 0.16.4

- O painel Projeto lembra o último modo de exibição e guarda separadamente os tamanhos da lista e da grade. A preferência acompanha a troca de pasta e de projeto e é restaurada ao reabrir o editor no Windows e na Web.
- No Windows, o tamanho escolhido pelo usuário tem prioridade sobre o layout de inicialização e a abertura do tutorial Farol da Enseada. Arrastar o controle atualiza a prévia e soltar grava a preferência, sem alterar o projeto nem o histórico.

## 0.16.3

- O arrasto de posição, rotação e escala no Inspetor agora atualiza a Cena antes de soltar o mouse, no Windows e na Web. A prévia acompanha os filhos e a seleção múltipla. Esc cancela e soltar grava uma única edição.
- O CCD angular de caixas, esferas e cápsulas 3D alcança a superfície do terreno, inclusive em voltas completas, rampas, sensores e bordas de furos. Consulte [os limites da trajetória](docs/Fisica-Avancada-Windows.md#alcance-e-limites).
- A opção **Apoio sequencial da caixa** reproduz a resposta medida em quedas discretas sobre caixa estática sem atrito. O modo **Contínua especulativa** também está disponível em C# com `CollisionDetectionMode.ContinuousSpeculative`.

## 0.16.2

- Impactos fora do centro e atrito geram rotação em 2D e 3D. Uma caixa apoiada por uma quina pode tombar e descansar sobre uma face. As travas, o centro de massa e a inércia influenciam o resultado.
- A colisão contínua considera a translação e o arco de rotação entre formas primitivas, inclusive em gatilhos e corpos com posição travada. O terreno recebe a resposta de impacto com torque e conserva a varredura linear própria.
- A prévia de **Física e navegação** mostra o giro atual durante a simulação. Os personagens dos modelos que precisam ficar em pé têm travas de rotação. Os projetos já salvos conservam suas configurações.
- O [guia de impactos](docs/Contatos-e-Gravidade.md) descreve os picos de giro e a passagem de uma pá em alta velocidade.

## 0.16.1

- Caixas, cápsulas e centros locais acompanham a rotação do objeto em colisões, gatilhos, consultas e prévias. As alças no Windows usam os eixos locais. O editor Web também mostra o volume girado.
- A importação da Unity preserva as dimensões e a direção locais de caixas e cápsulas. Para objetos antigos importados com o volume já expandido, confira os campos de tamanho e centro ou reimporte a origem.
- Veja o comportamento dos contatos em duas e três dimensões no [guia de gravidade](docs/Contatos-e-Gravidade.md).
- O CCD cobre deslocamento linear com a orientação do início do passo. Ainda não há varredura do arco de rotação nem torque de impacto.

## 0.16.0

- **Contatos físicos**. Scripts C# recebem ponto, normal, separação, impulso e referências em 2D e 3D. Em 2D, consulte o último passo com `GetContacts`, `IsTouching` e filtros. Gatilhos não geram impulsos.
- **Consultas e formas**. Escolha se a busca deve considerar o colisor de origem em 2D, reutilize vetores em dez consultas e consulte os colisores do corpo. Em 3D, calcule a massa por densidade e ajuste a detecção sem interromper o movimento.
- **Movimento**. Aplique forças acumuladas, ajuste a gravidade vetorial por dimensão e o limiar de quique, ponha um corpo em repouso e acorde-o por script. O Inspetor limita a velocidade dos corpos dinâmicos 3D no Windows e na Web.
- **Importação de scripts**. O conversor reconhece as convenções de força, velocidade relativa e origem dos raios 3D. A sincronização de poses pode ser explícita em 2D e 3D. Veja [as limitações conhecidas](docs/Contatos-e-Gravidade.md).
- **Relógio do editor Windows**. O acumulador trata o arredondamento nos limites de passo. Retomar uma partida preserva a referência de tempo após a pausa.

## 0.15.3

- **Câmera de jogo**. A inclinação acompanha a rotação do Transform mesmo sob um pai com escalas diferentes em X, Y e Z. A posição herda a escala do pai. A orientação combina as rotações da hierarquia no Windows e na Web.
- **Inspetor do Windows**. Ao arrastar a rotação de uma câmera, a aba Jogo e a miniatura mostram o enquadramento durante o movimento. Soltar confirma a edição em uma etapa de desfazer.

## 0.15.2

- **Cursor por C#**. O editor e o Player, no Windows e na Web, aceitam `Cursor.lockState`, `Cursor.visible` e `Cursor.SetCursor`. O jogo pode escolher entre movimento livre, confinado e travado no centro. A janela informa ao script a captura efetiva.
- **Mouse FPS**. A preferência do projeto acompanha a exportação. O movimento relativo permite olhar ao redor em primeira pessoa. Esc solta o ponteiro e o primeiro clique de recaptura não dispara.
- **Cursores personalizados**. Texturas procedurais RGBA32 de até 64 × 64 pixels aceitam transparência e ponto de clique. O exemplo **Cursor em jogo** demonstra o modo automático e o desenho por software.

## 0.15.1

- **Mouse na vista Jogo**. Ao iniciar ou retomar o teste, o editor mantém o ponteiro visível dentro da imagem. Pressione **Esc** para soltá-lo e clique na imagem para capturá-lo de novo. **F5** encerra o teste. A opção **Prender mouse ao jogar** permite usar o mouse livre durante a sessão do editor.
- **Inspetor do Windows**. A rolagem para no último componente. Se você recolher uma seção no fim da lista, o conteúdo e os alvos de clique se ajustam juntos. A correção inclui a vista de depuração.
- **Editor Web**. Quando o navegador permite a captura, uma seta indica onde os cliques chegam. Se o pedido for recusado, o jogo continua com o cursor normal e o próximo clique na imagem tenta de novo.

## 0.15.0

### Iluminação 2D

- O Direct3D 12 e o WebGL calculam luzes circulares e cônicas por pixel nos sprites iluminados. Cada camada de ordenação recebe até oito fontes locais, além das globais.
- O WebGL mistura transparências de sprites iluminados em luz linear quando há suporte a alvos de ponto flutuante. A correção reduz o escurecimento nas bordas e nos reflexos.
- O Inspetor permite ajustar alcance, raio interno, abertura, queda de intensidade e camadas. No Windows, a edição também está disponível no painel de efeitos e em prefabs. A vista Cena mostra o alcance da luz selecionada no Windows e na Web.
- O componente C# `Light2D` controla fontes globais e locais. No exemplo **Luzes do Cais**, a tecla **3** controla a luz do mastro.

### Editor

- Na vista Cena, alinhe os objetos à grade por eixo ou preserve as distâncias do grupo. O alinhamento usa coordenadas mundiais e pode ser desfeito em uma operação.
- O Windows ganhou ajustes de translação, rotação e escala, modos de encaixe incremental e absoluto e encaixe de vértices para caixas, planos e cristais.

### Importação da Unity

- A importação reconhece Spot e Point da URP 2D no estilo 0. A leitura das camadas aceita a terminação `i` do bloco hexadecimal gravado pela Unity.
- Campos de texto C# em cenas e prefabs preservam blocos YAML literais e dobrados, com controle das quebras de linha finais.

## 0.14.0

### Migração de projetos da Unity

- O Hub do Windows reconhece a raiz e a pasta Assets de um projeto da Unity. Mostra a versão de origem e orienta a importação sem registrar a origem como projeto da Somnium.
- A prévia mostra níveis de qualidade, pipeline padrão, substituições e referências ausentes. O relatório distingue uma configuração ausente de uma referência inválida.
- Novos lotes reconhecem cenas e prefabs renomeados com o mesmo GUID e conteúdo. A cópia explícita continua disponível. Alterações de conteúdo exigem nova conversão.
- Campos C# ocultos e renomeados conservam os valores serializados. A importação lê inteiros e números de precisão dupla no tipo declarado. O limite de texto de campos C# passou a 65.536 unidades UTF-16.

### Edição e imagem

- O perfil Unity é opcional no Windows e na Web. Ele reúne comandos de painéis, criação, visibilidade e seleção. A Web ganhou dez conjuntos locais por cena e acompanhamento da seleção com Shift+F.
- Luzes globais 2D iluminam sprites por camada de ordenação nos dois renderizadores. O importador reconhece a luz Global da URP e materiais de sprite compatíveis com o estilo 0. Há limites para outros estilos, luzes locais e máscaras.
- O exemplo Luzes do Cais demonstra duas camadas iluminadas e um fundo independente. O Inspetor Web permite ajustar tamanho e inversão de cada sprite sem alterar os filhos nem o colisor.
- O Direct3D 12 recebeu filtragem de sombras solares, conservação de energia no reflexo direto, redução de cintilação especular e controle de picos isolados no bloom. O filtro também pode atenuar fontes muito pequenas.
- A atualização incorpora o trabalho de terreno e mapas, faces visíveis, importação de eixos de entrada, eventos de botões, FBX e integração com o VS Code.

## 0.13.0

### Física e componentes

- A Bancada de torque reúne três rotores para comparar impulso angular, frenagem e interpolação. Os corpos 2D e 3D aceitam torque, travas de giro e ajustes de centro de massa e inércia. O desenho interpolado preserva a pose do passo físico.
- O Inspetor separa o corpo rígido do colisor e mostra os ajustes disponíveis conforme o tipo de corpo e a forma. Em 2D, **Simulado** suspende a participação no mundo físico. **Massa automática** usa a densidade e a área escalada do colisor.
- A importação reconhece mais propriedades de corpos rígidos. Contatos usam formas alinhadas aos eixos e a resolução de impactos e juntas ainda não gera torque de atrito.

### Câmeras e autoria

- O botão direito orbita na vista ortográfica 3D, mantém o deslocamento em 2D e permite voo na vista em perspectiva. O foco da órbita persiste entre sessões. No Windows, **Shift + F** acompanha a seleção durante a edição ou a simulação.
- O Inspetor de câmera reúne a projeção, o eixo do campo de visão, o tamanho ortográfico, os cortes, a pilha de sobreposições e os efeitos. A captura de câmera no Windows grava um PNG sem a interface do jogo.
- O histórico recupera a seleção múltipla e o objeto ativo. O Hub ganhou filtros e etiquetas para organizar os projetos.

### Scripts e eventos

- Os eventos persistentes têm chamadas dinâmicas e argumentos fixos. É possível duplicar e copiar chamadas, alterar o estado em grupo e testar os mesmos vínculos no Player. O importador Windows recupera chamadas locais compatíveis de campos de scripts.
- O editor Windows abre scripts no VS Code e acompanha as alterações. O catálogo reconhece AddComponentMenu, RequireComponent e DisallowMultipleComponent. Campos de texto aceitam TextArea, Multiline e espaçamento no Inspetor.
- O pacote de exemplos inclui o projeto **Eventos no Inspetor** e o código C# da Bancada de torque.

## 0.12.0

### Editor e Hub

- O Hub e o editor receberam ajustes de contraste, espaçamento, abas, menus e ícones. A edição Web também tem novos estilos nas barras e nos painéis.
- A busca rápida **Ctrl+K** encontra objetos, arquivos, comandos e componentes. A prévia mostra o caminho completo. **Ctrl+Enter** localiza um resultado sem abri-lo.
- O seletor do Inspetor permite pesquisar objetos, materiais, modelos, áudio e texturas. **Localizar referências na cena** lista os objetos que usam o item e permite selecionar os resultados filtrados de uma só vez.
- O Inspetor ganhou filtro de componentes, histórico de seleção e modo de depuração para consultar campos serializados. O painel Projeto guarda pesquisas favoritas.
- O gerenciador de layouts mostra prévias e permite salvar uma disposição para a inicialização. Duplo clique na aba ou **Shift+Espaço** amplia o painel.
- A vista Cena alterna entre o plano XY e o enquadramento 3D anterior. Em 3D ortográfico, o botão direito orbita em torno do pivô. **Ctrl+B** abre os favoritos de câmera. A vista Jogo permite comparar proporções e guardar formatos pessoais sem alterar a resolução de exportação.
- Na Hierarquia, **F2** renomeia em lote com prévia. Há conjuntos de seleção, pai padrão, criação de pai vazio, colagem como filho e retorno à raiz. Duplicar conserva a cópia anterior. Desfazer e refazer uma edição recupera a seleção múltipla.
- No Windows, importar o mesmo lote da Unity novamente permite localizar os itens já editados ou criar outra cópia. O modelo URP com luz 2D ativa abre no modo 2D.
- **Ctrl+P** inicia ou encerra a partida, **Ctrl+Shift+P** pausa e **Ctrl+Alt+P** avança um quadro em pausa.
- Ao parar a prévia, o editor restaura a aba e o painel que estavam em uso antes da partida. Uma falha de compilação preserva a área de trabalho.

### Programação e física

- O C# inclui `RectInt`, `BoundsInt`, eventos, mensagens entre objetos, reutilização com `ObjectPool` e operações de transformação em lote. Os modelos **Interruptor** e **Luz por sinal** demonstram a comunicação entre componentes.
- Os scripts têm consultas de caixas e cápsulas, medição de distância, filtros de colisão, seleção por ponto e varredura de corpos. Há novos controles de movimento, filtros `ContactFilter2D` e consultas que reutilizam buffers. A edição de juntas volta a responder no primeiro clique após restaurar a janela. No Laboratório de impactos, **I** alterna a colisão na pista azul e uma linha indica a parada prevista.

## 0.11.0

### Skybox e iluminação

- O sol acompanha a rotação da luz direcional, inclusive em hierarquias animadas. O Windows usa Direct3D 12 e HLSL. A edição Web compartilha os cálculos do céu. A iluminação e as sombras seguem a mesma fonte.
- Cenas 3D vazias trazem Skybox procedural. O controle de ambiente permite escolher o sol, ajustar nuvens, bruma, diâmetro e exposição ou usar um panorama 360°. Cenas antigas mantêm seus fundos.
- O C# aceita `RenderSettings.sun`. A importação lê `m_Sun` e avisa quando substitui um material de céu pelo procedural.

### Editor e exemplos

- A barra da vista Cena reúne as ações de iluminação. A Hierarquia mostra guias e ícones por tipo. O Inspetor agrupa as propriedades de objeto e componente e identifica os eixos por cor. O painel Projeto oferece favoritos, escopo de pesquisa e navegação pelas pastas.
- Em **Aprender**, o novo estudo [Farol da Enseada](docs/Skybox-Windows.md) demonstra o ciclo solar com C#, do amanhecer às balizas noturnas. O pacote de exemplos inclui o projeto e o jogo HTML para uso offline.

## 0.10.0

### Gradação de cor

- Os volumes aceitam Lift, Gamma e Gain em perfis URP e HDRP. As três rodas de cor têm controles RGB e de intensidade, herança por vetor e suporte no C# e no shader compartilhado pelos dois renderizadores.
- Abra **Cinema âmbar** nas predefinições de volumes ou pressione **T** nas cenas 2 e 3 do Laboratório de luz. Combine com **H** para avaliar a exposição e com **V** para comparar com o volume desligado.
- A biblioteca Direct3D 12 preserva a interface das versões anteriores. Projetos antigos mantêm o resultado original sem ativar a nova curva.

### Compatibilidade

- O importador de Shader Graph calcula Step, Smoothstep, Power, Fraction, Remap, Dot Product e Length em constantes e propriedades. Expressões inválidas e combinações incompatíveis com texturas geram diagnóstico.
- `MaterialPropertyBlock` aceita matrizes, vetores e listas de valores com leitura por nome ou ID e cópia ao enviar para o renderizador. As propriedades personalizadas ficam disponíveis para os scripts.

## 0.9.0

### Modelos jogáveis

- **Jardim das Marés** traz plataformas em 2D, coleta, dois pontos de retorno e um panorama em camadas. **Mirante do Sol** usa dois relógios interligados para abrir uma ponte em primeira pessoa. Os dois jogos incluem scripts C#, arte editável, textos em português e inglês e guias de modificação.
- No assistente do Hub, compare quatro estilos em cada um dos oito jogos. F5 abre uma partida temporária com o estilo escolhido. Crie uma cópia para trabalhar no editor e personalize o volume de cada cena.
- O pacote Exemplos inclui uma galeria offline com comparação deslizante. O estilo escolhido acompanha o jogo HTML e a cópia editável. Os sete jogos com scripts incluem um projeto para IDE com as respectivas fontes C#.
- Ao fechar uma partida no Windows, o editor agora encerra a sessão antes de liberar a saída de áudio. Isso evita uma falha ao perder o foco durante o fechamento.

### Câmera, volumes e scripts

- Na Web, salve, restaure e remova a vista inicial da Cena. O editor lê o enquadramento dos projetos e mantém a câmera da partida independente.
- Use o Inspetor da Web para adicionar, editar ou remover volumes. O histórico inclui as predefinições, o peso do volume e as substituições por parâmetro.
- A distorção aceita centro, escala e intensidade por eixo. O brilho aceita cor e o grão responde à luminosidade. Os parâmetros passam por C#, importação de perfis e renderização nativa e Web.

## 0.8.0

### Composição de câmeras e efeitos

- Organize até oito câmeras Overlay em cada Base nos Inspetores do Windows e da Web. A pilha mantém as máscaras, a ordem, o estado de cada lente e a escolha de limpar a profundidade. O depurador de quadros identifica as chamadas por câmera.
- Adicione até quatro passes de tela por grafo depois dos volumes e antes da interface. Os jogos exportados preservam os materiais usados pelos passes. Os scripts da Somnium podem mudar a ordem, a força e a ativação em tempo de execução.
- Pressione **4** no Laboratório de luz para testar a nova cena **Órbita de âmbar**. Use **X**, **Z**, **G**, **N** e **I** para comparar câmeras e efeitos.

### Importação e scripts

- Importe referências de câmeras URP, subgrafos aninhados e um subconjunto dos grafos URP Fullscreen. Associe os materiais de tela à Base pelo Inspetor. A conversão recusa nós não reconhecidos e não executa código externo.
- A API C# oferece a lista de câmeras da Base, matrizes de câmera, planos de visibilidade, 157 nomes de cores e conversões de cor ampliadas.
- A definição de `Color.yellow` passa a ser `#ffeb04`. Para o amarelo puro, use `new Color(1f, 1f, 0f)`. O formato hexadecimal de `ToString()` permanece disponível nos jogos atuais.
- Corrigida a posição de uma câmera depois de trocar o pai por script no Player Web. A navegação livre da aba Cena funciona de forma independente da câmera do jogo.

## 0.7.0

### Câmera do editor

- Segure o botão direito na vista 3D para olhar em qualquer direção sem parar na borda da tela. Mova-se com WASD, suba com E e desça com Q. Use a roda para mudar a velocidade e pressione Shift durante o voo para acelerar.
- Ajuste a velocidade, a suavização do deslocamento, o impulso do Shift, a sensibilidade e a inversão vertical em **Câmera → Navegação livre** no Windows. O editor grava essas escolhas localmente e devolve o ponteiro ao encerrar o voo.
- A vista Web solicita captura contínua do ponteiro. Se o navegador recusar, o arraste comum continua disponível.

### Gráficos e programação

- Ajuste os planos de corte, o fundo, as sombras, o FXAA, a origem e as camadas de volumes por câmera. A importação lê esses dados nas câmeras compatíveis de URP e HDRP.
- Vincule um volume a um objeto. A forma acompanha a transformação e a ativação do objeto. Use a matriz de mistura RGB e a tonalização de sombras e realces em **Volumes e pós-processamento**.
- Ao copiar, duplicar ou excluir uma árvore de objetos, os volumes vinculados acompanham os seus donos. Desfazer restaura o conjunto. Cenas aditivas preservam os volumes e liberam suas vagas ao sair.
- Controle dez efeitos pelo C# com `Volume`, `VolumeProfile`, parâmetros e estados de substituição. Há suporte a `RenderSettings`, `Light`, `GeometryUtility`, `LayerMask`, propriedades de `Renderer` e blocos de material por instância.
- Converta mais grafos em texto com transformações de UV, expressões constantes, normais e canais de mapas de superfície. A Somnium ainda exige adaptação de passes personalizados, subgrafos e efeitos incompatíveis.
- No **Laboratório de luz**, compare cor com C, emissão com M, peso do volume com V e exposição com H.

## 0.6.0

### Hub para Windows

- Crie uma cópia em pasta ou arquivo portátil com **Novo projeto**. A tela mostra o destino e sinaliza conflitos antes de gravar.
- Localize projetos na grade ou na lista, combine favoritos e filtros e procure etiquetas com `#`.
- Adicione projetos existentes, duplique a última versão salva, renomeie o título e escolha uma instalação local para abrir um projeto fechado.
- Escolha um dos seis estudos em **Aprender**. O editor abre a cópia com a aula correspondente.
- Use **Remover da lista** para ocultar um cartão. **Mover para a lixeira** permite restaurar o conteúdo posteriormente. Para excluir em definitivo, confirme o título na lixeira.

### Editor para Windows

- A Hierarquia permite ordenar irmãos, mover seleções entre pais e isolar ramos, com guias visuais e navegação pelo teclado.
- O painel Projeto oferece duas visualizações, miniaturas escaláveis, favoritos de pesquisa, histórico e filtros de tipo. O layout guarda as preferências.
- O seletor de componentes reúne categorias, recentes e favoritos. A pesquisa reconhece sinônimos de APIs familiares. O Inspetor separa as propriedades de corpo e colisor.
- O painel Tutoriais oferece três grupos de aulas e miniaturas dos estudos. O menu superior usa o tema escuro.

### Atualizar uma instalação

Extraia a distribuição em uma pasta própria. Preserve a instalação anterior se precisar comparar versões. A biblioteca usa o mesmo perfil local. Projetos portáteis e pastas com `Projeto.somnium.json` podem ser registrados com **Adicionar**. O guia do [Hub](docs/Hub-Windows.md) descreve armazenamento, restauração e atalhos.

O Hub organiza instalações locais. O gerenciamento de versões não baixa executáveis da internet. A compatibilidade com a Unity é parcial e os limites estão no [guia de recursos](docs/Recursos-e-limites-Windows.md).

## 0.5.1

O Hub e o editor passaram a abrir em processos independentes. Cada projeto tem sua própria janela. Abrir o mesmo projeto novamente ativa a janela existente e fechar o Hub mantém os editores em execução.

## 0.5.0

A distribuição para Windows recebeu multiplayer em rede local, colisão contínua opcional, novos estudos de iluminação e ferramentas de conversão de scripts, materiais e perfis de volume.
