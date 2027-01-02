# Somnium para Windows

Abra **Somnium.Hub.exe** ou **Somnium.exe** na pasta extraída. O editor funciona offline em Windows x64 com Direct3D 12. Se precisar de renderização por software, use `Somnium.exe --warp`. Esse modo costuma ser mais lento.

## Experimente a simulação

Em **Tutoriais**, abra a [Oficina de luz e movimento](Oficina-de-luz-Windows.md) e clique em **Jogar**. Observe os dois pêndulos e teste **Espaço**, **L** e **S**. Para abri-la pela linha de comando use `Somnium.Editor.exe --oficina`.

## Encontrar objetos e ajustar o editor

- Em **Cena → Ajustes da grade e do encaixe**, escolha [Grade e encaixe](Grade-Windows.md) para posicionar uma seleção ou encaixar dois vértices.
- Em **GameObject → Luz local 2D**, ilumine uma parte de um sprite. Confira como [regular o cone no Inspetor](Luz-local-Inspector.md).

Quem vem da Unity pode escolher o [perfil de atalhos](Atalhos-Windows.md) em **Editar → Atalhos de teclado**. Leia o aviso sobre os números dos conjuntos antes de trocar. Ao importar um projeto, confira os [níveis de qualidade](Pipeline-da-Unity-Windows.md) e a conversão da [iluminação de sprites](Luz-2D-Windows.md).

- Pressione **Ctrl+K**, digite `h:t:Light` e use **Enter** para enquadrar uma luz. Para localizar o objeto sem mover a vista, use **Ctrl+Enter**.
- Abra **Layout → Cena e jogo em colunas**, ajuste o divisor e experimente **9:16** na [vista Jogo](Vista-Jogo-Windows.md). Dê duplo clique em uma aba para ampliar o painel. Veja como [salvar a disposição](Busca-e-paineis-Windows.md).
- Na aba **Cena**, use [2D](Vista-2D-Windows.md) para editar no plano XY e **Ctrl+B** para abrir os favoritos de câmera. Na [Hierarquia](Hierarquia-Windows.md), selecione vários objetos e pressione **F2** para conferir os novos nomes antes de aplicar.
- Use [pesquisas favoritas](Painel-Projeto-Windows.md) para localizar os recursos de uso frequente. As setas do [Inspetor](Componentes-Windows.md) voltam às seleções anteriores.

## Explorar uma cena em 3D

Em perspectiva, segure o botão direito na vista **Cena** e mova o mouse. Use **WASD** para voar, **Q** para descer e **E** para subir. A roda muda a velocidade e **Shift** durante o voo acelera o movimento. Solte o botão ou pressione **Esc** para sair. Use **Num 5** para mudar para 3D ortográfico. Nessa projeção, o botão direito orbita ao redor do pivô. Veja o [guia da câmera](Navegacao-Windows.md) para ajustar os controles.

Para experimentar o [Skybox](Skybox-Windows.md), abra **Aprender → Farol da Enseada** no Hub. Selecione **Sol** e pressione **E** para girar a luz direcional. Use **F5** e as teclas **1** a **4** para comparar os horários.

