// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    static string[] AskTransfer(IWin32Window parent)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha pacotes ou arquivos do seu projeto Unity",
            Filter = "Pacote, cena, prefab, material, perfil, C# e recursos|*.unitypackage;*.unity;*.prefab;*.mat;*.physicmaterial;*.physicsmaterial;*.physicsmaterial2d;*.shadergraph;*.shadersubgraph;*.asset;*.cs;*.png;*.jpg;*.jpeg;*.webp;*.glb;*.fbx;*.obj|Pacotes da Unity|*.unitypackage|Cenas e perfis de volume|*.unity;*.asset|Prefabs (*.prefab)|*.prefab|Materiais e Shader Graph|*.mat;*.physicmaterial;*.physicsmaterial;*.physicsmaterial2d;*.shadergraph;*.shadersubgraph|Imagens e modelos|*.png;*.jpg;*.jpeg;*.webp;*.glb;*.fbx;*.obj|Componente C#|*.cs",
            Multiselect = true,
            CheckFileExists = true,
            RestoreDirectory = true
        };
        return dialog.ShowDialog(parent) == DialogResult.OK ? dialog.FileNames : [];
    }
    void ImportTextScene()
    {
        if (!CanEdit) return;
        string[] files = AskTransfer(this);
        if (files.Length > 0) ImportTextFiles(files);
    }
    void ImportInputManager()
    {
        if (!CanEdit) return;
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha ProjectSettings/InputManager.asset",
            Filter = "Eixos da Unity (InputManager.asset)|InputManager.asset|Configurações da Unity (*.asset)|*.asset",
            CheckFileExists = true, RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) ShowInputManager(dialog.FileName);
    }

    void ShowInputManager(string path)
    {
        if (!CanEdit) return;
        try
        {
            CancelFlight();
            var before = project;
            var source = UnityInputManager.Open(path);
            using var preview = new UnityInputPreview(source, project.A("inputAxes"));
            if (preview.ShowDialog(this) == DialogResult.OK && !IsDisposed && before == project && preview.CanApply)
                ApplyInputAxes(preview.Result);
        }
        catch (Exception ex) { Failure(ex); }
    }

    void ApplyInputAxes(JsonArray axes)
    {
        if (!CanEdit || JsonNode.DeepEquals(project.A("inputAxes"), axes)) return;
        if (axes.Count > UnityInputManager.MaxAxes) throw new InvalidDataException("O projeto admite até 256 entradas de eixo.");
        var next = axes.DeepClone();
        Change(() =>
        {
            if (axes.Count == 0) project.Remove("inputAxes");
            else project["inputAxes"] = next;
        });
        Log($"Eixos de entrada atualizados. O projeto tem {axes.Count} entradas personalizadas. Ctrl+Z desfaz.");
    }

    void ImportTextFiles(string[] files)
    {
        if (!CanEdit) return;
        if (files.Any(f => string.Equals(Path.GetFileName(f), "InputManager.asset", StringComparison.OrdinalIgnoreCase)))
        {
            if (files.Length == 1) ShowInputManager(files[0]);
            else Failure(new InvalidDataException("Importe InputManager.asset separadamente dos recursos da Unity."));
            return;
        }
        Run("Lendo os arquivos do projeto…", async () =>
        {
            var original = project;
            bool explicitCopy = false;
            while (!IsDisposed && original == project)
            {
                var chosen = files;
                using var service = new NativeSession();
                var sources = await Task.Run(() => UnityDocument.Open(chosen));
                var port = await UnityConversion.PrepareScripts(service, original, sources, explicitCopy);
                var plan = await Task.Run(() => new UnityConversion(original, Catalog,
                    Read(Library("space.somnium")).Objects("scenes").First(), sources, port, explicitCopy));
                var valid = await service.ValidateAsync(plan.Draft);
                if (original != project || IsDisposed) return;
                using var preview = new TransferWindow(plan, valid, warp);
                var result = preview.ShowDialog(this);
                if (result == DialogResult.Yes && plan.Reused)
                {
                    explicitCopy = true;
                    continue;
                }
                if (result == DialogResult.Retry)
                {
                    explicitCopy = false;
                    files = chosen.Concat(preview.More).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    continue;
                }
                if (result == DialogResult.OK && original == project && !IsDisposed)
                {
                    if (preview.PipelineReport != null) Log(preview.PipelineReport);
                    FinishTransfer(plan, valid, preview.ActiveId, preview.Initial);
                }
                return;
            }
        });
    }
    void FinishTransfer(UnityConversion plan, JsonObject valid, string activeId, bool initial)
    {
        if (plan.Reused)
        {
            var item = new[] { "scenes", "prefabs", "materials", "scripts", "textures", "audio", "models" }
                .SelectMany(Entries).FirstOrDefault(e => e.Id == activeId);
            if (item != null)
            {
                LocateAsset(item);
                Log("Lote já importado. " + item.Label + " foi localizado no projeto.");
            }
            return;
        }
        var target = plan.Scenes.FirstOrDefault(s => s.S("id") == activeId) ?? plan.Scenes.FirstOrDefault();
        if (initial && target != null) valid["start"] = target.S("id");
        string previous = scene.S("id"); var oldView = lens;
        Remember(); project = valid;
        gpu?.ClearResources(); secondGpu?.ClearResources(); DisposeBrowser();
        SelectScene(target?.S("id") ?? previous, target != null ? "" : selected);
        if (target == null) lens = oldView;
        var standalone = plan.Standalone.FirstOrDefault(a => a.S("id") == activeId) ?? plan.Standalone.FirstOrDefault();
        string folder = target != null ? "scenes" : plan.Prefabs.Count > 0 ? "prefabs" :
            plan.Materials.Count > 0 ? "materials" : plan.Scripts.Count > 0 ? "scripts" : AssetPayload.From(standalone!).Folder;
        ShowFolder(folder);
        selectedAsset = (target ?? plan.Prefabs.FirstOrDefault() ?? plan.Materials.FirstOrDefault() ??
            plan.Scripts.FirstOrDefault() ?? standalone).S("id");
        if (target != null) ViewTab(false);
        foreach (var note in plan.Notes.Take(60)) Log($"{note.Value}×   {note.Key}");
        Log($"Importação concluída. {plan.Scenes.Count} cenas, {plan.Prefabs.Count} prefabs, {plan.Materials.Count} materiais, {plan.Scripts.Count} fontes C#, {plan.LinkedMedia} recursos, {plan.Objects} objetos e {plan.ImportedCalls} chamadas de evento. Ctrl+Z desfaz.");
    }

    sealed class TransferWindow : Form
    {
        readonly UnityConversion plan;
        readonly JsonObject valid;
        readonly List<(string Kind, JsonObject Asset)> entries = [];
        readonly ListBox items = new()
        {
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 35,
            IntegralHeight = false,
            BackColor = Chrome.Body,
            ForeColor = Chrome.Text,
            BorderStyle = BorderStyle.None,
            Size = new(303, 281),
            AccessibleName = "Itens a importar"
        };
        readonly PictureBox picture = new() { Size = new(558, 314), BackColor = Chrome.Split };
        readonly TextBox text = new()
        {
            Size = new(558, 314),
            ReadOnly = true,
            Multiline = true,
            WordWrap = false,
            AcceptsTab = true,
            ScrollBars = ScrollBars.Both,
            BackColor = Chrome.Body,
            ForeColor = Chrome.Light,
            Font = Face(12.5f, false, "Consolas"),
            BorderStyle = BorderStyle.None,
            Visible = false,
            AccessibleName = "Fonte C# adaptada"
        };
        readonly Label previewTitle = Caption("Prévia no Direct3D 12", 480, 24, Chrome.Light, 13, true);
        readonly DirectView port = new() { Size = new(558, 314), Visible = false };
        readonly CheckBox first = new() { AutoSize = true, Text = "Definir a cena como inicial", ForeColor = Chrome.Light, Font = Face(12.5f) };
        readonly Label state = Caption("", 554, 26, Chrome.Text, 12);
        readonly Button apply;
        readonly Button eventPreview;
        readonly bool warp;
        SceneRenderer? renderer;
        internal string[] More { get; private set; } = [];
        internal bool Initial => first.Enabled && first.Checked;
        internal string ActiveId => items.SelectedIndex < 0 ? "" : entries[items.SelectedIndex].Asset.S("id");
        internal int Draws => renderer?.DrawCount ?? 0;
        internal string PreviewStatus => state.Text;
        internal string? PipelineReport { get; private set; }
        internal TransferWindow(UnityConversion plan, JsonObject valid, bool warp)
        {
            this.plan = plan; this.valid = valid; this.warp = warp;
            Text = "Importar da Unity   ·   Somnium"; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog; MinimizeBox = MaximizeBox = false;
            BackColor = Chrome.Head; ForeColor = Chrome.Text; ClientSize = new(914, 604); StartPosition = FormStartPosition.CenterParent;
            Font = Face(13);
            Label Title(string label, int x, int y, int w, int px = 13, bool bold = false) =>
                this.Add(Caption(label, w, 24, bold ? Chrome.Light : Chrome.Text, px, bold), x, y);
            Button ActionAt(string title, int x, int y, int width, Action action, bool primary = false)
            {
                var b = this.Add(Btn(title, width, action), x, y); b.Height = 28; b.Font = Face(12.5f, primary);
                b.BackColor = primary ? Chrome.Blue : Chrome.Row; b.ForeColor = Chrome.Light; return b;
            }
            Title(plan.Reused ? "Lote já importado" : "Importar da Unity", 16, 12, 300, 16, true);
            string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";
            Title(string.Join("    ·    ", Count(plan.Objects, "objeto", "objetos"), Count(plan.Instances, "instância", "instâncias"),
                Count(plan.Materials.Count, "material", "materiais"), $"{plan.Scripts.Count} C#", Count(plan.LinkedMedia, "recurso", "recursos")), 336, 14, 556);
            Title("Conteúdo selecionado", 16, 46, 302, 13, true);
            this.Add(previewTitle, 336, 46); this.Add(text, 338, 76);
            this.Add(items, 18, 76); this.Add(picture, 338, 76); this.Add(state, 336, 390);
            eventPreview = ActionAt("Ver vínculos", 753, 42, 142, ShowEventLinks);
            eventPreview.Visible = false;
            foreach (var (kind, source) in new[] { ("Cena", plan.Scenes), ("Prefab", plan.Prefabs), ("Material", plan.Materials), ("C#", plan.Scripts) })
                foreach (var part in source) { entries.Add((kind, part)); items.Items.Add(part.S("name")); }
            foreach (var media in plan.Standalone)
            {
                string kind = media.S("kind") switch { "model" => "Modelo", "audio" => "Áudio", _ => "Imagem" };
                entries.Add((kind, media));
                items.Items.Add(media.S("name"));
            }
            items.DrawItem += DrawRow; items.SelectedIndexChanged += (_, _) => RenderSelection();
            ActionAt("Adicionar arquivos…", 18, 364, 145, () =>
            {
                var next = AskTransfer(this);
                if (next.Length != 0) { More = next; DialogResult = DialogResult.Retry; }
            });
            if (plan.RenderSettings == null)
                ActionAt("Pasta da Unity…", 171, 364, 150, () =>
                {
                    using var folder = new FolderBrowserDialog
                    {
                        Description = "Escolha a raiz do projeto Unity para consultar a qualidade da origem",
                        UseDescriptionForTitle = true, ShowNewFolderButton = false
                    };
                    if (folder.ShowDialog(this) != DialogResult.OK) return;
                    if (UnityRenderSettings.QualityFile(folder.SelectedPath) is not string file)
                    {
                        MessageBox.Show(this, "Selecione uma pasta local com ProjectSettings/QualitySettings.asset.",
                            "Qualidade da origem", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    More = [file];
                    DialogResult = DialogResult.Retry;
                });
            this.Add(first, 18, 400);
            first.Visible = !plan.Reused;
            first.Enabled = !plan.Reused && plan.Scenes.Count != 0;
            if (plan.Reused)
                Title("Usando a versão do projeto", 16, 400, 305, 13, true);
            Title("Relatório da conversão", 16, 432, 310, 13, true);
            var report = this.Add(new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Chrome.Body,
                ForeColor = Chrome.Text,
                Size = new(878, 83),
                Font = Face(13),
                ScrollBars = ScrollBars.Vertical,
                AccessibleName = "Resumo da conversão"
            }, 18, 460);
            string[] notices = plan.Notes.Count == 0 ? ["   Sem avisos de conversão."] :
                plan.Notes.Select(n => $"   {n.Value}×     {n.Key}").ToArray();
            report.Lines = notices;
            if (plan.RenderSettings is { } settings)
            {
                void Describe(string description)
                {
                    PipelineReport = description;
                    report.Text = "   " + PipelineReport + Environment.NewLine + string.Join(Environment.NewLine, notices);
                }
                if (settings.Levels.Length != 0)
                {
                    Title("Origem · só diagnóstico", 336, 432, 156, 12, true);
                    ComboBox Selector(string label, int x, int width) => this.Add(new ComboBox
                    {
                        DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Font = Face(12),
                        AccessibleName = label, BackColor = Chrome.Body, ForeColor = Chrome.Light
                    }, x, 431);
                    var target = Selector("Plataforma da origem Unity", 494, 131);
                    var levels = Selector("Qualidade da origem Unity", 632, 263);
                    levels.Items.AddRange(settings.Levels);
                    levels.DropDownWidth = 410;
                    foreach (var entry in settings.Targets) target.Items.Add(entry.Name);
                    int manual = target.Items.Add("Manual");
                    void ReportSelection()
                    {
                        int level = levels.SelectedIndex;
                        if (level >= 0) Describe($"{target.Text} · {settings.Reports[level]}");
                        else if (target.SelectedIndex == manual) Describe("Escolha um nível para comparar a qualidade da origem.");
                        else Describe($"Pipeline não resolvido. {target.Text} sem nível válido. Escolha um nível manualmente.");
                    }
                    levels.SelectedIndexChanged += (_, _) =>
                    {
                        int i = target.SelectedIndex;
                        if (i >= 0 && i < manual && settings.Targets[i].Level != levels.SelectedIndex)
                            target.SelectedIndex = manual;
                        else ReportSelection();
                    };
                    target.SelectedIndexChanged += (_, _) =>
                    {
                        int i = target.SelectedIndex;
                        if (i < 0) return;
                        if (i < manual && levels.SelectedIndex != settings.Targets[i].Level)
                            levels.SelectedIndex = settings.Targets[i].Level;
                        else ReportSelection();
                    };
                    target.SelectedIndex = 0;
                }
                else Describe(settings.Reports[0]);
            }
            if (plan.Reused)
            {
                Title("Os itens deste lote já existem. Suas edições serão mantidas.", 16, 560, 475, 12);
                if (plan.Scenes.Count + plan.Prefabs.Count + plan.Materials.Count != 0)
                    ActionAt("Importar cópia…", 503, 558, 148, () => DialogResult = DialogResult.Yes);
            }
            else Title(plan.MissingItems ? "Há itens excluídos. Uma cópia adicionará o lote novamente." :
                "A Somnium adicionará cópias ao projeto aberto. Ctrl+Z desfaz.", 16, 560, 535, 12);
            CancelButton = ActionAt("Cancelar", 662, 558, 105, () => DialogResult = DialogResult.Cancel);
            apply = ActionAt(plan.Reused ? "Localizar" : plan.MissingItems ? "Criar cópia" : "Importar tudo",
                775, 558, 121, () => DialogResult = DialogResult.OK, true);
            AcceptButton = plan.MissingItems ? CancelButton : apply;
            Load += (_, _) => SelectEntry(0);
        }
        internal void SelectEntry(int i)
        {
            if (items.SelectedIndex == i) RenderSelection();
            else items.SelectedIndex = i;
        }
        void DrawRow(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= entries.Count) return;
            using var fill = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Chrome.Blue : e.Index % 2 == 0 ? Chrome.Body : Chrome.Row);
            e.Graphics.FillRectangle(fill, e.Bounds);
            var (kind, asset) = entries[e.Index];
            PaintText(e.Graphics, kind, new(9, e.Bounds.Y, 63, 35), 12, kind == "Material" ? Hex("#f7c483") : Hex("#9cd5ff"), true);
            PaintText(e.Graphics, asset.S("name"), new(75, e.Bounds.Y, items.ClientSize.Width - 80, 35), 13, Chrome.Light);
        }
        JsonObject Demo(string kind, JsonObject asset)
        {
            var demo = Read(Library("space.somnium")).Objects("scenes").First();
            var camera = demo.Objects("entities").First(o => o["camera"] != null);
            if (kind == "Material")
            {
                var obj = new JsonObject { ["id"] = Id(), ["position"] = new JsonArray(0, 0, 0), ["scale"] = new JsonArray(3, 3, 3) };
                var mesh = asset.DeepClone().AsObject(); mesh["shape"] = "sphere"; mesh["cast"] = true;
                obj["mesh"] = mesh; demo.A("entities").Add(obj);
                camera["position"] = new JsonArray(0, 0, 5); camera["rotation"] = new JsonArray(0, 0, 0);
                demo["background"] = "#303337";
                return demo;
            }
            var byId = asset.Objects("entities").ToDictionary(e => e.S("id"));
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (var entity in byId.Values)
            {
                var item = entity.DeepClone().AsObject();
                demo.A("entities").Add(item);
                if (item["mesh"] == null) continue;
                Matrix4x4 world = SceneData.Transform(item);
                string parent = item.S("parent");
                for (int depth = 0; depth < 64 && byId.TryGetValue(parent, out var ancestor); depth++)
                {
                    world *= SceneData.Transform(ancestor); parent = ancestor.S("parent");
                }
                for (int i = 0; i < 8; i++)
                {
                    var v = Vector3.Transform(new Vector3((i & 1) - .5f, ((i >> 1) & 1) - .5f, ((i >> 2) & 1) - .5f), world);
                    min = Vector3.Min(min, v); max = Vector3.Max(max, v);
                }
            }
            if (min.X <= max.X)
            {
                float d = Math.Max(.8f, (max - min).Length() * 1.32f);
                var angles = new Vector3(-21, 32, 0);
                camera["rotation"] = Coordinates(angles);
                camera["position"] = Coordinates((min + max) / 2 + Vector3.TransformNormal(Vector3.UnitZ, RotationMatrix(angles)) * d);
            }
            return demo;
        }
        // A prévia usa os IDs já convertidos. Não inicializa scripts para
        // exibir os receptores e distingue componentes repetidos pelo índice.
        void ShowEventLinks()
        {
            if (items.SelectedIndex < 0) return;
            if (text.Visible) { RenderSelection(); return; }
            var (kind, asset) = entries[items.SelectedIndex];
            var entities = asset.Objects("entities").ToDictionary(o => o.S("id"));
            string Owner(string id)
            {
                if (!entities.TryGetValue(id, out var node)) return id == "" ? "Nenhum" : "Ausente";
                var parent = entities.GetValueOrDefault(node.S("parent"));
                return (parent == null ? "" : parent.S("name") + " / ") + node.S("name");
            }
            string Component(JsonObject? owner, string id)
            {
                if (id.StartsWith('$')) return id[1..];
                var script = owner.Item("components", id);
                if (script == null) return "Ausente";
                var file = valid.Item("scripts", script.S("script"));
                var same = owner.Objects("components").Where(c => c.S("script") == script.S("script")).ToList();
                return Path.GetFileNameWithoutExtension(file.S("name", "C#")) +
                    (same.Count > 1 ? $" ({same.IndexOf(script) + 1})" : "");
            }
            var lines = new List<string>();
            int displayed = 0;
            foreach (var entity in entities.Values)
            foreach (var script in entity.Objects("components"))
            foreach (var (name, index, call) in ScriptEvents.Calls(script))
            {
                if (++displayed > 256) continue;
                if (index == 0)
                {
                    if (lines.Count > 0) lines.Add("");
                    lines.Add($"{Owner(entity.S("id"))}   ·   {Component(entity, script.S("id"))}.{name}");
                }
                var target = call.S("target");
                string arg = call.S("mode") switch
                {
                    "dynamic" => "dinâmico", "void" => "", "GameObject" => Owner(call.S("argument")),
                    "string" => "“" + call.S("argument").ReplaceLineEndings(" ") + "”",
                    _ => call["argument"]?.ToJsonString() ?? ""
                };
                string enabled = call.S("state") switch { "Off" => "Desligado", "EditorAndRuntime" => "Editor e execução", _ => "Em execução" };
                lines.Add($"  {index + 1}. {Owner(target)}   ·   {enabled}");
                lines.Add($"     {Component(entities.GetValueOrDefault(target), call.S("component"))}.{call.S("method")}({arg})");
            }
            if (displayed > 256) lines.Add("Mais vínculos disponíveis no Inspetor após a importação.");
            picture.Visible = false;
            text.Visible = true;
            text.AccessibleName = "Vínculos de eventos";
            text.Lines = lines.ToArray(); text.SelectionStart = 0; text.ScrollToCaret();
            previewTitle.Text = "Vínculos de eventos   ·   " + asset.S("name");
            eventPreview.Text = kind == "Cena" ? "Ver cena" : "Ver prefab";
        }
        void RenderSelection()
        {
            if (items.SelectedIndex < 0) return;
            var (kind, asset) = entries[items.SelectedIndex];
            int events = kind is "Cena" or "Prefab" ? asset.Objects("entities")
                .SelectMany(o => o.Objects("components")).Sum(c => ScriptEvents.Calls(c).Count()) : 0;
            eventPreview.Visible = events > 0;
            eventPreview.Text = $"Ver vínculos ({events})";
            previewTitle.Width = events > 0 ? 410 : 480;
            bool summary = kind is "Áudio" or "Modelo";
            text.Visible = kind == "C#" || summary; picture.Visible = kind != "C#" && !summary;
            text.AccessibleName = summary ? "Dados do recurso" : "Fonte C# adaptada";
            picture.SizeMode = kind == "Imagem" ? PictureBoxSizeMode.Zoom : PictureBoxSizeMode.Normal;
            previewTitle.Text = kind == "C#" ? "Código adaptado para a Somnium" : "Prévia no Direct3D 12";
            if (kind == "Material" && plan.MaterialOrigins.TryGetValue(asset.S("id"), out var origin))
                previewTitle.Text += "    ·    " + origin;
            if (kind == "C#")
            {
                text.Text = asset.S("code").ReplaceLineEndings(); text.SelectionStart = 0;
                state.Text = "C#    ·    " + asset.S("name") + (plan.Reused ? "    ·    Versão do projeto" : "    ·    Compilado sem executar");
                state.ForeColor = Hex("#a7ebba"); apply.Enabled = true; return;
            }
            try
            {
                if (summary || kind == "Imagem")
                {
                    var payload = AssetPayload.From(asset);
                    byte[] bytes = payload.Bytes();
                    previewTitle.Text = summary ? "Dados do recurso" : "Prévia da imagem";
                    string details;
                    if (kind == "Imagem")
                    {
                        using var previous = picture.Image;
                        var image = TextureDecoder.Decode(bytes);
                        picture.Image = image;
                        details = $"{image.Width} × {image.Height} px";
                    }
                    else if (kind == "Áudio")
                    {
                        var pcm = PcmInfo.Inspect(bytes);
                        details = $"PCM   ·   {pcm.Rate} Hz   ·   {pcm.Bits} bits   ·   {pcm.Channels} canal(is)";
                        text.Text = $"{payload.Name}\r\n\r\n{details}\r\n{(double)pcm.Frames / pcm.Rate:0.00} s";
                    }
                    else
                    {
                        var info = ModelInfo.Inspect(bytes);
                        details = $"{info.Vertices:N0} vértices   ·   {info.Triangles:N0} triângulos";
                        text.Text = $"{payload.Name}\r\n\r\n{details}\r\n{info.Clips} clipes de animação";
                    }
                    state.Text = $"{kind}   ·   {details}   ·   {bytes.Length:N0} bytes";
                    state.ForeColor = Chrome.Text; apply.Enabled = true; return;
                }
                renderer ??= new SceneRenderer(port.Handle, picture.Width, picture.Height, Path.Combine(Root, "Shaders"), warp);
                var s = kind == "Cena" ? valid.Item("scenes", asset.S("id"))! : Demo(kind, asset);
                renderer.Render(valid, s, 0);
                using var old = picture.Image; picture.Image = renderer.Capture();
                state.ForeColor = Chrome.Text;
                state.Text = $"{kind} {asset.S("mode")}    ·    {asset.S("name")}    ·    {CountDraws(renderer.DrawCount)}";
                if (kind == "Cena" && s["volumes"] is JsonArray profiles)
                    state.Text += "    ·    " + profiles.Count + (profiles.Count == 1 ? " volume" : " volumes");
                apply.Enabled = true;
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or InvalidDataException or ArgumentException)
            {
                state.Text = ex.Message; state.ForeColor = Warn; apply.Enabled = false;
            }
        }
        static string CountDraws(int count) => count == 1 ? "1 desenho" : count + " desenhos";
        protected override void Dispose(bool disposing)
        {
            if (disposing) { picture.Image?.Dispose(); renderer?.Dispose(); port.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
