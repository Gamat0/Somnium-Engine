# Editor e componentes

Cada projeto guarda uma ou mais cenas. Uma cena contém objetos. Cada objeto combina propriedades básicas e componentes opcionais. Um retângulo com Aparência é visível. Com Física e colisão, ele bloqueia o jogador. Com Sensor ativado, ele informa o contato e deixa passar.

## Hub e biblioteca

No [aplicativo Windows](Windows.md), abra **Meus projetos** no Hub ou pressione **Ctrl + O**. Cada projeto abre em uma janela separada. Se o projeto já estiver aberto, a Somnium traz o editor correspondente para a frente. Para exibir o Hub sem fechar o projeto, escolha **Arquivo → Abrir Hub**.

Na edição Web, o Hub e o editor usam a mesma aba. A biblioteca da Web oferece as seguintes opções.

- **Novo projeto** abre os modelos. As cenas 2D e 3D incluem uma câmera. A cena 3D também recebe uma luz direcional. Você pode [testar e personalizar os oito jogos](Modelos-e-estilos.md) antes de criar uma cópia.
- **Importar** lê um arquivo .somnium ou JSON válido e cria uma cópia com outro identificador. O original permanece onde estava. Isso também serve para recuperar backups.
- Clique no cartão para abrir. A estrela marca um favorito. O menu de três pontos permite duplicar, exportar e arquivar. **Arquivados** permite restaurar. O arquivo continua no disco.
- Em **… → Editar etiquetas**, separe até cinco nomes por vírgula ou ponto e vírgula. Cada nome pode ter até 24 caracteres. Clique em uma sugestão para reutilizá-la. Salve o campo vazio para remover todas. As etiquetas ficam no navegador e acompanham o projeto ao arquivar e restaurar. Uma cópia ou um arquivo exportado não leva as etiquetas.
- Clique em uma etiqueta na lista ou na grade para filtrar pelo nome exato. O botão **+N** mostra as demais etiquetas do projeto. A barra lateral traz as mais usadas da seção atual e o total de projetos de cada uma. Em telas estreitas, use **Filtrar** para acessar a lista completa ou **Sem etiquetas**.
- Combine a estrela da barra de busca com **Filtrar → 2D** ou **3D**, uma etiqueta e a pesquisa. Por exemplo, digite `#acao` para buscar etiquetas que começam com “Ação”. Use **×** para retirar um critério ou **Limpar tudo** para remover todos, mantendo a exibição e a ordenação.
- Pressione **Ctrl + K** para buscar. Use **↓** para percorrer os resultados e **Enter** para abrir. Alterne entre lista e grade e ordene por nome ou data. Em **Preferências**, confira o local dos projetos. O salvamento automático após 10 segundos sem editar começa desligado.
- Se outra aba gravar alterações antes de você, a edição atual permanece aberta. O salvamento automático mostra o conflito. Ao salvar manualmente, você pode continuar editando ou escolher **Salvar cópia e voltar ao Hub**. Dê um nome à cópia para distinguir os dois projetos. Se os nomes coincidirem, localize o identificador curto no Hub.

## Áreas do editor

| Área | Operações |
| --- | --- |
| Barra superior | Abrir o Hub, salvar, desfazer, refazer, jogar, pausar, avançar um passo, abrir o manual, configurar e exportar |
| Hierarquia | Buscar e selecionar objetos, desativar, bloquear a seleção pelo mouse, adicionar, duplicar e excluir |
| Cena | Explorar a composição e transformar os objetos |
| Jogo | Ver o enquadramento da câmera principal, ajustar a interface por arraste e jogar com F5 |
| Inspetor | Editar o objeto ou o ambiente. Clique no nome da cena ou no globo para ver o ambiente |
| Painel inferior | Projeto, Console, Animação, C# e Desempenho |
| Rodapé | Última mensagem, verificação do projeto, estado da gravação e versão |

Arraste uma divisória para ajustar o tamanho ou uma aba para agrupá-la ou dividir o painel. Clique duas vezes na aba para maximizar ou restaurar. Consulte [Área de trabalho](Area-de-trabalho.md) para salvar uma disposição e comparar Cena e Jogo. No modo Jogar, as ferramentas de edição ficam bloqueadas.

## Alinhar e distribuir objetos

Na Hierarquia, selecione objetos desbloqueados com **Ctrl + clique**. Eles devem estar na raiz da cena ou ter o mesmo pai. No menu **Editar** ou com o botão direito sobre a seleção, use uma das ferramentas.