Em **Tutoriais → Laboratório de luz**, pressione **F5**, selecione o perfil URP com **2** ou HDRP com **3** e use **V** para alternar o peso ou **H** para mudar a exposição. Veja os guias de [materiais e câmeras](Pipelines-Unity-Windows.md) e [volumes em C#](Volumes-CSharp.md).

No mesmo laboratório, pressione **4** para abrir **Órbita de âmbar**. Use **X** e **Z** para experimentar a [pilha de câmeras](Pilha-de-cameras.md). As teclas **G**, **N** e **I** controlam os [passes de tela](Passes-de-tela.md). O editor permite alterar a ordem e a força dos efeitos no Inspetor da câmera Base.

## Experimentar componentes C#

Abra **Projeto → Scripts** e dê dois cliques em um arquivo para editar no **VS Code**. Salve o código, volte à Somnium e confira a análise no Inspetor. Use **Ctrl+S** na Somnium para gravar o projeto. O [guia de scripts](Scripts-Windows.md) explica como escolher o editor, revisar conflitos e navegar pelos erros do Console.

Em **Ferramentas → Scripts C# → Modelos de componente**, escolha **Eventos**. O [exemplo do interruptor](Eventos-e-reuso-Windows.md) mostra como conectar dois scripts. No [Laboratório de impactos](Fisica-Avancada-Windows.md), pressione **I** antes de **Espaço** para alternar a colisão com a parede da pista azul. O traço claro prevê a parada da cápsula. **R** reinicia a simulação.

## Abrir projetos em janelas independentes

No [Hub](Hub-Windows.md), clique em um cartão de **Projetos**. Para escolher um arquivo em outro local, use **Ctrl + O** e selecione o arquivo `.somnium` ou o índice `Projeto.somnium.json` de um projeto em pasta. O Hub continua disponível enquanto o projeto abre em seu próprio processo do editor.

Se o projeto já estiver aberto, a Somnium traz a janela dele para a frente. Selecionar uma pasta de projeto ou seu índice `Projeto.somnium.json` leva ao mesmo editor.

No editor, clique no logotipo da Somnium ou escolha **Arquivo → Abrir Hub**. Para abrir outro projeto diretamente, pressione **Ctrl + O**. A janela atual permanece aberta com as alterações que você fez. Você pode fechar o Hub e continuar editando. Ao fechar um editor, as outras janelas permanecem abertas.

**Somnium.Editor.exe** abre um seletor de projeto quando iniciado sem argumentos. Para abrir um projeto por um atalho próprio, passe ao executável o caminho do arquivo ou da pasta. Na pasta do aplicativo, o comando abaixo abre o projeto usado no guia de primeiros passos, se você já o salvou no local padrão.

```powershell
$documentos = [Environment]::GetFolderPath('MyDocuments')
.\Somnium.Editor.exe "$documentos\Somnium\Projetos\Meu primeiro salto.somnium"
```

## Ajustar a gravidade

Abra **Física e navegação** e ajuste os eixos da gravidade em m/s². Em cenas novas em branco, a gravidade aponta para baixo, com Y igual a −9,81. Para testar uma aceleração lateral uniforme, experimente X igual a 2 e mantenha Y. O ajuste afeta todos os corpos sujeitos à gravidade. Use **Desfazer** para recuperar o vetor anterior.

Em 2D, **Limitar translação** controla a distância máxima em metros por passo. O valor inicial das cenas em branco é 100. O [guia de física](Contatos-e-Gravidade.md) explica como esse limite afeta os scripts.

## Primeira cena

1. No Hub, escolha **Modelos → Prisma**, [experimente um estilo com F5](Modelos-e-estilos.md), dê um nome à cópia e clique em **Criar projeto**. Use **Novo projeto → Básicos** para começar com uma cena vazia em 2D ou 3D. O assistente aceita uma pasta ou um arquivo portátil.
2. Escolha 01_Bloco_Verde na Hierarquia. Com F, enquadre o bloco. Arraste um dos eixos com W para mover, E para girar ou R para editar a escala. Ctrl + Z desfaz, Ctrl + Y refaz.
3. No Inspetor, clique em um número para digitá-lo ou arraste para modificá-lo. Na aba Projeto, abra Materiais e arraste um material para o objeto. Use o cadeado do Inspetor para mantê-lo visível enquanto troca a seleção.
4. Pressione F5 ou Ctrl + P para jogar. Use WASD ou setas para andar e Espaço para pular. Suba nos quatro blocos para pegar os cristais. Ctrl + Shift + P pausa ou continua e Ctrl + Alt + P avança um quadro em pausa. Esc solta o mouse. Clique no jogo para prendê-lo de novo. Ctrl + P ou F5 retorna à edição. A prévia usa uma cópia da cena.
5. Em Tutoriais, escolha uma das 15 aulas. Cada projeto de estudo inclui um roteiro no editor. F1 abre este guia. Aqui, Ctrl + K pesquisa os capítulos e Esc volta ao editor.

## Jogar em equipe e testar a conversão

No menu **Tutoriais**, abra **Faróis do Céu**. Jogue no mesmo teclado com WASD e setas, ou pressione **F6** e escolha **Criar sala na rede**. Leia o [guia do multiplayer](Multiplayer-Windows.md) antes de compartilhar o convite. O Player exportado para Windows também aceita F6.

No **Laboratório de impactos**, use F5 e Espaço e observe as três cápsulas. Compare o comportamento da [colisão contínua](Fisica-Avancada-Windows.md) e consulte os eventos no Console. No **Laboratório de luz**, use F5 e 1, 2 ou 3 para alternar os [perfis de volume](Pipelines-Unity-Windows.md). Abra Impacto.cs ou Perfis.cs no projeto para ver o uso de [scripts compatíveis com a Unity](API-Unity-Windows.md).

## Organizar a área de trabalho

Para migrar cenas de outro projeto, abra **Recursos > Importar da Unity**. Veja os [formatos e limites do conversor](Importar-da-Unity-Windows.md). Em Tutoriais, a opção **Observatório e Vagalumes** abre uma cópia com duas cenas de teste já convertidas.

A aba Cena usa uma câmera de edição. A aba Jogo mostra o enquadramento da câmera do projeto. Arraste uma aba para dividir a vista ou escolha Janela > Dividir área de trabalho. Ajuste as divisórias com o mouse e salve o layout no menu Janela. Em telas menores, o painel Tutoriais fica disponível pelo menu Ajuda.

Veja os guias da [Hierarquia](Hierarquia-Windows.md), do [painel Projeto](Painel-Projeto-Windows.md) e do [seletor de componentes](Componentes-Windows.md).

Use [Ctrl + K](Busca-e-paineis-Windows.md) para localizar objetos, recursos e ações. Ctrl + F ativa a busca do painel em foco na Hierarquia, no Projeto ou no Inspetor. Selecione mais de um objeto com Ctrl ou Shift. Ctrl + D duplica, F2 renomeia e Delete remove a seleção. Ctrl + Shift + A abre a busca de componentes. Experimente [buscar pelo tipo](Camadas-Windows.md) com `Rigidbody`, `SpriteRenderer` ou `AudioSource`. Ctrl + N cria uma cena. Shift + Espaço amplia o painel sob o ponteiro. F11 amplia a vista sem as barras do editor.

Use **2D** para [trabalhar no plano XY](Vista-2D-Windows.md) e **Ctrl + B** para guardar um [enquadramento da Cena](Navegacao-Windows.md). Troque para **Jogo** e use a primeira opção da barra para [experimentar outra proporção](Vista-Jogo-Windows.md).

## Salvar e recuperar

Para manter arquivos separados, escolha Arquivo > Salvar em pasta. O editor cria Projeto.somnium.json e uma árvore Assets. Ao voltar de uma IDE, use Arquivo > Recarregar pasta. Para reaproveitar a base de um jogo, escolha Arquivo > Salvar como modelo. O cartão aparece em **Modelos → Meus** no Hub.

Ctrl + S salva as alterações na pasta ou no arquivo .somnium atual. Escolha Ctrl + Shift + S para criar uma cópia. No formato portátil, o limite é 96 MiB e os recursos ficam dentro do arquivo. A pasta padrão é Documentos/Somnium/Projetos.

Ao substituir um projeto, o editor guarda a versão anterior em Documentos/Somnium/Backups. Se o arquivo portátil mudar em outro programa, o editor detecta a mudança mesmo quando o tamanho e a data permanecem iguais. Use **Salvar como** para manter as duas versões. O editor também verifica a cada minuto se há mudanças para gravar em Documentos/Somnium/Recuperação. Depois de uma interrupção, escolha Arquivo > Recuperar versão, confira a cena e salve a cópia com um novo nome.

## Ferramentas de autoria

Para encontrar uma ferramenta, pressione Ctrl + K e digite parte do nome. Nas preferências de atalhos, personalize as combinações e resolva conflitos entre comandos. Use Janela > Camadas de renderização para controlar o que aparece em cada câmera. Na Hierarquia, experimente buscar nome:Bloco ou l:0.

Para testar uma mudança sem alterar a partida gravada, abra Janela > Monitor C# durante a edição. Para examinar o quadro atual, abra o mesmo monitor durante a prévia. Consulte os capítulos Monitor C#, Ações de entrada e Testes de jogo para guardar e reproduzir sequências de comandos.

Abra Ferramentas para trabalhar com prefabs, animação, direção de cena, regras, terreno, sprites, modelagem 3D, materiais, efeitos, física, navegação e áudio. Em Scripts C#, crie um comportamento para um objeto. Ctrl + Enter verifica a compilação. Veja a saída no Console. Selecione uma mensagem para ler o texto no painel inferior ou clique duas vezes para abrir os detalhes. Aumente a altura da aba se o painel inferior estiver oculto. Em Extensões, crie comandos do próprio editor. Execute somente código de procedência conhecida.

Antes de distribuir, use Arquivo > Verificar projeto. No Profiler, F9 mostra tempos de processamento. O Depurador de quadro permite contar os desenhos e conferir a geometria por etapas.

## Criar uma distribuição

Abra Arquivo > Exportar jogo ou use Ctrl + Shift + B. Defina cena de entrada, resolução e sombras para a distribuição. Os ajustes deste perfil são feitos em uma cópia.

- Windows x64 cria uma pasta com Jogar.exe. Mantenha todos os arquivos juntos. Essa versão usa C++, HLSL e Direct3D 12.
- Windows x64 em ZIP reúne essa pasta em um arquivo compactado. Extraia antes de jogar.
- Web cria um único HTML que pode rodar offline em um navegador com WebGL 2.
- Projeto editável salva o .somnium com os componentes, scripts, ferramentas e recursos para outra pessoa continuar o trabalho.

## Controles dos jogos

- Prisma usa WASD, setas e Espaço.
- O [Bosque das Lanternas](Cenas-aditivas-Windows.md) traz uma variação do Prisma com três cenas. Abra pelo menu Tutoriais, jogue com F5 e alterne as 20 luzes locais com L.
- Em [Observatório e Vagalumes](Importar-da-Unity-Windows.md), abra a cena Vagalumes. Com A, D e Espaço, reúna as oito luzes.
- No [Hangar do Lume](FBX-Windows.md), A e D giram o robô, W e S ajustam a altura, Espaço acena e R reinicia o voo.
- Rota das Estrelas usa A e D para andar e Espaço para saltar.
- As Duas Portas usa WASD ou setas e E para interagir.
- Ilhas de Âmbar usa WASD e Espaço. Reúna os três cristais e alcance o portal.
- Órbita Zero começa pelo botão na tela ou Enter. Use A e D e dispare com Espaço ou F.
- Estação Boreal usa WASD, botão direito e movimento do mouse ou IJKL para olhar. Use E para interagir e F7 para alternar idiomas.

P pausa ou continua. R reinicia durante a pausa ou no fim da partida. F8 alterna o áudio. No jogo exportado, Esc pausa e F11 alterna a tela cheia. O progresso fica em %LOCALAPPDATA%/Somnium, separado entre prévias e jogos exportados.

## Código livre

O código da Somnium está sob licença MIT. Você pode criar, modificar e distribuir a engine e seus jogos. Preserve os avisos das bibliotecas e verifique as licenças dos recursos que importar. Consulte o capítulo Compilar e modificar a Somnium para reproduzir a distribuição. O Hub e o editor funcionam sem conta, chave de licença ou serviço de assinatura.

A Somnium tem formato próprio, uma API de C# chamada SomniumBehaviour e pacotes .somniumpack. Em Recursos > Importar da Unity, abra [pacotes .unitypackage](Pacote-Unity-Windows.md) e converta cenas em texto, prefabs e componentes compatíveis. Revise as diferenças de API e os avisos da conversão antes de jogar. Leia o capítulo [O que a Somnium 0.19.0 beta oferece no Windows](Recursos-e-limites-Windows.md) para conhecer os limites desta versão.
