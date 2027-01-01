// SPDX-License-Identifier: MIT
using System.IO.Compression;
using System.Text;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed record BuildScene(string Key, string Name) { public override string ToString() => Name; }
    sealed record BuildSize(string Name, int Width, int Height) { public override string ToString() => Name; }
    static readonly BuildSize[] TargetSizes = [
        new("Projeto",0,0),new("HD   1280 × 720",1280,720),new("Full HD   1920 × 1080",1920,1080),
        new("QHD   2560 × 1440",2560,1440),new("4K   3840 × 2160",3840,2160),new("Retrato   720 × 1280",720,1280),
        new("Retrato   1080 × 1920",1080,1920),new("Quadrado   1080 × 1080",1080,1080),
        new("4:3   1024 × 768",1024,768),new("Ultrawide   2560 × 1080",2560,1080)
    ];
    int buildTarget, buildResolution;
    public void Export()
    {
        if (!CanEdit) return;
        using var form = new Form
        {
            Text = "Perfis de compilação",
            ClientSize = new(665, 408),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = Chrome.Body,
            ForeColor = Chrome.Text,
            Font = Face(13),
            AutoScaleMode = AutoScaleMode.None
        };
        var targets = form.Add(new ListBox
        {
            BackColor = Chrome.Field,
            ForeColor = Chrome.Light,
            BorderStyle = BorderStyle.None,
            ItemHeight = 34,
            DrawMode = DrawMode.OwnerDrawFixed,
            Size = new(201, 312),
            Font = Face(13)
        }, 9, 41);
        targets.Items.AddRange(["Windows x64", "Web", "Windows x64 em ZIP", "Projeto editável"]);
        targets.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var selected = e.State.HasFlag(DrawItemState.Selected);
            using var bg = new SolidBrush(selected ? Chrome.Blue : Chrome.Field);
            e.Graphics.FillRectangle(bg, e.Bounds);
            Symbols.Draw(e.Graphics, new[] { "game", "external", "package", "project" }[e.Index], 10, e.Bounds.Y + 9, 16);
            TextRenderer.DrawText(e.Graphics, targets.Items[e.Index]!.ToString(), Face(13), new Rectangle(34, e.Bounds.Y, 161, 34),
                Chrome.Light, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        Label Label(string text, int x, int y, int w, int h = 20, bool strong = false)
        {
            var c = Caption(text, w, h, strong ? Chrome.Light : Chrome.Text, strong ? 14 : 13, strong);
            c.BackColor = Color.Transparent; c.AutoEllipsis = true;
            return form.Add(c, x, y);
        }
        ComboBox List(int y, object[] values)
        {
            var c = new ComboBox { Width = 253, FlatStyle = FlatStyle.Flat, BackColor = Chrome.Field, ForeColor = Chrome.Light, DropDownStyle = ComboBoxStyle.DropDownList, Font = Face(13) };
            c.Items.AddRange(values); return form.Add(c, 393, y);
        }
        Label("Plataformas", 10, 11, 185, 24, true);
        var title = Label("", 229, 11, 409, 24, true);
        var summary = Label("", 229, 42, 413, 57);
        Label("Cena de entrada", 229, 117, 162);
        var options = project.Objects("scenes").Select(x => new BuildScene(x.S("id"), x.S("name"))).ToArray();
        var sceneChoice = List(115, options);
        sceneChoice.SelectedIndex = Math.Max(0, Array.FindIndex(options, x => x.Key == project.S("start")));
        Label("Resolução de referência", 229, 150, 162);
        var sizes = List(148, TargetSizes); sizes.SelectedIndex = buildResolution;
        var shadows = form.Add(new CheckBox { Text = "Ativar sombras", Checked = project.B("shadows"), AutoSize = true, ForeColor = Chrome.Text }, 393, 185);
        Label("Conteúdo do projeto", 229, 225, 330, 23, true);
        Label($"{project.A("scenes").Count} cena(s)    •    {project.A("assets").Count} recurso(s)    •    {project.A("scripts").Count} script(s) C#", 229, 254, 415);
        Label("A exportação usa uma cópia das configurações. Nenhum arquivo é enviado pela rede.", 229, 281, 410, 47);
        var ok = form.Add(Btn("Compilar…", 141, () => form.DialogResult = DialogResult.OK, true), 504, 357);
        form.Add(Btn("Cancelar", 110, () => form.DialogResult = DialogResult.Cancel), 386, 357);
        form.AcceptButton = ok; form.CancelButton = form.Controls.OfType<Button>().Last();
        form.Add(Btn("Configurações…", 177, () => form.DialogResult = DialogResult.Retry), 12, 357);
        targets.SelectedIndexChanged += (_, _) =>
        {
            int i = targets.SelectedIndex;
            title.Text = new[] { "Windows x64   /   Direct3D 12", "Web   /   HTML independente", "Arquivo ZIP   /   Direct3D 12", "Código, cenas e recursos" }[i];
            summary.Text = new[]{
                "Cria uma pasta com Jogar.exe, bibliotecas, shaders HLSL e os dados do jogo. Distribua a pasta completa.",
                "Gera um arquivo HTML para navegadores com WebGL 2. Os scripts C# compilados e o Player funcionam sem servidor.",
                "Gera a mesma pasta jogável do Windows em um único arquivo ZIP. Extraia todos os arquivos antes de abrir Jogar.exe.",
                "Gera uma cópia .somnium com scripts e recursos editáveis. A cópia pode ser aberta em outro computador."
            }[i];
            sceneChoice.Enabled = sizes.Enabled = shadows.Enabled = i != 3; ok.Text = i == 3 ? "Salvar cópia…" : "Compilar…";
        };
        targets.SelectedIndex = buildTarget;
        var reply = form.ShowDialog(this);
        if (reply == DialogResult.Retry) { ProjectProperties(); return; }
        if (reply != DialogResult.OK) return;
        buildTarget = targets.SelectedIndex; buildResolution = sizes.SelectedIndex;
        var output = project.DeepClone().AsObject();
        if (buildTarget != 3)
        {
            output["start"] = options[sceneChoice.SelectedIndex].Key; output["shadows"] = shadows.Checked;
            if (buildResolution > 0) { output["width"] = TargetSizes[buildResolution].Width; output["height"] = TargetSizes[buildResolution].Height; }
        }
        var dir = Directory.CreateDirectory(Path.Combine(Documents, "Exportados")).FullName;
        string stem = SafeName(project.S("name")) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (buildTarget == 0)
        {
            using var dlg = new FolderBrowserDialog { InitialDirectory = dir, Description = "Onde criar a pasta do jogo para Windows?", UseDescriptionForTitle = true };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var target = Path.Combine(dlg.SelectedPath, stem);
            Run("Compilando a versão Windows…", async () =>
            {
                await PublishGame(target, output); Log("Exportado em " + target);
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            });
            return;
        }
        string extension = buildTarget switch { 1 => "html", 2 => "zip", _ => "somnium" };
        using var dialog = new SaveFileDialog
        {
            InitialDirectory = dir,
            FileName = stem + "." + extension,
            DefaultExt = extension,
            Filter = $"Arquivo {extension.ToUpperInvariant()}|*.{extension}",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string path = dialog.FileName;
        if (string.Equals(filename, path, StringComparison.OrdinalIgnoreCase))
        {
            Log("Para substituir o projeto aberto, use Salvar.", true); return;
        }
        Run("Preparando a exportação…", async () =>
        {
            await PublishFile(buildTarget, path, output);
            Log($"Exportação concluída    {path}");
            MessageBox.Show(this, "Arquivo salvo em\n" + path, "Somnium", MessageBoxButtons.OK, MessageBoxIcon.Information);
        });
    }
    // Remova apenas metadados de autoria. Prefabs e cenas permanecem com suas malhas resolvidas.
    static void TrimBuild(JsonObject payload)
    {
        payload.Remove("editorTools");
        payload.Remove("unityImports");
        var referenced = new HashSet<string>();
        var passes = new HashSet<string>();
        string[] slots = ["asset", "normalMap", "metalRoughMap", "occlusionMap", "emissionMap"];
        foreach (var group in payload.Objects("scenes").Concat(payload.Objects("prefabs")))
        {
            referenced.Add(group.S("skyImage"));
            group.Remove("editorView");
            group.Remove("director");
            foreach (var e in group.Objects("entities"))
            {
                foreach (var pass in e["camera"].Objects("screenPasses")) passes.Add(pass.S("material"));
                if (e["mesh"] is JsonObject mesh)
                {
                    mesh.Remove("material");
                    foreach (string slot in slots)
                        referenced.Add(mesh.S(slot));
                }
                referenced.Add(e["sound"].S("asset"));
                referenced.Add(e["ui"].S("asset"));
            }
        }
        payload["cover"] = "";
        // Os passes de câmera consultam o material por ID, mesmo em prefabs ainda sem instâncias.
        var materials = payload.A("materials");
        for (int i = materials.Count - 1; i >= 0; i--)
        {
            if (!passes.Contains(materials[i].S("id"))) materials.RemoveAt(i);
            else foreach (string slot in slots) referenced.Add(materials[i].S(slot));
        }
        var assets = payload.A("assets");
        for (int i = assets.Count - 1; i >= 0; i--) if (!referenced.Contains(assets[i].S("id"))) assets.RemoveAt(i);
    }
    async Task PublishFile(int target, string path, JsonObject payload)
    {
        path = Path.GetFullPath(path);
        if (path.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) throw new IOException("Exporte fora da instalação da Somnium.");
        string temp = path + "." + Id() + ".tmp";
        try
        {
            if (target == 2)
            {
                string stage = path + "." + Id() + ".files";
                await PublishGame(stage, payload);
                try { await Task.Run(() => ZipFile.CreateFromDirectory(stage, temp, CompressionLevel.Fastest, false)); }
                finally { Directory.Delete(stage, true); }
            }
            else
            {
                using var worker = new NativeSession();
                if (target == 1)
                {
                    string data = (await worker.PackWebAsync(payload)).S("data");
                    if (data.Length == 0) throw new InvalidDataException("Projeto não empacotado.");
                    await Task.Run(() =>
                    {
                        var template = File.ReadAllText(Library("Player.template"));
                        if (!template.Contains("SOMNIUM_PAYLOAD") || !template.Contains("SOMNIUM_MANAGED_ASSETS")) throw new InvalidDataException("Modelo do Player incompleto.");
                        string Binary(string name, string text)
                        {
                            if (text.Contains("</script", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Módulo inválido.");
                            return "<script type=\"application/octet-stream\" id=\"somnium-" + name + "\">" + text + "</script>";
                        }
                        string runtime = Path.Combine(Root, "Runtime");
                        string scripts = payload.A("scripts").Count == 0 ? "" : Binary("runtime", Convert.ToBase64String(File.ReadAllBytes(Path.Combine(runtime, "runtime.bin")))) +
                            Binary("dotnet", File.ReadAllText(Path.Combine(runtime, "dotnet.mjs"))) + Binary("worker", File.ReadAllText(Library("Worker.txt")));
                        var html = template.Replace("SOMNIUM_PAYLOAD", data).Replace("SOMNIUM_MANAGED_ASSETS", scripts);
                        File.WriteAllText(temp, html, new UTF8Encoding(false));
                    });
                }
                else if (target == 3)
                {
                    var data = await worker.ValidateAsync(payload);
                    await File.WriteAllTextAsync(temp, data.ToJsonString(), new UTF8Encoding(false));
                }
                else throw new ArgumentOutOfRangeException(nameof(target));
            }
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
