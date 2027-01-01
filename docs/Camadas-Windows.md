# Camadas de renderização e filtros da Hierarquia

Uma camada organiza o que a câmera pode ver. Uma tag identifica objetos para a lógica do jogo. O filtro da Hierarquia ajuda a encontrar um objeto mesmo quando sua camada está oculta. Os grupos de colisão são configurados na física.

## Exemplo com a câmera do Prisma

1. Abra Prisma e escolha **Janela → Camadas de renderização**. Em uma janela larga, o botão **Camadas** também está disponível na barra superior.
2. Troque o nome da camada 7 para **Cenário** e aplique. Os 16 nomes devem ser diferentes e ter entre 1 e 48 caracteres.
3. Selecione **01_Bloco_Verde** no Inspetor e atribua a camada 7.
4. Volte à janela de camadas. Deixe **Cena** ligada para a camada 7. Selecione a câmera do jogo, desmarque a camada 7 na coluna **Câmera** e aplique.
5. Compare a edição e a aba Jogo. A geometria continua disponível para editar na Cena. O jogador ainda pode subir no bloco invisível. Reative a camada 7 na câmera para terminar o jogo com o bloco à vista.

A visibilidade da coluna **Cena** serve à sessão de edição. O projeto salva os nomes, a camada de cada objeto e a máscara de cada câmera. A máscara visual não desativa scripts, física ou interface do jogo. Ao editar uma família de objetos, confira a camada de cada membro.

## Pesquisar

Pressione Ctrl + F na área de trabalho. Combine filtros com espaços para exigir todos eles. Coloque um sinal de menos antes de uma chave para excluir os resultados correspondentes. O botão de filtro na Hierarquia oferece uma lista de tipos de componente. A coluna de contagem da janela de camadas também permite localizar os objetos de uma camada.

| Pesquisa | Resultado |
| --- | --- |
| `nome:Bloco` | Objetos com Bloco no nome |
| `t:mesh` | Componentes de malha |
| `tipo:camera` | Componentes de câmera |
| `tag:player` | Tag player, com correspondência do texto inteiro |
| `l:7` | Todos os objetos da camada 7 |
| `camada:cenario` | Camadas com Cenário no nome |
| `nome:Bloco t:MeshRenderer l:7` | Só malhas com Bloco no nome e camada 7 |
| `t:Vagalume t:Rigidbody2D` | A estrela pilotada na cena Vagalumes |
| `t:SpriteRenderer is:trigger` | Os oito sprites com sensor no mesmo estudo |
| `t:Collider -is:trigger` | Colisores sólidos |
| `is:root -is:locked` | Objetos na raiz que estão desbloqueados |

Use `is:active` e `is:inactive` para o estado local do objeto. `is:hidden` consulta a visibilidade de edição. No menu do funil, marque a inclusão de objetos ocultos e desativados quando quiser encontrá-los. O termo `t:Rigidbody` procura corpos dinâmicos ou cinemáticos. `t:Collider` inclui também os estáticos.

## Adicionar um componente pelo nome

Selecione um objeto na raiz. Abra **Adicionar componente** com Ctrl + Shift + A ou use Ctrl + K e digite parte de um nome como `AudioSource`, `ParticleSystem`, `SpriteRenderer` ou `Rigidbody2D`. O editor mostra o nome da função em português e termos familiares a quem programa em C#. Essas correspondências ajudam a localizar ferramentas. A API é a da Somnium.

Em uma cena 2D, adicione `CircleCollider2D` antes de `Rigidbody2D` para obter um corpo dinâmico circular. A forma e o corpo compartilham uma seção. A conversão preserva o raio, a massa, o sensor e as máscaras. Um corpo estático com gravidade zero passa a usar gravidade 1. Para jogar de cima, volte o valor a zero. Sem forma configurada, o editor usa uma caixa ou uma forma redonda para um círculo ou uma esfera. Uma seleção múltipla produz uma única etapa de desfazer.

## Dados de projeto

`layerNames` guarda os nomes por índice. `renderLayer` vai de 0 a 15. A máscara `cullingMask` é uma soma de bits de 16 posições. O valor 128 deixa passar somente a camada 7. O valor 65535 inclui todas. Sem esses campos, objetos antigos entram na camada 0 e as câmeras mostram todas as camadas. O Player Web também lê a máscara da câmera.
