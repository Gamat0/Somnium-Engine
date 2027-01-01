// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    async Task VerifyDiscovery(Action<bool, string> check)
    {
        using var session = new NativeSession { Muted = true };
        void Add(string term)
        {
            var option = ComponentChoices(ActiveEntity!).Single(t => SearchMatch(t.name, term));
            option.run();
        }
        LoadProject(Read(Library("flat.somnium")));
        CreateEntity("empty");
        string first = selected;
        Add("sprite renderer");
        Add("CircleCollider2D");
        var c = ActiveEntity!["collider"]!.AsObject();
        c["mass"] = 3;
        c["sensor"] = true;
        c["mask"] = 31;
        ActiveEntity!["name"] = "Luz do Norte";
        ActiveEntity!["tag"] = "Luz";
        check(MatchHierarchy(ActiveEntity!, "t:SpriteRenderer is:trigger tag:Luz nome:Luz do Norte -t:MeshRenderer") &&
              !MatchHierarchy(ActiveEntity!, "t:Rigidbody2D") && !MatchHierarchy(ActiveEntity!, "t:SphereCollider"),
              "Compor filtros de tipo, etiqueta, estado e nome com espaços");
        CreateEntity("empty");
        string second = selected;
        PickFromViewport(first, true);
        Add("Rigid body 2d");
        search.Text = "t:Rigidbody2D is:root";
        check(hierarchy.Count == 2 && MatchHierarchy(ActiveEntity!, "t:CircleCollider2D t:Rigidbody2D") &&
              c.N("mass") == 3 && c.N("mask") == 31 && c.B("sensor") && c.N("gravity") == 1,
              "Adicionar Rigidbody2D à seleção e manter os ajustes do círculo");
        search.Text = "t:Rigidbody2D -is:trigger";
        check(hierarchy.Count == 1 && hierarchy[0].obj.S("id") == second && MatchHierarchy(hierarchy[0].obj, "type:BoxCollider2D"),
              "Filtrar a caixa dinâmica sem o sensor");
        search.Clear();
        var valid = await session.ValidateAsync(project);
        check(valid.Item("scenes", scene.S("id"))!.Item("entities", first)!["mesh"].S("shape") == "sprite",
            "Validar os componentes criados pelo nome da API");
        History(false);
        check(scene.Item("entities", first)!["collider"].S("type") == "static" && scene.Item("entities", second)!["collider"] == null,
            "Desfazer a criação simultânea dos dois corpos");
        LoadProject(Read(Library("space.somnium")));
        CreateEntity("empty");
        Add("SphereCollider");
        Add("Rigidbody");
        Add("MeshRenderer");
        Add("AudioSource");
        check(MatchHierarchy(ActiveEntity!, "t:AudioSource t:SphereCollider t:Rigidbody t:MeshRenderer -t:SpriteRenderer") &&
            !MatchHierarchy(ActiveEntity!, "t:Rigidbody2D") && ActiveEntity!["collider"].S("shape") == "sphere",
            "Diferenciar componentes 2D e 3D na busca");
        await session.ValidateAsync(project);
        LoadProject(Read(Library("observatory.somnium")));
        WelcomeStudy("observatory");
        Instructions(lesson)[0].Run();
        check(lesson == 9 && ActiveEntity.S("name") == "Planeta", "O tutorial identifica o planeta pelo componente convertido");
        lessonStep = 1;
        Instructions(lesson)[1].Run();
        check(scene.S("name") == "Vagalumes" && ActiveEntity.S("name") == "Estrela 5", "Trocar de cena pelo tutorial e selecionar o jogador");
        search.Text = "t:SpriteRenderer is:trigger";
        check(hierarchy.Count == 8, "Oito sensores no projeto 2D convertido");
        search.Text = "t:Vagalume t:Rigidbody2D";
        check(hierarchy.Count == 1 && hierarchy[0].obj.S("name") == "Estrela 5", "Encontrar o jogador por script e corpo físico");
        PickEntity(hierarchy[0].obj.S("id"));
        DrawFrame();
        WindowShot("editor-busca");
        await VerifyWorkshopLesson(check);
        LoadProject(Read(Library("forest.somnium")));
        WelcomeStudy("forest");
        check(lesson == 10 && scene.A("additive").Count == 2 && Instructions(lesson).Count == 4,
            "Aula de cenas aditivas no bosque");
        LoadProject(Read(Library("hangar.somnium")));
        WelcomeStudy("hangar");
        check(lesson == 8 && ActiveEntity.S("name") == "Lume", "Abrir diretamente o Lume na sua aula de animação");
        Instructions(lesson)[0].Run();
        search.Clear();
        AcceptAnalysis(await ScriptAnalysis.Analyze(session, ScriptSnapshot()), false);
        DrawFrame();
        WindowShot("editor-lume");
        var mesh = ActiveEntity!["mesh"]!.AsObject();
        var asset = project.Item("assets", mesh.S("asset"))!;
        var clips = gpu!.ModelClips(asset);
        check(clips.Count == 2 && clips[0].Key == "VOAR" && clips[1].Key == "ACENAR" &&
            clips.All(c => Math.Abs(c.Seconds - 3) < .0001), "Catálogo de clipes do modelo no Inspetor");
        using (var drawing = new Bitmap(details.Width, details.Height)) details.DrawToBitmap(drawing, details.ClientRectangle);
        var button = details.Targets.Last(t => t.Tip == "Escolher animação do modelo" && t.Click != null);
        using var timer = new System.Windows.Forms.Timer { Interval = 60 };
        int attempts = 0;
        bool listed = false;
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.Cast<Form>().LastOrDefault(f => f.Text == "Clipe do modelo");
            if (dialog == null) { if (++attempts > 20) timer.Stop(); return; }
            timer.Stop();
            try
            {
                var search = dialog.Controls.OfType<TextBox>().Single();
                var rows = dialog.Controls.OfType<ListBox>().Single();
                search.Text = "acenar";
                listed = rows.Items.Count == 1 && rows.Items[0]!.ToString()!.Contains("3 s");
                dialog.DialogResult = DialogResult.OK;
            }
            finally { dialog.Close(); }
        };
        timer.Start();
        details.Exercise(new Point(button.Area.Left + 5, button.Area.Top + 5));
        timer.Stop();
        check(listed && mesh.S("clip") == "ACENAR", "Escolher ACENAR pelo nome no menu de clipes do Inspetor");
        await session.ValidateAsync(project);
        History(false);
        check(ActiveEntity!["mesh"].S("clip") == "VOAR", "Desfazer a troca sem modificar o arquivo GLB");
        using var guide = new GuideWindow();
        guide.OpenFile("FBX-Windows.md");
        check(guide.ReadText.Contains("Recriar e conferir os modelos"), "Abrir o capítulo de FBX associado à aula");
    }

    async Task VerifyWorkshopLesson(Action<bool, string> check)
    {
        var request = ProjectRequest.Parse(["--oficina"]);
        check(request is { Kind: ProjectKind.Template, Source: "pendulum" }, "O atalho --oficina seleciona o projeto de pêndulos");
        await OpenInitialProject(request!);
        check(lesson == 16 && lessonStep == 0 && showLessons && ActiveEntity.S("name") == "Comandos" &&
            StudyScripts[lesson - 8] == "Oficina.cs", "Abrir a nona aula prática com Comandos selecionado");
        var steps = Instructions(lesson);
        check(steps.Count == 4 && steps.Take(3).All(s => s.CanStop) && !steps[3].CanStop,
            "Comandos e diagnósticos disponíveis em Play, edição do script apenas com o jogo parado");
        DrawFrame();
        WindowShot("editor-oficina");
        int previousTab = tab;
        bool previousProfiler = profilerVisible;
        steps[1].Run();
        check(tab == 3 && diagnosticPage == DiagnosticPage.Physics, "Abrir o diagnóstico de física pela Oficina");
        steps[2].Run();
        check(tab == 3 && diagnosticPage == DiagnosticPage.Shadows, "Abrir o diagnóstico de sombras pela Oficina");
        ResetDiagnostics();
        profilerVisible = previousProfiler;
        ShowTab(previousTab);
    }
}