- **Alinhar ao último selecionado** iguala a coordenada dos pivôs no eixo escolhido. Selecione por último o objeto que servirá de referência.
- **Distribuir igualmente** mantém os dois extremos e espaça os pivôs intermediários. Selecione pelo menos três objetos. Por exemplo, em X, as posições 0, 2 e 10 viram 0, 5 e 10.

Em 2D, escolha X ou Y. Em 3D, também é possível usar Z. Uma única ação de **Ctrl + Z** restaura o grupo inteiro.

## Movimentação e atalhos

| Ação | Controle |
| --- | --- |
| Abrir o guia da área de trabalho | F1 |
| Busca global | Ctrl + K |
| Maximizar ou restaurar painel | Shift + Espaço |
| Salvar | Ctrl + S |
| Criar um script para a seleção | Ctrl + Shift + N |
| Compilar na aba C# | Ctrl + Enter |
| Desfazer e refazer | Ctrl + Z e Ctrl + Y ou Ctrl + Shift + Z |
| Adicionar objeto | Ctrl + Shift + A ou o sinal de mais da Hierarquia |
| Duplicar ou apagar | Ctrl + D ou Delete |
| Mover a vista, mover objeto, girar ou escalar | Q, W, E ou R |
| Enquadrar seleção e definir pivô | F ou clique duplo no item da Hierarquia |
| Aproximar ou afastar | Roda do mouse com o botão direito solto ou Alt + arraste com o direito |
| Deslocar vista | Arraste com o botão central, ou pressione Q e arraste com o esquerdo |
| Orbitar o pivô em 3D | Alt + arraste com o botão esquerdo |
| Orbitar em 3D ortográfico | Arraste com o botão direito. Use F para enquadrar a seleção e definir o pivô |
| Olhar ao redor em perspectiva | Arraste com o botão direito |
| Voar em perspectiva | Segure o botão direito e use WASD, Q para descer ou E para subir |
| Ajustar a velocidade | Durante o voo use a roda para ajustar a base e Shift para triplicá-la |
| Alinhar a vista | Pontas do gizmo ou menu de seis vistas abaixo dele |
| Alternar perspectiva e ortográfica | Cubo central do gizmo ou nome da vista |
| Pintar blocos | Selecione um mapa e pressione B |
| Jogar e parar | F5. Esc solta o mouse. Com o mouse livre, Esc encerra o teste |
| Pausar e continuar | P ou botão de pausa |
| Avançar um passo | Botão à direita de Pausar, durante o teste |
| Exportar | Ctrl + B |

As teclas de edição atuam fora dos campos de texto. No editor de código, Ctrl + Z e Ctrl + Y editam o texto. Clique na área da cena para usar o histórico do projeto. A opção de encaixe usa inicialmente 0,5 unidade para deslocamentos, rotação em 15° e escala em 0,1.

## Coordenadas e hierarquia

O eixo X cresce para a direita e Y para cima. Em 2D, o desenho fica no plano XY. Uma câmera em Z positivo olha na direção de Z negativo. Use valores de Z diferentes para separar fundo, cenário e personagem. A colisão 2D ignora Z.

Em 3D, o chão ocupa XZ. A frente padrão é −Z. Os ângulos do inspetor usam graus, na ordem YXZ. Escala 1 dá a dimensão original. Uma unidade é uma unidade do mundo, independente de pixels.

O campo Pai faz posição, rotação e escala passarem a ser locais. É útil para partes visuais, como os olhos do Guardião. Ao escolher um pai pelo campo, os números locais são conservados e a posição na tela pode mudar. Ao arrastar na Hierarquia, o editor tenta conservar a posição no mundo. Hierarquias circulares são recusadas. Coloque colisores, controladores, agentes e mapas sólidos na raiz. A simulação usa coordenadas mundiais.

O olho oculta temporariamente o objeto e os descendentes na Cena. O botão de ativação da linha e a caixa ao lado do nome no Inspetor controlam se ele participa do jogo. O cadeado impede selecionar e arrastar na área da cena. A hierarquia continua dando acesso às propriedades. Ctrl + D duplica a árvore e religa suas referências internas. Ao apagar um alvo, confira os comportamentos associados.

## Criar uma fase e mudar de cena

