# Somnium Engine

Crie jogos 2D e 3D com regras visuais e C#. A Somnium é gratuita, tem código aberto sob a licença MIT e funciona localmente, sem conta. Comece com um dos [oito jogos editáveis](docs/Modelos-e-estilos.md), siga uma aula da [Oficina de luz e movimento](docs/Oficina-de-luz-Windows.md) ou abra uma cena vazia.

## Teste a beta 0.19.0

[Baixar para Windows x64](https://github.com/Gamat0/Somnium-Engine/releases/download/v0.19.0/Somnium-0.19.0-Windows-x64.zip) · [Baixar para Web](https://github.com/Gamat0/Somnium-Engine/releases/download/v0.19.0/Somnium-0.19.0-Web.zip) · [Exemplos, fontes e somas de verificação](https://github.com/Gamat0/Somnium-Engine/releases/tag/v0.19.0)

![Boas-vindas da Somnium com os modelos Prisma, Ilhas de Âmbar e Rota das Estrelas](docs/galeria/boas-vindas.png)

[Começar no Windows](docs/Windows.md) · [Guia do Hub](docs/Hub-Windows.md) · [Histórico](CHANGELOG.md) · [Compilar](docs/Compilacao.md) · [Contribuir](CONTRIBUTING.md) · [Recursos e limites](docs/Recursos-e-limites-Windows.md)

1. Extraia o ZIP inteiro em uma pasta nova. No Windows, abra **Somnium.Hub.exe**. Para testar a edição Web, abra **index.html** em um navegador com WebGL 2 e WebAssembly.
2. Escolha um modelo, crie o projeto e salve uma cópia. Experimente o modo **Jogar**, pare e reabra a cena para conferir as alterações.
3. Teste a importação com uma cópia dos seus projetos. A conversão de componentes, scripts e materiais tem [limites conhecidos](docs/Importar-da-Unity-Windows.md). Revise o código antes de executar projetos de terceiros.

Encontrou um problema? [Relate o erro](https://github.com/Gamat0/Somnium-Engine/issues/new?template=erro.md) com o modelo usado, os passos, o resultado esperado e o que apareceu. Informe o sistema, a placa de vídeo e, na Web, o navegador. Remova dados pessoais de capturas e arquivos.

## O que mudou nesta beta

Em uma cena vazia, experimente dar à [gravidade](docs/Contatos-e-Gravidade.md) um componente horizontal. Você pode editar cada eixo no Windows e na Web. Em 2D, também pode escolher a distância máxima percorrida a cada passo. A versão melhora o apoio das caixas, a queda livre e o contato com paredes finas.

Ao [trazer uma cena](docs/Importar-da-Unity-Windows.md), confira os avisos sobre gravidade, perfis de câmera e qualidade de cor. Se mover o projeto para outra pasta, o [Hub](docs/Hub-Windows.md) agora permite localizar o arquivo de novo.

## O que experimentar

- Em **Aprender** no Hub ou em **Tutoriais** no editor, abra a **Oficina de luz e movimento**. Clique em **Jogar**. **Espaço** liga e desliga o motor, **L** muda a borda das sombras e **S** alterna a força. Compare o movimento dos [pêndulos](docs/Dobradicas.md) com as alterações no script e no Inspetor.
- Faça uma esfera passar pelo vão de uma [malha de colisão](docs/Editar-Colisores-de-Malha-Windows.md). Experimente também editar a geometria, o atrito e as juntas no [editor Web](docs/Fisica-no-Editor-Web.md).
- Mova uma luz pontual e acompanhe a sombra dos objetos em [Direct3D 12](docs/Sombras-locais-D3D12.md) ou [WebGL 2](docs/Sombras-locais-Web.md). No Windows, confira quais luzes entraram no atlas em **Sombras** nas estatísticas da vista Jogo.
- No [painel Projeto](docs/Painel-Projeto-Windows.md), ajuste o tamanho das miniaturas no rodapé. Alterne entre lista e grade e reabra o editor. Cada modo recupera o tamanho que você escolheu.
- Arraste um eixo de **Posição**, **Rotação** ou **Escala** no Inspetor. A Cena acompanha o gesto. Solte para confirmar ou pressione **Esc** para cancelar. Uma operação de desfazer restaura a seleção inteira.
- Gire uma pá sobre um terreno com **Colisão contínua (CCD)**. Para comparar antecipação de contatos e varredura geométrica entre volumes, veja os [efeitos do impacto](docs/Contatos-e-Gravidade.md#giro-gerado-por-impactos).
- Deixe um cubo dinâmico inclinado cair sobre um piso. Em **Física e navegação → Simular**, acompanhe **Giro atual** quando a quina tocar o chão. Para testar uma pá que gira depressa, marque **Colisão contínua (CCD)**. Consulte [impactos, atrito e giro](docs/Fisica-e-Navegacao-Windows.md).
- Gire uma caixa ou cápsula e abra **Física e navegação**. O contorno, as alças e os contatos acompanham a orientação do objeto. Consulte [como verificar os contatos em 2D e 3D](docs/Contatos-e-Gravidade.md).

- Use **Limitar velocidade** em um corpo dinâmico 3D, leia a [força acumulada](docs/Forcas-Acumuladas.md) e inspecione [contatos, impulsos e gravidade](docs/Contatos-e-Gravidade.md) em C#. Para mover vários objetos antes de consultar a cena, configure a [sincronização de poses](docs/Sincronizacao-Fisica.md).
- Selecione uma câmera filha de um objeto com escala diferente nos três eixos. Na [aba Jogo](docs/Vista-Jogo-Windows.md), arraste **Rotação X** no Inspetor do Windows para acompanhar a inclinação sem iniciar a partida.
- Controle o [cursor por C#](docs/Cursor-CSharp-Windows.md) no editor e no Player. No exemplo **Cursor em jogo**, pressione **1** para soltar o ponteiro, **2** para confiná-lo e **3** para travar a mira. **4** e **5** comparam as formas de desenhar uma imagem personalizada.
- Pressione **F5** para testar com o mouse preso à [vista Jogo](docs/Vista-Jogo-Windows.md). **Esc** libera o ponteiro, um clique na imagem volta a prendê-lo e **F5** encerra o teste. No Inspetor do Windows, a rolagem agora para no último componente sem saltar.
- Em **Luzes do Cais**, pressione **1** e **2** para reduzir o luar e as lanternas. Use **3** para acender e apagar a luz sobre a vela. O [projeto editável e o Player offline](docs/Luz-2D-Windows.md#luzes-do-cais) acompanham os exemplos. [Veja o facho do mastro](docs/galeria/cais.png).
- Experimente a [luz local 2D](docs/Luz-2D-Windows.md) no Windows e na Web. Ajuste os raios, a abertura e a queda de intensidade. Gire a luz em Z e observe como o cone atravessa o sprite. [Veja o contorno na vista Cena](docs/galeria/luz-local.png).
- Na aba **Cena**, abra [Grade e encaixe](docs/Grade-Windows.md) no Windows ou **Intervalo de encaixe** na Web. Alinhe só o eixo X de um conjunto de objetos. No Windows, experimente também unir os vértices de duas caixas. [Veja o painel de ajustes](docs/galeria/grade.png).
- Para quem vem da Unity, abra **Editar → Atalhos de teclado** no [Windows](docs/Atalhos-Windows.md) ou **Editar → Atalhos e conjuntos de seleção** na [Web](docs/Atalhos-Web.md). Escolha o perfil Unity. Guarde uma seleção com **Ctrl+Alt+1** e recupere com **Ctrl+Shift+1**. Use **Shift+H** para isolar e repita para voltar.
- No Windows, use **Recursos → Importar da Unity…** para [comparar os níveis de qualidade](docs/Pipeline-da-Unity-Windows.md) e conferir os vínculos antes de trazer cenas e prefabs. [Veja o que a conversão preserva](docs/Importar-da-Unity-Windows.md), incluindo [campos de scripts](docs/Campos-serializados.md).
- Na vista Cena da [Web](docs/Seguir-selecao-Web.md), selecione um objeto em movimento, pressione **Shift+F** e acompanhe o alvo sem mover a câmera do jogo.
- Abra **Aprender → Bancada de torque** e pressione **F5**. Aplique um impulso com **Espaço**, inverta o giro com **V**, freie com **B** e compare a [interpolação](docs/Fisica-Avancada-Windows.md) com **I**. **R** reinicia o estudo.
- Selecione um objeto na vista Cena do Windows e use **Shift + F** para acompanhá-lo. Repita para soltar. Para observar o movimento em jogo, ative o acompanhamento antes de jogar e deixe as duas vistas lado a lado. O [Inspetor da câmera](docs/Camera-Windows.md) permite editar o campo de visão em dois eixos e o tamanho ortográfico.
- Abra **Projetos/Eventos no Inspetor.somnium** do pacote de exemplos. Selecione **Botão Âmbar**, veja os destinos de **aoAlternar** e teste as luzes. O [guia de eventos](docs/Eventos-no-Inspetor-Windows.md) explica como copiar chamadas e aproveitar vínculos importados da Unity.

No Windows, pressione **Ctrl + K** para abrir a [busca rápida](docs/Busca-e-paineis-Windows.md). Experimente `h:t:Light` e use **Enter** para enquadrar a luz ou **Ctrl + Enter** para localizá-la na Hierarquia. Use **Ctrl + B** para abrir os favoritos de câmera e **2D** para alternar entre o plano XY e a vista 3D. Dê duplo clique em uma aba para ampliar o painel e repita para restaurar.

No painel [Projeto](docs/Painel-Projeto-Windows.md), use a estrela para guardar uma pesquisa com nome. Use o filtro no alto do [Inspetor](docs/Componentes-Windows.md) para ver apenas os componentes desejados. Para comparar monitores e celulares, salve [proporções de tela](docs/Vista-Jogo-Windows.md) no menu da vista Jogo.

No Hub, abra **Aprender → Farol da Enseada**. Selecione **Sol**, pressione **E** e gire a luz. O disco solar, as cores do [Skybox](docs/Skybox-Windows.md) e a direção das sombras acompanham a rotação. Com **F5**, use **1** a **4** para passar da manhã à noite. **Espaço** pausa ou retoma o ciclo.

Na vista **Cena**, o menu **Iluminação** dá acesso ao ambiente e à luz principal. A Hierarquia exibe as ligações entre objetos. No Inspetor, as letras coloridas identificam os eixos. Use a busca do painel Projeto para encontrar materiais, texturas e scripts.

- No Hub, escolha **Novo projeto → [Jardim das Marés](docs/Jardim-das-mares.md)** e pressione **F5**. Salte entre as sete ilhas com a gata Cora. Feche a prévia, selecione **[Mirante do Sol](docs/Mirante-do-sol.md)** e experimente alinhar os relógios do cais em primeira pessoa.
- Use **Ctrl + 1** até **Ctrl + 4** para comparar Original, Âmbar, Luar e Noir. Teste antes de criar uma cópia. No Inspetor da cena, abra **Volumes e pós-processamento** para ajustar o estilo e experimentar a lente, o grão e a cor do brilho.

## Mais experiências no editor

- Abra **Tutoriais → Laboratório de luz**, pressione **F5** e depois **4**. Em **Órbita de âmbar**, use **X** para ocultar os anéis e **Z** para mudar a profundidade. Combine **G** e **N** e ajuste a força com **I**.
- Organize a [pilha de câmeras](docs/Pilha-de-cameras.md) no Inspetor. A Base reúne até oito sobreposições e aceita até quatro [passes de tela](docs/Passes-de-tela.md). Edite a cor do quadro por grafo ou altere o efeito durante o jogo com C#.
- Ao trazer materiais da Unity, inclua os arquivos de [subgrafos e grafos de tela URP](docs/Subgrafos-Unity.md) usados pelo projeto. Para scripts, confira as [matrizes de câmera](docs/Matrizes-Camera.md) e as [cores e conversões HDR](docs/Cores-API.md).

- Na [vista Cena](docs/Navegacao-Windows.md), segure o botão direito para olhar em volta, use **WASD** para voar e **Q/E** para descer e subir. A roda regula a velocidade. Pressione **Shift** durante o voo para acelerar.
- Nas três primeiras cenas, compare os [perfis convertidos de URP e HDRP](docs/Pipelines-Unity-Windows.md) com **2** e **3**. Use **V** para alternar o volume e **H** para reduzir a exposição. **C** e **M** mudam a cor e a emissão de uma esfera.
- No Inspetor da câmera, ajuste o recorte, as máscaras e a suavização FXAA. Na janela de volumes, escolha um objeto para que o efeito o acompanhe. O [guia de volumes em C#](docs/Volumes-CSharp.md) traz um exemplo executável.

## Galeria offline

Extraia o pacote **Exemplos** e abra `index.html`. Selecione um jogo, escolha **Luar**, clique em **Comparar** e arraste a divisão sobre a imagem. Clique em **Jogar com Luar** para experimentar o estilo no próprio HTML. Use **Salvar com Luar** para obter o projeto `.somnium` com esse estilo e **Fontes C#** para abrir os scripts na IDE. **As Duas Portas** usa regras visuais. Em **Estudos guiados**, abra **Farol da Enseada** para jogar, baixar o projeto ou ler o C#.

## Da ideia ao primeiro jogo

Na **0.19.0 para Windows**, escolha **Novo projeto**, selecione um modelo e crie o jogo em uma pasta ou em um arquivo portátil. O Hub reúne favoritos, etiquetas pesquisáveis e versões instaladas. A seção **Aprender** oferece nove estudos guiados.

Para organizar a biblioteca, use o menu **…** do projeto. **Remover da lista** preserva os arquivos. **Mover para a lixeira** guarda o projeto até você restaurá-lo ou confirmar a exclusão definitiva pelo título.

![Editor nativo com as três luzes e os vínculos do evento aoAlternar no Inspetor](docs/galeria/editor.png)

- Arraste objetos na [Hierarquia](docs/Hierarquia-Windows.md) para mudar a ordem ou a relação entre pais e filhos. Use **F2** para renomear um grupo e **Ctrl + Alt + S** para organizar conjuntos de seleção.
- Pesquise no [painel Projeto](docs/Painel-Projeto-Windows.md) por tipo de recurso, salve pesquisas favoritas e ajuste o tamanho das miniaturas.
- Abra o [seletor de componentes](docs/Componentes-Windows.md) com **Ctrl + Shift + A**. Procure por nomes em português ou termos como `Rigidbody2D` e `AudioSource`. O Inspetor agrupa controles de corpo e colisor.

## Abrir a Somnium no Windows

Para reaproveitar projetos, veja [como importar da Unity](docs/Importar-da-Unity-Windows.md). A ferramenta do Windows converte [pacotes .unitypackage](docs/Pacote-Unity-Windows.md) e um subconjunto das cenas, prefabs e materiais em texto, sprites e componentes C# compatíveis. Em Tutoriais, **Observatório e Vagalumes** inclui dois estudos editáveis que mostram o resultado.

1. Abra **Somnium.Hub.exe** ou **Somnium.exe** no pacote Windows x64. Na árvore de desenvolvimento, os dois ficam em `dist/Windows-0.19.0`. Mantenha os arquivos da pasta juntos.
2. Selecione um projeto em **Projetos** ou escolha **Modelos → Prisma → Criar projeto**. O editor abre em uma janela própria. Em Prisma, selecione **01_Bloco_Verde**, enquadre com **F** e mova com **W**. Pressione **F5** para jogar, use WASD e Espaço para buscar os cristais e volte ao editor com F5. O comando `Somnium.exe --prisma` abre uma nova cópia diretamente.
3. Use **Ctrl + S** para salvar no local escolhido. A pasta padrão é Documentos/Somnium/Projetos. As versões anteriores ficam em Backups. **Exportar jogo** gera uma pasta com **Jogar.exe**.
4. Pressione **F1** ou leia o [guia do Windows](docs/Windows.md) para conhecer os controles, formatos e limitações.

### Hub e editor em janelas separadas

O Hub permanece aberto enquanto você edita. Cada projeto tem seu próprio processo do editor. Para abrir outro projeto, use **Ctrl + O** ou escolha **Arquivo → Abrir Hub**. Selecionar um projeto já aberto ativa a janela dele. Fechar o Hub mantém os editores abertos. Fechar um editor preserva as outras janelas.

Para ir direto ao editor, abra **Somnium.Editor.exe** e selecione o arquivo. Você também pode passar o caminho de um arquivo `.somnium`, da pasta do projeto ou de `Projeto.somnium.json` na linha de comando.

O Hub, o editor e a interface do jogo no Windows usam C# com Windows Forms. A biblioteca C++20 Somnium.Graphics.dll renderiza por Direct3D 12 e compila o HLSL de Shaders/Scene.hlsl. O executável inclui .NET e um processo local Node.js. O simulador em TypeScript chama o núcleo C++ x64 por `Somnium.Core.node`. A VM de scripts usa .NET em WebAssembly. A edição nativa dispensa WebView2, WebGL e instalação separada de runtimes.

### Outros projetos de estudo e ferramentas

- Abra **Tutoriais → Faróis do Céu** com `Somnium.exe --farois`. F5 inicia o cooperativo no teclado, com WASD e setas. F6 abre o [multiplayer de 2 a 4 jogadores](docs/Multiplayer-Windows.md) no editor e no jogo exportado para Windows. Compartilhe uma cópia idêntica da pasta do jogo para jogar na rede local.
- Compare cápsulas com e sem [colisão contínua](docs/Fisica-Avancada-Windows.md) em `Somnium.exe --impactos`. F5 inicia a cena, Espaço lança os corpos e R repõe a bancada. Inspecione os registros de contato no Console.
- Use `Somnium.exe --luzes` para comparar [materiais e volumes convertidos](docs/Pipelines-Unity-Windows.md). Pressione F5 e alterne as cenas com 1, 2, 3, 4 ou Espaço. Use M para mudar a emissão e o acabamento da esfera URP-Lit pelo C#. Nas cenas 2 e 3, pressione **T** para comparar a gradação Cinema âmbar e **H** para reduzir a exposição.
- Experimente os modelos **Interruptor** e **Luz por sinal** no [guia de eventos e reutilização em C#](docs/Eventos-e-reuso-Windows.md). No [Laboratório de impactos](docs/Fisica-Avancada-Windows.md), pressione **I** antes de **Espaço** para testar o filtro de colisão da cápsula azul.
- Veja os scripts dos laboratórios para testar a [adaptação de fontes C# da Unity](docs/API-Unity-Windows.md) com referências, componentes, hierarquia, projeção de câmera e cenas por índice. A cobertura da API e dos pipelines é parcial.
- Abra **Somnium-0.19.0-Conversor.html** para [avaliar scripts em lote sem conexão](extras/Compatibilidade/LEIA-ME.md). Compare os arquivos, navegue pelos diagnósticos e salve as fontes convertidas ou um projeto .NET 10 que mantém os originais. A ferramenta compila o código em memória e não executa o jogo.

Para validar a importação após compilar a edição nativa, execute `npm.cmd run test:tools`. O [guia da API](docs/API-Unity-Windows.md) descreve as adaptações de scripts e os recursos suportados.

Para reproduzir os testes dos modelos, use `npm.cmd run test:templates -- --all-looks` depois de montar a distribuição nativa. Esse teste percorre oito jogos com quatro estilos e compara os quadros de início, partida e vitória. Depois de `npm.cmd run release`, o comando `npm.cmd run test:gallery` confere a galeria sem conexão, as cópias editáveis e os projetos de scripts.

### Criar, testar e compartilhar

- Encontre componentes com Ctrl + Shift + A. Use nomes como `Rigidbody2D` e `AudioSource`. Em Vagalumes, filtre a [Hierarquia](docs/Camadas-Windows.md) por `t:SpriteRenderer is:trigger` para ver as oito luzes.
- [Organize as vistas Cena e Jogo](docs/Navegacao-Windows.md) e use o [modo de prefab](docs/Modo-de-Prefab-Windows.md) para editar uma definição de cada vez.
- [Modele uma malha](docs/Modelagem-Windows.md), crie [trajetórias](docs/Curvas-Windows.md), edite [materiais](docs/Renderizacao-Windows.md) e [camadas](docs/Camadas-Windows.md).
- Combine três cenas no [Bosque das Lanternas](docs/Cenas-aditivas-Windows.md). Use `Somnium.exe --bosque`, pressione F5 e alterne a iluminação com L.
- Abra o [Hangar do Lume](docs/FBX-Windows.md) com `Somnium.exe --lume`. Use F5 e Espaço para acenar. O exemplo controla clipes de FBX com [Animator em C#](docs/Animator-CSharp-Windows.md).
- Reúna oito luzes na cena Vagalumes com A, D e Espaço. Estude [corpos e sensores 2D](docs/Corpos-CSharp-Windows.md), [preferências locais](docs/PlayerPrefs-Windows.md) e [aleatoriedade](docs/Aleatoriedade-Windows.md).
- Monte um [controlador de animação](docs/Controlador-de-Animacao-Windows.md) ou um [grafo de lógica visual](docs/Logica-Visual-Windows.md). Teste [ações de entrada](docs/Acoes-de-entrada.md) e [grave uma partida](docs/Testes-de-jogo-Windows.md).
- Inspecione a execução no [Monitor C#](docs/Monitor-CSharp-Windows.md) e escreva [comandos do editor](docs/Extensoes-CSharp-Windows.md).
- [Salve em pasta para trabalhar com Git](docs/Projetos-em-pasta-Windows.md), crie modelos no Hub ou distribua [pacotes](docs/Pacotes-Windows.md). Confira os [recursos e limites](docs/Recursos-e-limites-Windows.md) antes de escolher os formatos.

## Explorar o editor Web

Para usar a edição Web sem instalar a engine, extraia o pacote **Somnium-0.19.0-Web.zip** e abra **index.html**. A mesma edição fica em **dist/index.html**, com WebGL 2, WebAssembly e uma biblioteca própria. Na Web, o Hub e o editor continuam na mesma aba. A interface Web oferece também os recursos avançados descritos a seguir. Transfira projetos pelos arquivos .somnium. O manual HTML inclui capítulos do Windows identificados no topo da página.

Escolha **Cena e jogo** no seletor de layout para acompanhar a câmera enquanto trabalha. Arraste abas para formar grupos ou dividir um painel. Salve sua organização e use **Shift + Espaço** para ampliar o painel atual. Há sete layouts iniciais. Os painéis permanecem dentro da janela principal.

Em uma cena 3D, selecione um objeto e pressione **F**. Arraste com **Alt + botão esquerdo** para orbitar ou com o botão do meio para deslocar. Segure o botão direito para olhar e voar com WASD, Q e E. Shift acelera. Durante o voo, a roda muda a velocidade. Com o botão direito solto, ela controla o zoom. O gizmo permite escolher o eixo e a projeção. A [câmera da Cena](docs/Area-de-trabalho.md) é independente da câmera do jogo.

Na Hierarquia, use **Ctrl + clique** para selecionar vários objetos e **Shift + clique** para um intervalo. Ajuste o grupo pela Cena ou pelo Inspetor. **Adicionar componente** pode criar um único arquivo C# com uma instância em cada objeto escolhido.

**Ctrl + K** encontra objetos, arquivos e comandos. No Inspetor, fixe um objeto com o cadeado, ajuste os eixos por arraste ou copie valores entre componentes compatíveis. Na aba Jogo, teste proporções e resoluções sem alterar as configurações do projeto. No Console, um diagnóstico C# com origem leva até a linha correspondente.

Consulte o [roteiro para modificar o editor](docs/Paineis.md).

## Criar um componente C#

Crie uma cena 3D e um cubo. Com o cubo selecionado, use **Adicionar componente → Novo script C#**. Dê o nome `Girar` e cole o código na aba C#.

```csharp
using Somnium;

public class Girar : SomniumBehaviour
{
    [Range(-180, 180)]
    public float velocidade = 45f;

    void Update()
    {
        transform.Rotate(0, velocidade * Time.deltaTime, 0);
    }
}
```

No Windows, confirme a edição para compilar. Dê dois cliques em um arquivo na aba Scripts C# para editar novamente.

Na Web, compile com Ctrl + Enter. Agora o Inspetor mostra a velocidade. Arraste `Girar.cs` de **Projeto → Scripts** para outro objeto e experimente um valor negativo. Cada objeto usa o mesmo código e conserva seus próprios ajustes. Para usar uma IDE externa, exporte o projeto C# em ZIP e consulte [Usar uma IDE](docs/IDE.md).

A compilação dos jogos usa Roslyn e a execução usa .NET 10 em WebAssembly. Ambos acompanham o editor, inclusive para uso sem internet. O SDK local é necessário apenas para recompilar a API ou trabalhar com o projeto C# fora da Somnium. Projetos antigos com Lua podem ser abertos por **Janela → Lua (compatibilidade)**.

## Aprender pelos exemplos

| Modelo | O que estudar |
| --- | --- |
| [Prisma](docs/Prisma.md) | Primeira cena 3D, iluminação, materiais e quatro cristais |
| Rota das Estrelas | Plataformas 2D, controle de salto e coleta |
| As Duas Portas | Regras visuais, colisão e interação sem escrever um script |
| Ilhas de Âmbar | Transformações, materiais 3D e um portal em C# |
| [Órbita Zero](docs/Orbita.md) | Duas cenas, prefabs, disparos e recorde local |
| [Estação Boreal](docs/Boreal.md) | Primeira pessoa, comunicação entre componentes, textos em dois idiomas e dois finais |

## Usar a marca

O [guia de identidade](docs/Identidade.md) explica como editar os desenhos em SVG. Com as dependências instaladas, execute `npm.cmd run brand` para gerar `release/Identidade-Somnium.zip`. Abra o arquivo `Guia.html` da pasta extraída para comparar as versões e escolher os arquivos transparentes. O comando `node tests/brand.mjs` confere as imagens e o guia.

## Modificar a engine

| Linguagem | Responsabilidade | Fontes |
| --- | --- | --- |
| C++20 | Passo fixo, controles, câmeras, física, navegação, consultas e animação | `native/` |
| C# | Scripts dos jogos, API, compilador, catálogo de objetos e ferramentas de cena | `art/components/`, `managed/` |
| HLSL | Shaders do editor e do jogo | `shaders/` |

O Windows compila o núcleo C++ para x64. O navegador executa as mesmas fontes compiladas para WebAssembly. A interface Web usa React e TypeScript. A camada de integração conecta o núcleo aos objetos e aos eventos, mantém a leitura de projetos com Lua e adapta os shaders da edição Web ao WebGL 2.

Use Node.js e npm. A configuração verificada usa Node 26 e npm 11 no Windows x64. No PowerShell, abra a pasta que contém este arquivo e execute as linhas a seguir.

```powershell
npm.cmd ci
npm.cmd run typecheck
npm.cmd test
npm.cmd run build
```

Abra `dist/index.html` ou use `npm.cmd run dev` para recompilar a cada edição. O primeiro `npm.cmd ci` requer conexão. Os módulos `engine/core.wasm`, `engine/runtime.bin`, `engine/compiler.bin` e `engine/dotnet.bin` estão incluídos para permitir alterações de interface e lógica sem instalar compiladores nativos.

| Parte | Origem | Como reconstruir |
| --- | --- | --- |
| Windows nativo, interface C# e Direct3D 12 | `managed/windows/`, `native/d3d12/`, `shaders/d3d12/`, `windows/` | `npm.cmd run native` e `npm.cmd run test:native` |
| Conversor de FBX para GLB | `native/fbx/`, `native/vendor/ufbx/` | `npm.cmd run native` e `node tests/windows-fbx.mjs` |
| Hub e editor Web | `editor/`, `art/` | `npm.cmd run build` |
| Modelo, cenas e integração com a plataforma | `engine/`, `player/`, `extensions/` | `npm.cmd test` e `npm.cmd run build` |
| Componentes, compilador e ferramentas C# | `managed/` | `npm.cmd run managed` e `npm.cmd run build` |
| Núcleo C++20 e compatibilidade Lua | `native/simulation.cpp`, `physics.cpp`, `queries.hpp`, `animation.cpp`, `lua.c` | `npm.cmd run core`, `npm.cmd run core:x64` e `npm.cmd run test:x64` |
| Processamento gráfico Web | `shaders/*.hlsl`, `engine/hlsl.ts` | `npm.cmd run shaders` e `npm.cmd run build` |
| Janela WebView2 de compatibilidade | `native/desktop.cpp` e `CMakeLists.txt` | `npm.cmd run native:webview` com CMake, Ninja e MinGW-w64 |
| Manual interno | `docs/`, `editor/help.tsx` | `npm.cmd run build` |
| Verificação completa | `tests/` | `npm.cmd run verify` ou `npm.cmd run verify -- --desktop` |
| Pacotes redistribuíveis | `scripts/release.mjs` | Após build e native, `npm.cmd run release` |
| Hub e editores independentes no Windows | `tests/windows-hub.mjs` | Após native, `npm.cmd run test:hub` abre dois editores em um perfil isolado |
| Conferir fontes do pacote e do Git | `tests/source-package.mjs` | Depois de preparar o índice e gerar os pacotes, execute `npm.cmd run test:source` |
| Conversor offline de C# | `extras/Compatibilidade` | Após build, `npm.cmd run converter` e `npm.cmd run test:converter -- --sdk` |

[Primeiros passos](docs/Primeiros-passos.md) · [Área de trabalho](docs/Area-de-trabalho.md) · [Componentes](docs/Editor.md) · [C#](docs/CSharp.md) · [Animação](docs/Animacao.md) · [Materiais](docs/Materiais.md) · [Folhas de sprites](docs/Sprites.md) · [Consultas físicas](docs/Consultas.md) · [Prefabs](docs/Prefabs.md) · [Arquitetura](docs/Arquitetura.md) · [Compilação](docs/Compilacao.md) · [Extensões](docs/Extensoes.md) · [Identidade visual](docs/Identidade.md)

## Escopo desta versão

O editor foi desenhado para teclado e mouse. O Player aceita gamepad. A Web também aceita toque. A física resolve caixas, círculos, esferas e cápsulas, com a orientação do objeto e colisão contínua linear e angular opcional. O editor Windows usa modelos GLB e inclui importadores para FBX, glTF local e OBJ com as limitações descritas nos guias. Os projetos ficam em memória e a gravação pelo editor é limitada a 96 MiB. A exportação cobre Web e Windows x64. Recursos como publicação nativa para celulares, serviço de matchmaking pela internet, edição de esqueletos e física de veículos ficam fora desta versão.

Abra somente projetos de origem conhecida e revise o código antes de jogar. Não guarde senhas ou chaves privadas em projetos que vá distribuir. O arquivo do jogo pode ser inspecionado.

## Licença

O código original, os exemplos e os desenhos distribuídos estão sob a [licença MIT](LICENSE). Podem ser estudados, modificados e redistribuídos com os avisos aplicáveis. As dependências têm suas próprias licenças em `licenses/` e nos avisos que acompanham o aplicativo. A Somnium é um projeto independente. O repositório não inclui código, ferramentas ou recursos da Unity.

Para modificar ou contribuir, consulte [CONTRIBUTING.md](CONTRIBUTING.md).
