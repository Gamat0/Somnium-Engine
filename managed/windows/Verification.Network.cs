// SPDX-License-Identifier: MIT
using System.Net;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Cada lado é um processo do produto. As teclas passam pela conexão TLS real.
    // Um marcador em cada lote permite avançar o relógio sem depender da taxa de quadros.
    async Task VerifyNetwork()
    {
        string dest = Path.GetFullPath(test!);
        bool guest = args.Contains("--verify-guest");
        int slots = args.Contains("--squad") ? 4 : 2;
        int instance = guest ? int.Parse(args[Array.IndexOf(args, "--verify-guest") + 1]) : 0;
        string[] names = ["Maré", "Aurora", "Sol", "Íris"];
        string PathFor(int number) => Path.Combine(dest, number == 1 ? "Convidado" : "Convidado" + number);
        string? link = guest ? Environment.GetEnvironmentVariable("SOMNIUM_TEST_INVITATION") : null;
        Environment.SetEnvironmentVariable("SOMNIUM_TEST_INVITATION", null);
        if (!player)
        {
            ClientSize = new(1920, 1009);
            LoadProject(Read(Library("duet.somnium")));
            WelcomeStudy("duet");
            using var analyzer = new NativeSession();
            AcceptAnalysis(await ScriptAnalysis.Analyze(analyzer, ScriptSnapshot()), false);
            DrawFrame();
            if (!guest)
            {
                WindowShot("editor-farois");
                using var form = BuildMatchWindow();
                form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual; form.Location = new(-16000, -16000);
                form.Show(this);
                foreach (var mode in new[] { MatchRole.Local, MatchRole.Host, MatchRole.Guest })
                {
                    form.Tab(mode);
                    using var image = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                    image.Save(Path.Combine(dest, "sala-" + mode + ".png"), ImageFormat.Png);
                }
                form.Close();
                if (args.Contains("--ship"))
                {
                    await PublishGame(Path.Combine(dest, "Windows"));
                    await PublishFile(1, Path.Combine(dest, "Farois.html"), project);
                    await PublishFile(3, Path.Combine(dest, "Faróis do Céu.somnium"), project);
                }
            }
            immersive = true;
            LayoutEditor();
        }
        else
        {
            var data = Read(GameFile);
            individualPlayerControls = data.B("individualInput");
            project = data["project"]!.AsObject();
            scene = project.Item("scenes", project.S("start"))!;
            InitDevice();
        }
        ClientSize = new(1280, 720);
        Fit();
        Expect(view.Width == 1280 && view.Height == 720, "Dimensões da prova de rede.");
        var before = project.ToJsonString();
        var room = await BeginMatch(new(guest ? MatchRole.Guest : MatchRole.Host,
            names[instance], slots, false, IPAddress.Loopback, 0, link ?? ""), CancellationToken.None);
        var play = game!;
        using var firstPeer = guest ? null : LaunchPartner(room, PathFor(1), 1, slots);
        using var secondPeer = guest || slots < 3 ? null : LaunchPartner(room, PathFor(2), 2, slots);
        using var thirdPeer = guest || slots < 4 ? null : LaunchPartner(room, PathFor(3), 3, slots);
        var peers = new[] { firstPeer, secondPeer, thirdPeer }.OfType<Process>().ToArray();
        var errors = new List<string>();
        play.Log += (text, error) => { if (error) errors.Add(text); };
        async Task Await(Func<bool> condition, string label)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (peers.Any(p => p.HasExited) || watch.ElapsedMilliseconds > 30000)
                {
                    int exited = Array.FindIndex(peers, p => p.HasExited);
                    string failure = Path.Combine(PathFor(exited < 0 ? 1 : exited + 1), "error.txt");
                    throw new InvalidDataException(label + (File.Exists(failure) ? " " + File.ReadAllText(failure) : ""));
                }
                await Task.Delay(8);
            }
        }
        if (!guest)
        {
            await Await(() => room.Roster.Length == slots, "O convidado não chegou.");
            room.Publish(play);
        }
        Expect((guest ? room.Slot > 0 : room.Slot == 0) && room.Roster.Length == slots, "Vagas não confirmadas.");
        var roster = room.Roster;
        Expect(roster.Select(p => p.Name).Distinct().Count() == slots, "Lista de participantes duplicada.");
        if (!guest && !player)
        {
            using var form = BuildMatchWindow();
            form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual; form.Location = new(-16000, -16000);
            form.Show(this);
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
            image.Save(Path.Combine(dest, "sala-ativa.png"), ImageFormat.Png);
            form.Close();
        }
        (int steps, string first, string second, string shot)[] route =
        [
            (1,"","","inicio"),(30,"KeyW","KeyW","coleta"),(24,"KeyD","KeyA",""),
            (23,"KeyW","KeyW","ponte"),(24,"KeyA","KeyD",""),(25,"KeyW","KeyW",""),
            (30,"Space","Space","conexao"),(60,"","","vitoria")
        ];
        var states = new List<object>();
        var hashes = new JsonObject();
        string? victoryHud = null;
        for (int i = 0; i < route.Length; i++)
        {
            var (steps, first, second, shot) = route[i];
            // O roteiro não depende do foco de uma janela de teste. A desativação
            // limpa a entrada física do editor, sem soltar os botões simulados.
            var input = new GameInput();
            if (guest)
            {
                double previous = play.State.N("frame");
                input.Press("Digit" + i);
                string controls = room.Slot switch
                {
                    1 => second,
                    2 => i == 1 ? "KeyS" : i == 2 ? "KeyA" : i == 6 ? "Space" : "",
                    _ => i == 1 ? "KeyS" : i == 2 ? "KeyD" : i == 6 ? "Space" : ""
                };
                if (controls.Length > 0) input.Press(controls);
                // Como na partida real, renove as teclas mantidas até chegar o próximo
                // quadro. SendControls consome toques e cliques apenas no envio inicial.
                room.SendControls(input);
                long nextSend = Environment.TickCount64 + 100;
                await Await(() =>
                {
                    room.Pump(play);
                    if (play.State.N("frame") > previous) return true;
                    long now = Environment.TickCount64;
                    if (now >= nextSend)
                    {
                        room.SendControls(input);
                        nextSend = now + 100;
                    }
                    return false;
                }, "Não houve quadro do anfitrião.");
            }
            else
            {
                bool Ready() => room.Sample(input, false, out _).seats.Count(p => p.slot > 0 && p.held.Contains("Digit" + i)) == slots - 1;
                await Await(Ready, "Faltou o lote de controles " + i);
                if (warp && i == 1)
                {
                    // Uma captura lenta do anfitrião pode ultrapassar os 750 ms de validade.
                    // Aguarde uma amostra atualizada sem relaxar o limite da sala real.
                    await Task.Delay(1000);
                    await Await(Ready, "Os convidados não renovaram os controles mantidos.");
                }
                if (first.Length > 0) input.Press(first);
                await play.TickAsync(steps, input);
            }
            var participants = play.Scene.Objects("entities").Where(o => o.S("name").StartsWith("Piloto ") && o.B("active")).ToList();
            Expect(participants.Count == slots && errors.Count == 0, "Jogadores ativos ou erros de script. " + string.Join(" ", errors));
            DrawFrame();
            if (shot == "vitoria")
            {
                // O anfitrião pode reiniciar. O convidado vê “Ver sala”.
                // Guardar as duas telas e comparar a cena D3D sem a sobreposição privativa.
                victoryHud = CheckShot("rede-vitoria");
                Expect(hud.Hit(new Point(640, 403)) == "$resume", "Ação final ausente no HUD.");
                gpu!.Render(project, play.Scene, play.State.N("time"), null, null, play.State.S("hiddenId"));
                hashes["cenaFinal"] = CheckShot("rede-cena-final");
            }
            else if (shot != "") hashes[shot] = CheckShot("rede-" + shot);
            states.Add(new
            {
                frame = play.State.N("frame"),
                score = play.State.N("score"),
                status = play.State.S("status"),
                positions = participants.Select(p => p["position"]!.DeepClone()).ToArray()
            });
        }
        var result = new
        {
            player,
            guest,
            backend = "Direct3D 12",
            adapter = gpu!.Adapter,
            seats = slots,
            slot = room.Slot,
            roster,
            status = play.State.S("status"),
            score = play.State.N("score"),
            time = play.State.N("time"),
            states,
            hashes,
            victoryHud,
            received = room.ReceivedBytes,
            sent = room.SentBytes
        };
        await File.WriteAllTextAsync(Path.Combine(dest, "rede.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Expect(result.status == "won" && result.score == 4 && before == project.ToJsonString(), "Vitória cooperativa não confirmada.");
        for (var index = 0; index < peers.Length; index++)
        {
            var peer = peers[index];
            using var timeout = new CancellationTokenSource(30000);
            await peer.WaitForExitAsync(timeout.Token);
            Expect(peer.ExitCode == 0, "O teste do convidado falhou.");
            var other = Read(Path.Combine(PathFor(index + 1), "rede.json"));
            Expect(other.S("victoryHud") != victoryHud, "Botão de vitória não distingue as funções da sala.");
            Expect(JsonNode.DeepEquals(other["hashes"], hashes), "Imagens diferentes entre anfitrião e convidado.");
            Expect(JsonNode.DeepEquals(other["states"], JsonSerializer.SerializeToNode(states)), "As trajetórias nos dois processos divergem.");
        }
    }

    Process LaunchPartner(MatchRoom room, string folder, int index, int count)
    {
        var info = new ProcessStartInfo(Application.ExecutablePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Root,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        info.ArgumentList.Add("--test"); info.ArgumentList.Add(folder);
        info.ArgumentList.Add("--network-checks"); info.ArgumentList.Add("--verify-guest");
        info.ArgumentList.Add(index.ToString());
        if (count == 4) info.ArgumentList.Add("--squad");
        if (warp) info.ArgumentList.Add("--warp");
        info.Environment["SOMNIUM_TEST_INVITATION"] = room.Invite!.ToString();
        return Process.Start(info) ?? throw new IOException("Falha ao abrir o convidado.");
    }
}
