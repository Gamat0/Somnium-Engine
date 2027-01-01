# Gerar terrenos, esculpir relevo e pintar mapas

## Criar o primeiro terreno

1. Abra uma cena 3D no Windows e escolha **GameObject → Terreno…**. Para trabalhar em um terreno existente, abra **Inspetor → Terreno → Gerar terreno…**.
2. Em **Origem**, escolha **Plano**, **Colinas**, **Montanhas**, **Dunas** ou **Ilha**. Comece com **Montanhas**, semente **42**, dimensões **28 × 28**, altura **7,35** e resolução **65 × 65**. Arraste para girar a prévia e use a roda para aproximar.
3. Aumente **Frequência** para aproximar os picos. **Oitavas** acrescenta detalhes. **Persistência** e **Lacunaridade** controlam a força e a frequência de cada nova oitava. **Erosão** suaviza encostas. **Terraços** cria patamares. Use zero para um relevo contínuo.
4. Marque **Colisão com o relevo** para apoiar corpos dinâmicos sobre a superfície. Clique em **Usar terreno**. No Inspetor, abra **Esculpir terreno…** e experimente **Distribuir camadas por altitude**. Termine com **Aplicar**.

**Manter relevo** preserva a forma atual ao alterar as dimensões. Escolher outra origem substitui as elevações. A mesma semente e os mesmos ajustes reproduzem o relevo gerado. Uma grade de 33 × 33 usa 2.048 triângulos antes dos recortes. As de 65 × 65 e 129 × 129 usam 8.192 e 32.768. Prefira a menor resolução que preserve o detalhe necessário.

### Expandir o cenário no Windows

Escolha **Criar terreno vizinho…** no Inspetor e indique uma direção em X ou Z. O gerador desloca a amostragem e conecta a borda ao trecho atual. Pintura e furos são locais a cada trecho. Mantenha os terrenos na raiz da cena, sem rotação, com escala positiva, mesma dimensão, resolução e nível de base. Ao aplicar a escultura, as bordas e a quina comum são atualizadas nos vizinhos compatíveis e desbloqueados do mesmo grupo. Desfazer na cena reverte o conjunto.

### Mapas de altura e edição Web

Em **Gerar terreno…**, use **Importar RAW ou PNG** ou **Exportar mapa**. Para RAW, use uma grade quadrada de 8 ou 16 bits e confira a ordem dos bytes em 16 bits. PNG aceita imagens sem entrelaçamento, em tons de cinza ou RGB, com 8 ou 16 bits por canal. O limite de entrada é de 4.097 amostras por lado. A importação reamostra na resolução escolhida. **Inverter verticalmente** troca o sentido das linhas. Ao exportar, os valores são limitados ao intervalo de 0 a 1. As cores e os furos ficam no projeto.

No Editor Web, crie **Terreno** nas formas 3D e use **Editar terreno** no Inspetor. A edição inclui geração, prévia, pincéis, camadas, recortes, colisão e mapas RAW. A criação automática de vizinhos e o intercâmbio PNG ficam no Editor Windows.

## Ferramentas de pintura no Windows

Selecione um objeto desbloqueado com o componente **Mapa** ou **Terreno**. No inspetor, clique em **Pintar mapa…** ou **Esculpir terreno…**. Pelo menu **Ferramentas**, a janela usa o objeto selecionado.

Use a roda para aproximar e afastar, o botão central para mover a vista, **F** para enquadrar e **G** para alternar a grade. **Ctrl + Z** desfaz um gesto. **Ctrl + Y** ou **Ctrl + Shift + Z** refaz. **Esc** cancela o traço em andamento ou fecha a janela descartando a edição.

**Aplicar** ou **Ctrl + Enter** registra as alterações em uma única etapa do histórico da cena. **Cancelar** descarta a sessão. Salve o projeto para gravar o resultado em disco.

## Paleta de blocos

Escolha uma das 32 amostras ou clique em **Editar cor** para definir outra cor. A paleta inclui cores já usadas no mapa. As ferramentas operam no plano XY local.

