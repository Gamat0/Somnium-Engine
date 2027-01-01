# Física e navegação no Windows

Selecione um objeto raiz e abra **Física e navegação** no editor com o jogo parado. A janela usa o renderizador Direct3D 12 da Somnium para mostrar a cena e desenha sobre ela os volumes de colisão, os limites de navegação e o trajeto obtido no núcleo da engine.

## Configurar um corpo

1. Em **Corpo**, escolha **Caixa estática**, **Corpo dinâmico com gravidade** ou **Zona de gatilho**. Se a seleção for um filho, use **Selecionar raiz**. A Somnium só admite colisores, agentes e controle de jogador em objetos raiz.
2. Em **Movimento**, escolha como o objeto se desloca. O corpo estático permanece parado. O cinemático segue a velocidade definida, sem receber gravidade ou impulsos. O dinâmico responde à gravidade, massa e colisões.
3. Escolha **Caixa**, **Esfera** ou **Cápsula**. Para uma superfície estática em 3D, também é possível [usar a malha do objeto](Editar-Colisores-de-Malha-Windows.md). Para testar o eixo da cápsula, o atrito e a colisão contínua, veja o [guia de física avançada](Fisica-Avancada-Windows.md). Em uma cena 2D, a forma redonda é um círculo. **Gatilho** detecta os contatos e permite a passagem de outros corpos.
4. Ajuste o volume pelas alças ou pelos campos numéricos. O centro branco muda o deslocamento do colisor em unidades da cena. As alças amarelas mudam as dimensões. A escala do objeto multiplica as dimensões. O menor diâmetro resultante determina o raio das formas redondas. Caixas, cápsulas e centros acompanham a orientação do objeto. Em 2D vale o giro em Z. Em 3D, alterne entre frente e topo para editar eixos vistos de perfil. O centro usa unidades físicas locais, sem multiplicar novamente a escala.
5. A gravidade vertical da cena multiplica o fator de gravidade de cada corpo dinâmico. A restituição vai de zero a um. Para uma queda simples, use gravidade da cena negativa, fator de gravidade 1 e um piso estático.
6. Clique em **Simular** e observe a altura e o número de contatos. **Passo** avança 1/60 s. **Parar** ou **Esc** descarta as posições da simulação e volta à edição.

A vista **Frente / XY** permite deslocar ou redimensionar os eixos X e Y. Em 3D, a vista **Topo / XZ** edita X e Z. Use a roda para aproximar e o botão central para deslocar a vista. **F** enquadra o objeto quando a prévia tem foco. Na câmera do jogo e na vista do editor, os volumes continuam visíveis e a edição ocorre pelos campos. Os modos ortográficos ocultam a névoa e a iluminação na prévia para facilitar a inspeção.

## Juntas, arrasto e travas

Abra **Ferramentas > Física e navegação > Juntas**. Escolha um corpo dinâmico e a ligação desejada.

| Junta | Resposta do corpo | Exemplo |
| --- | --- | --- |
| Fixa | Mantém o centro do colisor na âncora nos eixos livres | Plataforma presa a um elevador |
| Distância | Preserva o comprimento da haste | Pêndulo |
| Corda | Limita o comprimento máximo e permite folga | Gancho de exploração |
| Mola | Retorna ao comprimento de repouso conforme a rigidez e o amortecimento | Suspensão |
| Dobradiça | Mantém o pivô e restringe o giro a um eixo, com motor e batentes opcionais | Porta, alavanca ou pêndulo |

Escolha **Mundo** para fixar a âncora em uma coordenada da cena. Em uma [dobradiça](Dobradicas.md) conectada a outro corpo, a âncora usa as coordenadas locais do objeto de destino. Nas outras juntas, a âncora usa o deslocamento em relação ao centro do colisor de destino. Arraste o ponto azul nas vistas XY ou XZ. **Ajustar à posição atual** evita um salto ao iniciar. A opção **Colisão entre os corpos ligados** permite que os dois colisores toquem um no outro.