1. Em Cenas, clique em Nova cena, escolha 2D ou 3D e dê um nome. Clique duas vezes em um cartão para abrir.
2. Use o botão da casa para tornar a cena atual a inicial ou escolha outra em Configurar projeto.
3. Na primeira cena, crie um Botão. Em Eventos, escolha **Ao clicar**, **Trocar de cena** e a cena de destino.
4. Pressione F5 e clique no botão. O destino é carregado com seus próprios objetos. A pontuação, a vida e as variáveis da partida continuam. Reiniciar volta ao início da sessão e limpa esses valores.

O editor testa a cena aberta. O jogo exportado começa na cena inicial do projeto. Defina uma câmera ativa em cada cena. Sempre teste também a exportação.

## Imagem, iluminação e câmera

**Aparência** permite trocar forma, cor, textura, emissão, rugosidade, resposta metálica, opacidade e sombras. Materiais com Sem luz usam sua cor direta. Sprites e texto também são independentes da luz. Para um objeto 2D que receba iluminação, use Retângulo com Sem luz desligado e uma luz em Z positivo.

**Materiais** guardam acabamentos para reutilizar em várias malhas. Use o sinal de mais em Aparência e arraste um item da pasta **Materiais** para outro objeto. Confira o capítulo [Materiais](Materiais.md) antes de alterar todas as cópias.

**Sprites** aceitam imagens e folhas com linhas e colunas de quadros de tamanho uniforme. Use **Aparência → Editar quadros** para escolher o intervalo, a velocidade, o modo de repetição e o quadro de prévia. Consulte [Folhas de sprites](Sprites.md). Para uma imagem de 256 × 64 com quatro quadros, use 4 e ajuste a escala do sprite para 1 × 1. Para uma imagem única de 256 × 64, use escala 4 × 1 para preservar a proporção.

**Luz** aceita ponto, direcional, refletor e ambiente. A direcional aponta da posição do objeto para a origem. O refletor acompanha a rotação. A cena fornece iluminação hemisférica ajustável. Ative sombras no projeto e na luz. A malha precisa projetar sombra. Em caso de lentidão, reduza primeiro as luzes com sombras.

**Câmera** oferece projeção ortográfica ou em perspectiva. Tamanho ortográfico mede a altura visível. Ângulo mede o campo vertical de visão em graus. Para seguir um objeto, escolha Seguir e ajuste Deslocamento. A suavização é exponencial. Zero faz a posição acompanhar imediatamente. Em primeira pessoa, o controle assume a câmera principal.

**Terreno** gera uma superfície visual pela semente. Aumente X e Z para alargar, Y e Altura para aumentar o relevo. Divisões vai de 2 a 128. Use caixas auxiliares para colisão. A malha gerada é visual e o motor físico trata formas simples.

## Recursos e prefabs

Arraste arquivos do computador para o editor ou clique em **Recursos → Importar**. Para usar um item, clique duas vezes, arraste para a cena ou escolha-o no campo Recurso do componente. Em Reimportar, escolha outro arquivo da mesma categoria. O identificador interno é preservado.

| Categoria | Formatos e comportamento |
| --- | --- |
| Imagem | PNG, JPEG, WebP e GIF. Para controlar a animação, use a folha de sprites |
| Som | WAV, MP3, OGG, M4A e WebM de áudio. O decodificador disponível depende do navegador |
| Modelo | GLB 2 com buffers e texturas embutidos. Exporte sem Draco, Meshopt e KTX2. O primeiro clipe de animação toca automaticamente. Digite o nome de outro clipe para escolhê-lo |
| Script C# | Arquivo .cs em UTF-8, até 250 mil caracteres. A aba C# também exporta um projeto de IDE em ZIP |
| Compatibilidade | Janela → Lua (compatibilidade) abre o código de objetos antigos e importa .lua ou .txt |

O projeto contém uma cópia dos recursos. Alterar o arquivo no disco só afeta a cena após reimportar. Use arquivos de até 32 MiB. A gravação completa tem limite de 96 MiB, incluindo a expansão de imagens e sons para texto.

**Prefab** é um modelo reutilizável. Selecione a raiz do grupo e clique no ícone de pacote com mais ao lado do nome do objeto. Abra Prefabs, escolha o modelo e clique em Inserir ou arraste-o para a vista. O vínculo permite aplicar mudanças ao modelo e reverter uma instância. Uma variante independente ganha outra definição. Revise destinos externos antes de atualizar várias cópias. Veja o capítulo [Prefabs](Prefabs.md).

## Física e jogador