| Atalho | Ferramenta | Uso |
| --- | --- | --- |
| B | Pincel | Clique ou arraste. Um raio de zero pinta uma célula. |
| E | Borracha | Apague os blocos sob o pincel. O botão direito também apaga. |
| P | Preencher | Substitua uma região de cor contínua ou preencha um contorno fechado. |
| I | Amostra | Copie a cor de um bloco. Alt + clique também coleta a cor. |
| L | Linha | Arraste de uma extremidade à outra. |
| R | Retângulo | Arraste de um canto ao canto oposto. |

**Lado da célula** varia de 0,01 a 100 unidades. Para ativar **Blocos com colisão**, o objeto deve estar na raiz da cena e sem rotação. A engine agrupa blocos sólidos adjacentes para a física.

O campo `tiles.data` associa coordenadas como `"-3,2"` a cores `#RRGGBB`. O limite é de 32.768 células por mapa, entre −99.999 e 99.999 em cada eixo. Um traço que ultrapasse o limite é descartado por inteiro.

## Escultura de terreno

Depois de esculpir o relevo, use o [Pincel de objetos](Pincel-Objetos-Windows.md) para distribuir árvores, pedras e outras malhas 3D. As cópias permanecem nas posições escolhidas se a altura do terreno mudar.

O mapa superior mostra o plano XZ. Clique em **Vista 3D** para esculpir diretamente sobre a malha. Use o botão central para orbitar e a roda para ajustar a distância. Use **Mapa 2D** para voltar à vista superior.

Clique em uma das quatro amostras para pintar aquela camada. Clique com o botão direito na amostra para escolher sua cor ou use o botão direito na superfície para remover a pintura. **Distribuir camadas por altitude** refaz os pesos das cores a partir das elevações atuais. As camadas misturam cores nos vértices. **Base** e **Topo** definem o gradiente do terreno sem pintura.

| Atalho | Ação |
| --- | --- |
| B | Elevar o terreno |
| D | Rebaixar. O botão direito também rebaixa. |
| S | Suavizar as diferenças de altura. Shift + arraste também suaviza. |
| I | Copiar a elevação para o nível alvo. Alt + clique também amostra. |
| N | Nivelar em direção ao valor alvo |
| E | Restaurar a forma procedural sob o pincel |
| H | Abrir furos. O botão direito fecha as células recortadas. |

**Raio** mede a distância em intervalos entre vértices. **Força** controla quanto cada passagem altera o relevo. **Altura** multiplica as elevações da malha inteira. **Aplainar tudo** cria uma superfície plana. **Regenerar** recupera o relevo da semente.

## Colisão com o relevo

Em um terreno na raiz, sem rotação, a opção **Colisão com o relevo** usa os triângulos da superfície para os contatos dinâmicos 3D e substitui o colisor simples do terreno. Um corpo pode passar por um furo grande o bastante para a sua base. Verifique se a cena ainda tem um **Piso** independente logo abaixo. Para fazer um teste, coloque uma esfera com colisor dinâmico sobre a montanha e pressione **Jogar**.

O terreno representa uma altura por ponto XZ. A face inferior e as paredes de cavernas precisam de geometria própria. Consultas por raio e sobreposição ainda não consultam os triângulos do terreno. Cápsulas deitadas usam uma aproximação de apoio.

Projetos antigos continuam usando a semente procedural. O campo opcional `terrain.heights` guarda uma grade quadrada de 3 × 3 a 129 × 129 elevações locais antes do multiplicador `height`. As colunas avançam em +X e as linhas em +Z. A renderização interpola o mapa quando `detail` muda. Pintar em outra resolução grava as novas amostras ao aplicar. Alterar apenas as cores ou o multiplicador preserva a resolução salva.

## Testes

Após `npm run native`, execute `node tests/windows-viewport.mjs --landscape-only` na raiz da Somnium. Para testar com o renderizador de software, acrescente `--warp`. O teste grava capturas em `build`, verifica a edição e o histórico, valida os componentes no esquema do projeto e compara os 2.401 vértices de uma malha de exemplo nas implementações Windows e WebView. Após compilar o Editor Web, rode `node tests/web-terrain.mjs`. Os testes de contatos estão em `tests/terrain-contact.ts`.
