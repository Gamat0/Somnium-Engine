// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static readonly string[] LessonNames = ["Conheça a cena","Materiais e iluminação","Dê vida a um objeto","Jogue e compartilhe",
        "Construa um cenário 3D","Crie uma animação 2D","Do código à partida","Compartilhe os arquivos de criação",
        "Anime o Lume","Traga uma cena e controle o voo","Componha o bosque","Jogue em equipe","Teste a colisão contínua","Compare materiais e volumes","Farol da Enseada","Giro e inércia","Oficina de luz e movimento"];
    static readonly string[] StudyKeys = ["hangar", "observatory", "forest", "duet", "impact", "pipelines", "skybox", "torque", "pendulum"];
    static readonly string[] StudyScripts = ["Piloto.cs", "Vagalume.cs", "Lanternas.cs", "Farol.cs", "Impacto.cs", "Perfis.cs", "CicloSolar.cs", "Rotores.cs", "Oficina.cs"];
    int lesson = -1, lessonStep;
    int lessonDone;
    void ResetLessons() { compactLessonList = false; lesson = -1; lessonDone = 0; lessonStep = 0; tutorials.Offset = 0; }
    void LessonMenu()
    {
        var entries = LessonNames.Take(8).Select((name, i) => (name, (Action)(() => OpenLesson(i))));
        MenuAt(entries.Append(("Abrir projeto   /   Bosque das Lanternas…", (Action)(() => { if (CanEdit) Template("forest"); })))
            .Append(("Abrir projeto   /   Observatório e Vagalumes…", (Action)(() => { if (CanEdit) Template("observatory"); })))
            .Append(("Abrir projeto   /   Hangar do Lume…", (Action)(() => { if (CanEdit) Template("hangar"); })))
            .Append(("Abrir projeto   /   Faróis do Céu…", (Action)(() => { if (CanEdit) Template("duet"); })))
            .Append(("Abrir projeto   /   Laboratório de impactos…", (Action)(() => { if (CanEdit) Template("impact"); })))
            .Append(("Abrir projeto   /   Bancada de torque…", (Action)(() => { if (CanEdit) Template("torque"); })))
            .Append(("Abrir projeto   /   Oficina de luz e movimento…", (Action)(() => { if (CanEdit) Template("pendulum"); })))
            .Append(("Abrir projeto   /   Laboratório de luz…", (Action)(() => { if (CanEdit) Template("pipelines"); })))
            .Append(("Abrir projeto   /   Farol da Enseada…", (Action)(() => { if (CanEdit) Template("skybox"); })))
            .Append(("Guia completo", Guide)));
    }
    void OpenLesson(int index)
    {
        if (index < 0 || index >= LessonNames.Length) return;
        if (index >= 8 && !project.Objects("scripts").Any(f => f.S("name") == StudyScripts[index - 8]))
        {
            if (CanEdit) Template(StudyKeys[index - 8]);
            return;
        }
        maximizedDock = null;
        lesson = index; lessonStep = 0; tutorials.Offset = 0; showLessons = true;
        LayoutEditor(); tutorials.Invalidate();
    }
    void WelcomeStudy(string key)
    {
        int study = Array.IndexOf(StudyKeys, key);
        if (study < 0) return;
        OpenLesson(8 + study);
        if (key == "hangar") PickEntity(scene.Objects("entities").FirstOrDefault(e => e.S("name") == "Lume").S("id"));
        if (key == "impact") PickEntity(scene.Objects("entities").FirstOrDefault(e => e.S("name") == "Cápsula azul").S("id"));
        if (key == "torque") PickEntity(scene.Objects("entities").FirstOrDefault(e => e.S("name") == "Rotor 0").S("id"));
        if (key == "pendulum")
        {
            var script = project.Objects("scripts").FirstOrDefault(f => f.S("name") == StudyScripts[study]);
            var commands = scene.Objects("entities").FirstOrDefault(e => e.Objects("components").Any(c => c.S("script") == script.S("id")));
            if (commands != null) PickEntity(commands.S("id"));
        }
        if (key == "pipelines") PickEntity(scene.Objects("entities").FirstOrDefault(e => e.S("name") == "URP-Lit").S("id"));
        if (key == "duet") PickEntity(scene.Objects("entities").FirstOrDefault(e => e.S("name") == "Equipe").S("id"));
        if (key == "skybox")
        {
            ShowFolder("models");
            if (!hasBrowserZoom) SetAssetSpacing(lastGridSize);
            SelectStudySun();
        }
    }
    void SelectStudySun()
    {
        // A luz pode ter sido renomeada ou substituída no Ambiente.
        var sun = scene.Objects("entities").Where(o => o["light"].S("type") == "sun")
            .OrderByDescending(o => o.S("id") == scene.S("sun"))
            .ThenByDescending(o => o.S("id") == gpu?.SunId).FirstOrDefault();
        if (sun == null) { Log("Em Luzes e efeitos, abra Ambiente e crie uma luz direcional."); return; }
        search.Clear();
        inspectLocked = false;
        expanded.Add("light");
        currentTool = SceneTool.Rotate;
        sceneLight = sceneSky = true;
        PickEntity(sun.S("id"));
        ViewTab(false);
    }
    void EndLesson()
    {
        compactLessonList = space.Width < 1270;
        lesson = -1; tutorials.Offset = 0;
        LayoutEditor(); tutorials.Invalidate();
    }
    sealed record LessonStep(string Title, string Body, string Label, Action Run, bool CanStop = false);
    IReadOnlyList<LessonStep> Instructions(int index)
    {
        var objects = scene.Objects("entities").ToList();
        var block = objects.Find(o => o.S("name") == "01_Bloco_Verde") ?? objects.Find(o => !o.B("locked") && SupportsMaterial(o["mesh"])) ?? objects.FirstOrDefault();
        var animated = objects.Find(o => o["animator"] != null) ?? block;
        var script = project.Objects("scripts").FirstOrDefault();
        var material = project.Objects("materials").FirstOrDefault(m => m.S("name") == "Material_Lua") ?? project.Objects("materials").FirstOrDefault();
        var light = objects.Find(o => o["light"] != null);
        void Select(JsonObject? obj) { if (obj == null) return; inspectLocked = false; PickEntity(obj.S("id")); ViewTab(false); }
        void OpenStudyCode()
        {
            var source = project.Objects("scripts").FirstOrDefault(f => f.S("name") == StudyScripts[index - 8]);
            if (source != null) EditScript(source);
        }
        void FindInScene(string sceneName, string filter)
        {
            var target = project.Objects("scenes").FirstOrDefault(s => s.S("name") == sceneName);
            if (target == null) { Log("Cena não encontrada. Confira o nome " + sceneName + "."); return; }
            if (target != scene) SelectScene(target.S("id"));
            showHierarchy = showInspector = true;
            search.Text = filter;
            Select(scene.Objects("entities").FirstOrDefault(HierarchyFilter(filter)));
        }
        return index switch
        {
            0 => [
                new("Explore a hierarquia","À esquerda ficam os objetos da cena. Use as setas ao lado dos nomes para abrir e fechar grupos.",
                    "Selecionar "+block.S("name","a cena"),()=>Select(block)),
                new("Aproxime a câmera","Use F para enquadrar o objeto selecionado. Gire em torno dele com Alt e o botão esquerdo. A roda aproxima ou afasta.",
                    "Enquadrar o objeto",()=>{Select(block);FocusSelection();}),
                new("Experimente as ferramentas","W move, E gira e R altera a escala. Arraste um eixo colorido ou edite os valores no Inspetor. Ctrl + Z desfaz a última alteração.",
                    "Mostrar o Inspetor",()=>{RevealInspector();Select(block);}),
                new("Confira o enquadramento","A aba Jogo usa a câmera principal. Volte à aba Cena para continuar editando.",
                    "Ver pela câmera do jogo",()=>ViewTab(true))],
            1 => [
                new("Biblioteca de materiais","Em Projeto, abra Assets e a pasta Materiais. Cada material pode ser usado por vários objetos.",
                    "Abrir Materiais",()=>ShowFolder("materials")),
                new("Ajuste a superfície","Escolha uma cor, mude a suavidade e gire a prévia com o mouse. As malhas que usam este material são atualizadas juntas.",
                    material==null?"Criar material…":"Inspecionar "+material.S("name"),()=>{if(material==null)NewMaterial();else ChooseMaterial(material.S("id"));}),
                new("Aplique a uma malha","Selecione um objeto e dê dois cliques em um material. Você também pode arrastar um material da pasta até uma malha na cena.",
                    "Selecionar uma malha",()=>Select(block)),
                new("Experimente a luz","No Inspetor, altere a cor ou a intensidade da luz. Na cena, use o ícone do sol para visualizar a iluminação.",
                    light==null?"Criar luz":"Selecionar luz",()=>{if(light==null)CreateEntity("light");else Select(light);})],
            2 => [
                new("Anime um objeto","Escolha um objeto. Abra Animação e use a linha do tempo para inserir quadros-chave de posição, rotação ou escala.",
                    "Abrir Animação",()=>{Select(animated);OpenAnimation();}),
                new("Crie uma regra","Escolha um evento e uma ação. Por exemplo, mostre uma mensagem no início da partida.",
                    "Editar regras",()=>{Select(objects.Find(o=>o.A("rules").Count>0)??block);OpenRules();}),
                new("Explore os scripts C#","Abra um arquivo na pasta Scripts. Campos públicos ou serializados podem ser configurados por instância no Inspetor.",
                    script==null?"Criar script…":"Abrir "+script.S("name"),()=>{if(script==null)NewScript();else EditScript(script);}),
                new("Confira a compilação","Use Ctrl + Enter para compilar. O Console exibe os diagnósticos. Dê dois cliques em um erro para ir até a linha correspondente.",
                    "Compilar scripts",CompileScripts)],
            4 => [
                new("Crie uma peça","Em uma cena 3D, escolha uma forma e ajuste seus pontos. Use Aplicar para levar a malha ao projeto.",
                    "Abrir Modelagem",OpenModeling),
                new("Pinte sobre o terreno","Use uma superfície estática como chão. Escolha a peça que deseja repetir e ajuste a distância mínima entre as cópias.",
                    "Abrir Pincel de objetos",OpenScatter),
                new("Desenhe de perto e de longe","Na prévia do pinheiro, arraste a régua colorida. Observe os triângulos em cada nível. Inserir exemplo adiciona a árvore à cena.",
                    "Explorar níveis de detalhe",OpenLevels),
                new("Compare os custos","Enquadre a peça e afaste a câmera. Abra o Profiler para comparar os desenhos e o tempo da GPU. Amplie a área inferior para ver mais medições.",
                    "Abrir Profiler",ShowProfiler)],
            5 => [
                new("Monte uma sequência","No Atlas de sprites, escolha imagens em ordem, ajuste o tamanho das células e experimente a velocidade de reprodução.",
                    "Montar um atlas",OpenAtlas),
                new("Ajuste a grade","Se sua imagem já contém todos os quadros, escolha o arquivo e indique as colunas, as linhas e o primeiro quadro.",
                    "Abrir Editor de sprites",OpenSprite),
                new("Anime a posição","Adicione duas chaves de posição em instantes diferentes. Use Espaço na janela de animação para visualizar a trajetória.",
                    "Abrir Animação",OpenAnimation)],
            6 => [
                new("Comece com um exemplo","Selecione um objeto, abra um modelo de componente e revise a classe C#. Só Aplicar no editor de código cria o arquivo.",
                    "Escolher um componente",OpenComponentTemplates),
                new("Controle as entradas","Escolha ações de entrada nas configurações do projeto. Use no script o mesmo nome cadastrado e confira os controles da partida.",
                    "Configurar projeto",ProjectProperties),
                new("Observe os campos","Abra o Monitor C# e avance alguns passos. Confira o objeto e o valor dos campos na simulação.",
                    "Abrir Monitor C#",OpenScriptMonitor),
                new("Repita uma partida","Grave as entradas e reproduza o trecho. Assim você pode comparar o mesmo percurso depois de editar o comportamento.",
                    "Abrir testes de jogo",OpenPlayTests)],
            7 => [
                new("Separe as fontes","Salve em uma pasta nova. A Somnium cria um índice e uma árvore Assets. Inclua ambos ao trabalhar com Git.",
                    "Salvar em pasta…",ExportTree),
                new("Crie um ponto de partida","Use a câmera inicial para a capa. Salvar como modelo coloca no Hub uma base que pode ser reutilizada sem modificar o original.",
                    "Salvar como modelo…",SaveAsTemplate),
                new("Distribua uma parte","Selecione os recursos num pacote e revise as dependências que o acompanham. Confira as licenças dos itens antes de compartilhar.",
                    "Gerenciar pacotes",OpenPackages),
                new("Estude e modifique a engine","No guia, procure Compilar e modificar a Somnium. A licença MIT e o guia para contribuir estão em Projeto livre.",
                    "Abrir guia offline",Guide)],
            8 => [
                new("Os clipes do Lume","O robô foi criado no Blender e convertido de FBX. Selecione Lume e abra Clipe na Malha. Alterne entre VOAR e ACENAR para ver o movimento na Cena.",
                    "Selecionar Lume",()=>{expanded.Add("mesh");FindInScene("Hangar 07","nome:Lume");}),
                new("Ajuste o aceno","No componente Piloto, mude mistura de 0,32 para 0,8 segundo. O script usa CrossFadeInFixedTime e volta ao voo perto do fim do gesto.",
                    "Abrir Piloto.cs",OpenStudyCode),
                new("Pilote o robô","Gire com A e D. Ajuste a altura com W e S. Use Espaço para acenar e R para começar de novo. Esc volta ao editor.",
                    game==null?"Jogar agora":"Parar jogo",Play,true),
                new("Use um modelo seu","Abra Recursos e importe um FBX ou GLB com clipes. Consulte o guia para recriar o Lume, conferir pesos e adaptar o script aos nomes do seu modelo.",
                    "Ler sobre FBX",()=>GuideChapter("FBX-Windows.md"))],
            9 => [
                new("Do 3D ao 2D","Este projeto veio de duas cenas em texto. Na primeira, o script MovimentoOrbital controla Planeta. Veja a referência ao objeto Praça no Inspetor.",
                    "Localizar Planeta",()=>FindInScene("Observatório","t:MovimentoOrbital")),
                new("Encontre o jogador","A busca combina o nome do script com o tipo de corpo. A estrela maior tem um Rigidbody2D. Use t:SpriteRenderer is:trigger para localizar as oito luzes.",
                    "Abrir Vagalumes",()=>{expanded.Add("collider");FindInScene("Vagalumes","t:Vagalume t:Rigidbody2D");}),
                new("Impulso e coleta","Voe com Espaço e use A e D ou as setas para reunir as luzes. Ao completar a coleta o script desliga a gravidade e amplia o sprite. Volte com Esc.",
                    game==null?"Voar agora":"Parar jogo",()=>{if(game==null) FindInScene("Vagalumes","t:Vagalume");Play();},true),
                new("Da entrada ao contato","No código convertido, encontre AddForce e OnTriggerEnter2D. Experimente mudar o impulso ou a cor de cada coleta.",
                    "Abrir Vagalume.cs",OpenStudyCode),
                new("Traga seus arquivos","Abra uma cena de texto, um prefab ou um pacote .unitypackage. Confira os avisos e as dependências antes de importar. Cancelar mantém o projeto como está.",
                    "Importar da Unity…",ImportTextScene)],
            10 => [
                new("Três cenas, uma partida","Abra Compor cenas. A praça é a cena principal. O arvoredo e as lanternas são adicionados ao cenário. Compare a prévia com e sem cada parte.",
                    "Compor cenas",OpenComposition),
                new("Luzes com C#","O componente Lanternas usa SceneManager para carregar e remover a cena de iluminação. Examine como a tecla L altera as luzes durante o jogo.",
                    "Abrir Lanternas.cs",OpenStudyCode),
                new("Entre no bosque","Use WASD para andar e Espaço para pular. Ligue e desligue as lanternas com L enquanto busca os quatro cristais. Esc volta ao editor.",
                    game==null?"Jogar agora":"Parar jogo",()=>{if(game==null)FindInScene("Praça","t:Lanternas");Play();},true),
                new("Monte seu próprio cenário","Separe o cenário em partes, escolha o deslocamento de cada uma e confira as referências. O guia explica como carregar ou remover cenas em C#.",
                    "Ler sobre cenas aditivas",()=>GuideChapter("Cenas-aditivas-Windows.md"))],
            11 => [
                new("Dois pilotos, um objetivo","Pressione F5. Use WASD para o primeiro piloto e as setas para o segundo. Coletem os quatro núcleos dourados e ocupem os dois faróis ao mesmo tempo.",
                    game==null?"Jogar no teclado":"Parar jogo",Play,true),
                new("Prepare uma sala","Use F6. Escolha Criar sala na rede e controles individuais. Para jogar em computadores diferentes, escolha o endereço da rede local. Copie o convite para o outro jogador.",
                    "Multiplayer   F6",ShowMatchWindow,true),
                new("Controle as vagas","O anfitrião lê Multiplayer.GetPlayer para controlar cada robô. Veja como tratar saídas e entradas sem mudar a posição dos demais pilotos.",
                    "Abrir Farol.cs",OpenStudyCode),
                new("Leve o jogo à sua equipe","Exporte uma única cópia do jogo e compartilhe a pasta completa. F6 também abre a sala no Jogar.exe.",
                    "Ler sobre multiplayer",()=>GuideChapter("Multiplayer-Windows.md"))],
            12 => [
                new("Três pistas, um disparo","Pressione F5 e depois Espaço. A cápsula coral salta a barreira fina. A azul para na parede. A verde rebate. Os sensores atingidos ficam verdes. R repõe a experiência.",
                    game==null?"Iniciar experiência":"Voltar à edição",Play,true),
                new("Mude a resposta","Antes de disparar, use I para alternar a colisão com a parede da pista azul. O traço claro prevê onde a cápsula vai parar. Pressione Espaço para lançar e R para reiniciar. Pare o jogo antes de editar a velocidade ou a restituição da Parede 2.",
                    "Inspecionar cápsula azul",()=>{expanded.Add("collider");Select(objects.Find(o=>o.S("name")=="Cápsula azul"));}),
                new("Acompanhe os contatos","Os três objetos usam o mesmo MonoBehaviour. Compare OnTriggerEnter e OnCollisionEnter com as mensagens do Console.",
                    "Abrir Impacto.cs",OpenStudyCode),
                new("Colisão em um passo","Veja como configurar a física para 2D e 3D. A aproximação por subpassos e a varredura contínua têm custos e resultados diferentes.",
                    "Ler sobre física",()=>GuideChapter("Fisica-Avancada-Windows.md"))],
            13 => [
                new("Uma cena em três perfis","Use F5 e alterne com Espaço ou 1, 2 e 3. Compare os mesmos seis materiais sem volume, com o perfil URP e com o perfil HDRP convertidos para a Somnium.",
                    game==null?"Comparar os perfis":"Voltar à edição",Play,true),
                new("Ajuste o ambiente","Abra o perfil URP e altere o peso do volume. Compare a área iluminada, a cor das sombras e o escurecimento nas bordas.",
                    "Editar volume URP",()=>{FindInScene("Volume URP","");OpenVolumes();}),
                new("Mude o material em C#","M acende e apaga a esfera URP-Lit. O script guarda os valores iniciais e altera a emissão HDR, o metal e a suavidade durante a partida.",
                    "Abrir Perfis.cs",OpenStudyCode),
                new("Converta seus materiais","Consulte os mapas e efeitos suportados e as diferenças em relação aos renderizadores de origem.",
                    "Guia de conversão",()=>GuideChapter("Pipelines-Unity-Windows.md"))],
            14 => [
                new("Gire a luz direcional","Selecione o Sol e use E na Cena. Gire o eixo X para mudar a altura e o Y para mudar a direção. Observe a sombra do farol e o disco solar no Skybox.",
                    "Selecionar e girar o Sol",SelectStudySun),
                new("Ajuste o Skybox","Em Ambiente, confira se Sol aponta para a luz direcional. Altere o diâmetro do disco, reduza as nuvens e compare a bruma no horizonte.",
                    "Abrir Ambiente",()=>{inspectLocked=false;PickEntity("");OpenEffects();}),
                new("Do amanhecer à noite","Em Play, 1, 2, 3 e 4 fixam manhã, meio-dia, entardecer e noite. Ajuste com ← e →. Espaço pausa ou retoma o ciclo. H mostra a ajuda. Esc volta ao editor.",
                    game==null?"Iniciar ciclo solar":"Voltar à edição",Play,true),
                new("Anime o sol em C#","Em Iluminar, veja como o script gira a luz de RenderSettings.sun e acende as balizas à noite. Experimente reduzir a duração do ciclo de 90 para 30 segundos.",
                    "Abrir CicloSolar.cs",OpenStudyCode),
                new("Explore a enseada","Na grade de Modelos, identifique o veleiro e a torre do farol. Arraste uma peça para a cena e pressione F para enquadrá-la.",
                    "Mostrar modelos em grade",()=>{if(!showProject)TogglePane("project");ShowFolder("models");SetAssetSpacing(64);}),
                new("Crie seu próprio céu","Ajuste a exposição e a tonalidade ou experimente um panorama de 360°. O guia mostra como escolher o sol pelo Inspetor e pelo C#.",
                    "Guia do Skybox",()=>GuideChapter("Skybox-Windows.md"))],
            15 => [
                new("Três rotores, o mesmo impulso","Pressione F5 e compare os graus por segundo. Espaço aumenta o giro, V aplica um impulso no sentido oposto e B freia. R reinicia a bancada.",
                    game==null?"Iniciar a bancada":"Voltar à edição",Play,true),
                new("Mude a inércia","Pare a reprodução e altere a massa do rotor verde. Com a inércia automática, duplicar a massa reduz pela metade a resposta ao impulso.",
                    "Inspecionar rotor",()=>{expanded.Add("rigidbody");Select(objects.Find(o=>o.S("name")=="Rotor 0"));}),
                new("Compare a interpolação","Durante o jogo, alterne I para comparar as poses diretas, interpoladas e extrapoladas. Confira em Rotores.cs como o torque e a leitura em graus por segundo funcionam.",
                    "Abrir Rotores.cs",OpenStudyCode),
                new("Experimente outro pivô","Ajuste o centro de massa e o tensor de inércia para mudar o eixo do giro e a resposta à força.",
                    "Ler sobre torque",()=>GuideChapter("Fisica-Avancada-Windows.md"))],
            16 => [
                new("Motor e mola","No Inspetor, ajuste a velocidade e a amplitude em Comandos. Inicie a oficina e pressione Espaço para soltar o motor e centralizar a mola. Pressione de novo para retomar.",
                    game==null?"Iniciar a oficina":"Voltar à edição",Play,true),
                new("Compare os pêndulos","Abra Física e filtre por dobradiças. Selecione cada pêndulo para identificar qual usa motor e qual usa mola. Pause o jogo e avance um passo de cada vez.",
                    "Abrir Física",ShowBodyDiagnostics,true),
                new("Luzes e sombras","Clique na aba Jogo. L alterna entre bordas rígidas e suaves. S alterna a intensidade entre 50% e 100%. Em Sombras, confira quais luzes entraram no atlas.",
                    "Abrir Sombras",ShowShadowDiagnostics,true),
                new("Entenda os comandos","Pare o jogo e abra Oficina.cs. Em Inverter, compare a velocidade do motor com a posição de retorno da mola. Em Update, veja como as teclas mudam as duas luzes.",
                    "Abrir Oficina.cs",OpenStudyCode)],
            _ => [
                new("Teste a cena",project.S("goal","Use F5 para iniciar e parar. As alterações de jogo ficam separadas da edição."),
                    game==null?"Jogar agora":"Parar jogo",Play,true),
                new("Ajuste o projeto","Defina o nome, as dimensões, as entradas e o volume. Use a barra de ferramentas para interromper o jogo antes de editar.",
                    "Configurar projeto…",ProjectProperties),
                new("Guarde uma cópia","Use Ctrl + S para salvar. O arquivo .somnium inclui as cenas, os recursos e o código-fonte dos scripts.",
                    "Salvar como…",()=>Save(true)),
                new("Compartilhe seu jogo","Exporte o jogo e distribua a pasta completa. O executável precisa das bibliotecas, dos shaders e dos dados que estão ao lado dele.",
                    "Exportar jogo…",Export)]
        };
    }
    int hiddenCourses;
    readonly Dictionary<string,Bitmap> studyThumbnails = [];
    void CourseImage(Graphics graphics, string key, Rectangle r)
    {
        if (!studyThumbnails.TryGetValue(key, out var image))
        {
            var path = Library(key + ".png");
            if (!File.Exists(path)) return;
            using var full = Image.FromFile(path);
            studyThumbnails[key] = image = new Bitmap(full, new Size(64,36));
        }
        graphics.DrawImage(image,r);
    }
    void PaintCourseList(Sheet s)
    {
        int w = s.W, complete = System.Numerics.BitOperations.PopCount((uint)lessonDone);
        int available = Math.Max(1,s.H-24);
        // Ajuste as linhas à altura útil sem trocar a posição dos grupos ao recolhê-los.
        int Fit(int min, int max) => min + (max-min)*Math.Clamp(available-533,0,426)/426;
        int header = Fit(61,96), groupRow = Fit(24,35), lessonRow = Fit(20,33), studyRow = Fit(22,49);
        int content = header+3*groupRow+Fit(42,53);
        for(int i=0;i<LessonNames.Length;i++)
            if((hiddenCourses & (1<<Math.Min(2,i/4)))==0) content+=i<8 ? lessonRow : studyRow;
        tutorials.Clamp(content,available);
        int y = 24-tutorials.Offset, clipW = w-(content>available?10:0);
        Rectangle panel = new(0,24,clipW,available);
        void Target(Rectangle r,string label,Action run)
        {
            var visible = Rectangle.Intersect(r,panel);
            if(visible.Width>0 && visible.Height>0) s.Area(visible,label,run);
        }
        var clip = s.G.Save();
        s.G.SetClip(panel);
        s.Fill(new(0,y,clipW,header-3),Chrome.Row);
        s.Label("Trilha de criação",new(15,y+Fit(1,9),clipW-31,26),Chrome.Light,15,true);
        s.Label($"{complete} de {LessonNames.Length} aulas concluídas",new(15,y+Fit(25,35),clipW-30,22),Chrome.Text,12);
        for (int i=0;i<LessonNames.Length;i++)
        {
            int x = 15+i*(clipW-30)/LessonNames.Length, end = 15+(i+1)*(clipW-30)/LessonNames.Length;
            s.Fill(new(x,y+Fit(49,65),end-x-2,4),(lessonDone & (1<<i))!=0?Success:Chrome.Button,1);
        }
        y+=header;
        string[] groups = ["Primeiros passos","Criação e código","Estudos práticos"];
        string[] symbols = ["scene","material","component","play","cube","animation","script","package"];
        for(int group=0;group<3;group++)
        {
            int groupId = group;
            bool expanded = (hiddenCourses & (1<<group))==0;
            int start = group*4, end = group==2 ? LessonNames.Length : start+4;
            var head = new Rectangle(0,y,clipW,groupRow-2);
            s.Fill(head,s.Hot(head)?Chrome.Button:Chrome.Head);
            s.Icon(expanded?"drop":"right",9,y+(head.Height-14)/2,14,Chrome.Text);
            s.Label(groups[group],new(30,y,clipW-63,head.Height),Chrome.Light,12.5f,true);
            s.Label((end-start).ToString(),new(clipW-28,y,18,head.Height),Chrome.Quiet,12,false,1);
            Target(head,groups[group],()=>{hiddenCourses ^= 1<<groupId; tutorials.Invalidate();});
            y+=groupRow;
            if(!expanded) continue;
            for(int i=start;i<end;i++)
            {
                int n=i,h=i<8?lessonRow:studyRow;
                var r = new Rectangle(5,y,clipW-10,h-1);
                if (r.IntersectsWith(panel))
                {
                    bool done = (lessonDone & (1 << i))!=0;
                    if(s.Hot(r))s.Fill(r,Chrome.Selected,3);
                    int labelX = 44;
                    if(i>=8 && clipW>=270)
                    {
                        int height = Math.Min(36,h-5), width = height*16/9;
                        CourseImage(s.G,StudyKeys[i-8],new(14,y+(h-height)/2,width,height));
                        labelX=24+width;
                    }
                    else s.Icon(i<8?symbols[i]:StudyKeys[i-8]=="skybox"?"sun":"book",16,y+(h-16)/2,16,Chrome.Text);
                    s.Label(LessonNames[i],new(labelX,y,clipW-labelX-33,h),done?Success:Chrome.Light,12.5f);
                    s.Icon(done?"check":"right",clipW-26,y+(h-14)/2,14,done?Success:Chrome.Quiet);
                    Target(r,LessonNames[i],()=>OpenLesson(n));
                }
                y+=h;
            }
        }
        var guide = new Rectangle(12,y+Fit(5,10),clipW-24,31);
        s.Fill(guide,s.Hot(guide)?Chrome.Over:Chrome.Button,3);
        s.Label("Guia do Windows    F1",guide,Chrome.Light,12.5f,false,1);
        Target(guide,"Abrir guia do Windows",Guide);
        s.G.Restore(clip);
        s.Scrollbar(new(w-10,24,10,available),content,tutorials.Offset,v=>{tutorials.Offset=v;tutorials.Invalidate();});
    }
    void PaintLessons(Sheet s)
    {
        s.Fill(s.Bounds, Chrome.Body); s.Fill(new(0, 0, s.W, 24), Chrome.Black);
        s.Tab(0, 103, "Tutoriais", "tutorial", true, tutorials.Focused, EndLesson);
        s.IconButton("more", new(s.W - 22, 1, 21, 22), "Opções dos tutoriais", () => MenuAt([
            ("Ver tutoriais",EndLesson),("Guia do Windows",Guide),("Ocultar painel",()=>TogglePane("lessons"))]));
        int w = s.W;
        if (lesson < 0)
        {
            PaintCourseList(s);
            return;
        }
        var steps = Instructions(lesson);
        int at = Math.Clamp(lessonStep, 0, steps.Count - 1);
        var step = steps[at];
        var state = s.G.Save();
        s.G.SetClip(new Rectangle(0, 24, w, s.H - 24));
        int start = 33 - tutorials.Offset;
        s.IconButton("left", new(8, start, 24, 20), "Todos os tutoriais", EndLesson);
        s.Label(LessonNames[lesson], new(34, start, w - 78, 22), Chrome.Light, 13, true);
        s.Label($"{at + 1}/{steps.Count}", new(w - 40, start, 36, 22), Chrome.Quiet, 12);
        int unit = (w - 29) / steps.Count;
        for (int i = 0; i < steps.Count; i++)
        {
            int n = i; var r = new Rectangle(15 + unit * i, start + 30, unit - 3, 4);
            s.Fill(r, i <= at ? Chrome.Highlight : Chrome.Button);
            s.Area(new(r.X, r.Y - 4, r.Width, 12), "Etapa " + (i + 1), () => { lessonStep = n; tutorials.Invalidate(); });
        }
        s.Label(step.Title, new(15, start + 49, w - 30, 29), Chrome.Light, 15, true);
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;
        var font = Face(13.5f); int height = TextRenderer.MeasureText(s.G, step.Body, font, new(w - 35, 2000), flags).Height;
        TextRenderer.DrawText(s.G, step.Body, font, new Rectangle(15, start + 84, w - 35, height + 4), Chrome.Text, flags);
        int b = start + height + 106;
        s.Button(step.Label, new(15, b, w - 35, 26), step.Label, CanEdit || step.CanStop && !busy ? step.Run : null, true);
        int half = (w - 41) / 2;
        s.Button("Anterior", new(15, b + 43, half, 24), "Etapa anterior", at > 0 ? () => { lessonStep--; tutorials.Offset = 0; tutorials.Invalidate(); } : null);
        s.Button(at == steps.Count - 1 ? "Concluir" : "Próximo", new(21 + half, b + 43, half, 24), "Avançar", () =>
        {
            if (at == steps.Count - 1) { lessonDone |= 1 << lesson; EndLesson(); }
            else { lessonStep++; tutorials.Offset = 0; tutorials.Invalidate(); }
        });
        s.G.Restore(state);
        int total = b + tutorials.Offset + 60;
        int old = tutorials.Offset; tutorials.Clamp(total, s.H - 24);
        if (old != tutorials.Offset) tutorials.Invalidate();
        s.Scrollbar(new(w - 10, 24, 10, s.H - 24), total, tutorials.Offset, v => { tutorials.Offset = v; tutorials.Invalidate(); });
    }
}