| Propriedade | Interpretação |
| --- | --- |
| Estático | Fica parado e bloqueia corpos dinâmicos |
| Dinâmico | Integra velocidade, pode receber gravidade e responde a colisões |
| Cinemático | Integra a velocidade definida pelo jogo. Seu movimento é imposto |
| Caixa | Os eixos locais acompanham a rotação do objeto. Em 2D, gire em Z |
| Círculo ou esfera | Raio igual à metade da menor dimensão efetiva no plano ou no espaço |
| Tamanho | Multiplica a escala do objeto em cada eixo |
| Deslocamento | Soma um deslocamento em unidades do mundo ao centro |
| Massa | Afeta a divisão do impulso entre corpos dinâmicos |
| Gravidade | Multiplicador da gravidade da cena. Use 0 na visão superior e 1 na plataforma |
| Restituição | De 0 para impacto sem rebote até 1 para rebote elástico idealizado |
| Sensor | Registra entrada e saída sem empurrar |
| Camada e máscara | Bits de 1 a 65535. Cada máscara precisa incluir a camada do outro objeto |

Para separar dois grupos, use Camada 1 e Máscara 2 no primeiro e Camada 2 e Máscara 1 no segundo. O botão de mostrar colisores exibe linhas verdes para sólidos e amarelas para sensores. A caixa ciano delimita o desenho selecionado.

**Controle do jogador** fornece visão superior e plataforma em 2D. Em 3D, escolha Caminhar, Voar ou Primeira pessoa. O objeto Jogador já recebe um corpo dinâmico. No 3D, acrescente um Chão para o personagem pousar. Deixe um único controlador ativo por cena para que o alvo Jogador seja inequívoco.

| Controle padrão | Ação |
| --- | --- |
| WASD ou setas | Movimento |
| Espaço | Salto ou subida em voo |
| Shift esquerdo | Descer em voo |
| E ou Enter | Interagir |
| F ou botão esquerdo | Disparar, quando usado pelo jogo |
| Arrastar com o botão direito ou J, L, I, K | Olhar em primeira pessoa |

No modo Primeira pessoa, a imagem do personagem fica oculta durante a partida. Altura dos olhos é relativa ao centro do corpo. E usa o primeiro colisor na mira até três unidades. Nos outros modos E escolhe o objeto interativo mais próximo em até duas unidades no plano de jogo.

Configure as teclas em **Configurar projeto → Controles**. Use códigos físicos separados por vírgulas. O primeiro controle conectado segue o mapeamento padrão do navegador. O direcional ou analógico esquerdo move, os botões 0, 1 e 2 correspondem a pular, interagir e disparar. Em primeira pessoa o analógico direito orienta a câmera. Em telas sensíveis ao toque, o direcional e os botões aparecem quando a cena tem um jogador. Em primeira pessoa, arraste a imagem para mirar.

## Programar o comportamento de um objeto

Selecione um objeto e use **Adicionar componente → Novo script C#**. A classe é criada no projeto e a instância fica ligada ao objeto. Edite o arquivo na aba C#. Ao compilar, os campos públicos compatíveis aparecem no Inspetor. Você pode arrastar o mesmo arquivo para outro objeto e atribuir outros valores.

Para compartilhar código com o Visual Studio ou VS Code, use **Exportar projeto C#** na barra da aba C#. Reimporte o ZIP em **Atualizar scripts** e confira a comparação. Os capítulos [Scripts em C#](CSharp.md) e [Usar uma IDE](IDE.md) trazem exemplos.

## Idiomas e qualidade da partida

Em **Configurar projeto → Idiomas**, adicione uma chave como `placar` e escreva `Estrelas {score} / 3` na coluna padrão. Preencha o código `en` e clique em **Idioma**. Escreva `Stars {score} / 3` nessa coluna. Na cena, use `@placar` no campo Texto de um rótulo. Células em branco recorrem ao primeiro idioma. Para começar um texto com @ literal, use `@@`.

Pressione P durante uma partida para testar o idioma. Em um jogo exportado também é possível ajustar volume e qualidade da imagem. O modo Automática reduz a resolução interna quando detecta um renderizador por software. Desempenho limita a área de desenho ao equivalente a 640 × 360 pixels e Alta resolução usa a densidade do dispositivo até 2×. A interface mantém a definição da tela. As preferências do teste são independentes das do jogo exportado.

Para personalizar os textos do Player, use chaves como `somnium-paused`, `somnium-resume` e `somnium-restart`. A lista está em `engine/locale.ts`. Os textos internos têm versões em português, inglês e espanhol. Idiomas adicionais usam inglês até você preencher essas chaves.

## Construção com blocos