As travas de posição impedem o movimento linear nos eixos escolhidos. O arrasto reduz a velocidade do corpo ao longo do tempo. O atrito atua durante o contato e, com a regra padrão nos dois corpos, usa o maior coeficiente. Em 3D, defina um [atrito estático separado](Fisica-Avancada-Windows.md#como-combinar-superfícies) para mudar a resistência inicial.

Na [Oficina de luz e movimento](Oficina-de-luz-Windows.md), experimente o torque máximo do motor e a mola angular. Na vista Jogo, use **Stats → Física** para localizar as dobradiças e ver quantos pares estão em contato durante a partida.

### Testar o giro de uma caixa

Coloque uma caixa dinâmica acima de um piso estático, incline-a 25° em Z e deixe o giro inicial em zero. Mantenha a rotação livre e use **Simular**. Em queda livre, a gravidade acelera o centro de massa e a inclinação permanece igual. Quando uma quina atinge o chão, o impulso fora do centro faz a caixa girar. Observe **Giro atual** e use **Pausar → Passo** para ver a mudança de apoio. **Parar** restaura a pose da edição.

Uma queda plana e central pode terminar sem giro. Para manter um personagem 3D em pé, trave a rotação em X e Z com o tensor alinhado ao personagem. Para uma pá que pode atravessar outro objeto entre dois quadros, marque **Colisão contínua (CCD)**. O torque de impacto funciona também na detecção discreta.

Em **Corpo**, defina o giro inicial em graus por segundo. Para girar sobre um ponto fixo, trave a posição e mantenha o giro livre em Z. Com arrasto angular zero e 180°/s, avance 15 passos para conferir um quarto de segundo e 45° de rotação. A opção **Interpolar** suaviza a prévia durante a reprodução. **Pausar** mostra a pose física exata. Consulte o [guia de física avançada](Fisica-Avancada-Windows.md) para aplicar torque em C#.

## Camadas e máscaras

As camadas de colisão controlam a física. Para ocultar apenas o desenho pela câmera, use as camadas de renderização no Inspetor.

A aba **Camadas** apresenta os 16 bits do formato da engine. A primeira coluna de caixas indica os grupos aos quais o corpo pertence, e a segunda indica os grupos com os quais pode interagir. Cada coluna precisa de pelo menos um bit ativo.

- Um personagem na camada de valor 1 com máscara 2 aceita objetos da camada de valor 2.
- O piso na camada 2 também precisa aceitar a camada 1. Se faltar uma das permissões, o par é ignorado.
- Para um contato físico entre dois sólidos, ao menos um precisa ser dinâmico. Gatilhos também detectam contatos entre corpos de massa inversa zero.

A seleção aparece em amarelo. Verde indica outros colisores e roxo tracejado identifica gatilhos. Cinza indica um volume inativo ou filtrado pelas máscaras da seleção. Mapas sólidos aparecem em caixas que agrupam células contíguas da mesma linha. A contagem de pares possíveis na aba considera outros objetos ativos com colisor explícito. A contagem durante a simulação vem de entradas e saídas reais do objeto selecionado, incluindo os mapas sólidos.

## Configurar um agente

Adicione um agente na aba **Agente**. Se o objeto ainda não tiver corpo, a ferramenta criará um corpo dinâmico. Se já existir um corpo estático, converta-o em dinâmico ou cinemático para que o agente consiga caminhar.

Escolha o jogador ou outro objeto da cena como alvo. Prefira objetos raiz, porque o núcleo usa a posição local do alvo. Ajuste velocidade, alcance, distância de parada e tamanho da célula de navegação. A busca usa o plano XY em 2D e XZ em 3D. A grade é centrada no agente e limitada a 255 células por eixo. Um tamanho de célula muito pequeno pode deixar o alvo fora dessa área.

O traço azul mostra a direção e o alcance. O círculo amarelo mostra a distância de parada. Em **Simular trajeto**, a linha contínua amarela registra as posições que o agente realmente percorreu. O núcleo procura caminhos na grade com quatro vizinhos, considerando os obstáculos estáticos e cinemáticos e o espaço necessário para o agente. Gatilhos e corpos dinâmicos ficam fora dessa busca. A etapa física continua tratando os contatos durante o movimento.

## Isolamento, aplicação e testes

Cada prévia cria uma sessão separada do runtime. O editor envia somente os campos necessários para a cena física. Scripts Lua e C#, extensões, sons, clipes e regras do projeto não são enviados. Duas regras internas contam entradas e saídas de contato nessa sessão. A visualização preserva as malhas locais, acompanha as transformações da simulação e registra até 4.096 posições recentes da seleção. Com o foco na prévia em execução, o jogador responde ao teclado de acordo com as ações do projeto.

Durante a simulação, a edição fica bloqueada. Depois de **Parar**, **Ctrl + Z** e **Ctrl + Y** percorrem as edições locais. **Aplicar** incorpora a cena editada em uma operação de histórico do editor principal. **Cancelar** preserva o documento original.

Execute `node tests/windows-authoring.mjs` após compilar o pacote do Windows. O teste verifica a queda de uma esfera em 3D, o deslocamento do centro, contatos e saídas de gatilhos, filtros recíprocos, blocos sólidos, restrições hierárquicas e ausência de código do usuário na simulação. Em 2D, executa 325 passos de navegação com uma parede entre o agente e o objetivo, testa chegada ao gatilho e registra uma captura da prévia em Direct3D 12 com WARP.