Crie um Mapa de blocos em uma cena 2D. Escolha a cor no rodapé da vista. Arraste com o botão esquerdo para pintar. Mantenha Shift ou use o botão direito para apagar. O campo Célula controla o tamanho de cada quadrado. Escolha W para voltar ao movimento. Ative Sólido para ligar colisão. No modo sólido, deixe o mapa sem rotação e parado durante a partida. Linhas de blocos vizinhos viram caixas maiores.

## Lógica visual

Em Adicionar componente, escolha Eventos. As regras são avaliadas na ordem da lista para o mesmo evento. Para somar pontos e remover uma moeda, adicione duas regras Ao tocar, uma para cada ação. Filtre pela tag player. Marque Uma vez para contar apenas o primeiro contato.

| Quando | Parâmetro |
| --- | --- |
| Ao iniciar | Primeira ativação da instância |
| Ao tocar ou separar | Nome ou tag do outro colisor. Em branco aceita qualquer um |
| Ao interagir | Comando use dirigido ao objeto |
| Ao clicar | Clique na malha visível ou no botão |
| Ao pressionar | Ação configurada ou código como KeyT |
| A cada intervalo | Tempo em segundos desde a criação da instância |
| Pontos ≥ | Limiar. Use Uma vez para evitar repetição a cada passo |

As ações incluem mostrar texto, somar pontos, vencer, perder, reiniciar, trocar de cena, criar prefab, tocar áudio, animar, ativar, desativar, inverter, destruir, definir variável, causar dano, deslocar, definir velocidade e mudar cor. Use `1,0,0` para um vetor, `#ff9944` para uma cor e `chaves=2` para uma variável numérica. Movimentos são relativos. Velocidades substituem o valor anterior.

## Animação, partículas, som e interface

**Animação** trabalha com valores absolutos. Consulte [Animação e linha do tempo](Animacao.md) para conhecer os atalhos. Selecione um objeto, abra Animação e crie o componente. Escolha Posição Y e grave um quadro em 0 s. Leve o marcador a 1 s e grave outro. Mude o valor da segunda linha para 2. Escolha Suave na primeira linha. Ajuste Duração para 1, marque Repetir e Ida e volta. Use Reproduzir prévia e depois Voltar ao estado original. Desative Ao iniciar para disparar por uma regra Animar. Evite animar uma posição em que a física já está escrevendo.

**Partículas** usam cor inicial e final, quantidade, tamanho, vida, dispersão, velocidade e gravidade. Os pontos são locais ao objeto. Duplicar uma fonte cria outro emissor.

**Áudio** toca um recurso importado ou um efeito sintetizado curto. A repetição é aplicada ao arquivo importado. Volume local é multiplicado pelo volume geral. Espacial calcula volume e panorama a partir da posição do jogador ou da câmera. Clique no jogo para liberar o áudio se o navegador exigir interação.

**Interface** permite rótulo, botão, barra e imagem. Posicione o centro e ajuste as dimensões em porcentagens do quadro. A origem da interface é o canto superior esquerdo. Confira na aba Jogo. O texto aceita `{score}`, `{health}`, `{time}` e variáveis numéricas como `{energia}`. Em uma barra o resultado do texto indica o percentual de 0 a 100.

**Navegação** move um agente até o alvo em uma grade de quatro vizinhos. Sem alvo explícito, procura o jogador. Ajuste alcance, tamanho de célula e distância de parada. Adicione um corpo dinâmico para colisões. Use corredores mais largos que o agente. A busca considera obstáculos estáticos ou cinemáticos e calcula outra direção a cada oito passos.

**Extensão** permite escolher comportamentos compilados na engine. Para começar sem escrever código, use Patrulha com Alcance X igual a 2 e Período igual a 4. Há também Giro contínuo e Satélite. Consulte o capítulo de extensões para adicionar um comportamento próprio.

## Diagnóstico

**Verificar** examina a estrutura, as referências, a compilação C# e a sintaxe dos scripts Lua de compatibilidade. O Console registra as mensagens da sessão. A aba C# mostra arquivo, linha e coluna dos erros. Uma exceção durante o jogo desativa a instância que falhou. Pare o teste, corrija o código e inicie outra partida.

**Desempenho** mostra amostras do jogo. FPS mede a apresentação. CPU/quadro inclui a preparação dos desenhos, sem esperar a GPU concluir. Simulação mede o laço fixo. Passos perdidos registra o tempo descartado após travamentos longos. Compare o mesmo projeto, enquadramento e tamanho de janela ao mudar uma configuração.
