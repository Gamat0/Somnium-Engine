// SPDX-License-Identifier: MIT
using System.Numerics;
namespace Somnium.Windows;

internal sealed partial class Studio
{
    sealed partial class Workshop
    {
        void Busy(bool value)
        {
            working = value;
            foreach (var panel in new Control[] { files, commands, middle, options, issues }) panel.Enabled = !value;
            applyButton.Enabled = !value && Output != null;
            testButton.Enabled = !value && Current != null && Analysis.B("ok");
            bar.Invalidate(); labels.Invalidate(); gutter.Invalidate();
        }
        public async Task CompileAsync()
        {
            if (working) return;
            InvalidateAnalysis();
            try
            {
                var data = Sources;
                ScriptWorkspace.Validate(data.OfType<JsonObject>().Select(ScriptSource.Read));
                if (data.Count == 0) { Notice("Crie um arquivo ou escolha Exemplo."); return; }
                Busy(true); Notice("Compilando as extensões do editor…");
                using var session = new NativeSession();
                worker = session;
                var answer = await session.InspectToolsAsync(data);
                if (IsDisposed || Disposing) return;
                Analysis = answer;
                diagnostics.AddRange(answer.Objects("diagnostics").Select(ScriptIssue.From));
                foreach (var issue in diagnostics) issues.Items.Add(issue);
                bool ok = answer.B("ok");
                if (ok)
                {
                    foreach (var tool in answer.Objects("commands")) commands.Items.Add(tool.S("path"));
                    if (commands.Items.Count > 0) commands.SelectedIndex = Math.Max(0, commands.Items.IndexOf(requested));
                }
                Notice(!ok ? "Falha na compilação. Clique duas vezes em um diagnóstico para ir à linha." :
                    commands.Items.Count > 0 ? $"{commands.Items.Count} comandos encontrados. F5 executa a prévia em uma cópia da cena." :
                    "Nenhum método público com o atributo [MenuItem] foi encontrado.", !ok);
            }
            catch (Exception e) { if (!IsDisposed) Notice(e.Message, true); }
            finally { worker = null; if (!IsDisposed) Busy(false); }
        }
        void ReadOptions()
        {
            if (!ready || IsDisposed) return;
            RevokePreview();
            options.SuspendLayout();
            try
            {
                while (options.Controls.Count > 0) options.Controls[0].Dispose();
                fields.Clear();
                var command = Current; testButton.Enabled = !working && command != null;
                if (command == null)
                {
                    options.Add(Caption("Use Novo ou Exemplo para começar.", 264, 43, Chrome.Quiet), 11, 4);
                    return;
                }
                int file = sources.FindIndex(f => f.Name == command.S("file"));
                if (file >= 0) { files.SelectedIndex = file; Editor?.Locate((int)command.N("line"), 1); }
                options.Add(Caption(command.S("path"), 261, 24, Chrome.Light, 13, true), 10, 6);
                options.Add(Caption($"{studio.selection.Count} selecionados  ·  {studio.scene.S("name")}", 267, 23, Chrome.Quiet, 12), 10, 29);
                int y = 60;
                foreach (var arg in command.Objects("parameters"))
                {
                    string name = arg.S("name"), type = arg.S("type");
                    options.Add(Caption(name, 111, 25, Chrome.Text), 11, y);
                    if (type == "bool")
                    {
                        var box = options.Add(new CheckBox
                        {
                            Checked = arg.B("value"),
                            Size = new Size(133, 25),
                            Text = "Ativado",
                            ForeColor = Chrome.Light,
                            AccessibleName = name
                        }, 123, y);
                        fields[name] = () => JsonValue.Create(box.Checked)!;
                        box.CheckedChanged += (_, _) => RevokePreview();
                    }
                    else
                    {
                        var input = options.Add(Input(arg.S("value"), 142), 123, y);
                        input.AccessibleName = name; input.BackColor = Chrome.Field; input.ForeColor = Chrome.Light;
                        input.TextChanged += (_, _) => RevokePreview();
                        fields[name] = () =>
                        {
                            if (type == "string") return JsonValue.Create(input.Text)!;
                            if (!TryValue(input.Text, out double n) || type == "int" && (n < int.MinValue || n > int.MaxValue || n != Math.Truncate(n)) ||
                                type == "float" && !float.IsFinite((float)n)) throw new InvalidDataException("Confira o valor de " + name + ".");
                            return type == "int" ? JsonValue.Create((int)n)! : JsonValue.Create(n)!;
                        };
                    }
                    y += 32;
                }
                options.Add(Caption("A prévia não altera o projeto.", 260, 22, Chrome.Quiet, 12), 10, y + 13);
                options.Add(Caption("Aplicar à cena guarda também os fontes.", 267, 22, Chrome.Quiet, 12), 10, y + 34);
            }
            finally { options.ResumeLayout(); labels.Invalidate(); }
        }
        void RevokePreview()
        {
            if (Output == null) return;
            Output = null; focus = null; applyButton.Enabled = false;
            DrawPreview(); labels.Invalidate(); Notice("Parâmetros alterados. Execute novamente para conferir o resultado.");
        }
        public async Task PreviewAsync()
        {
            if (!testButton.Enabled || Current is not JsonObject command || working) return;
            try
            {
                RevokePreview();
                var values = new JsonObject();
                foreach (var (name, read) in fields) values[name] = read();
                var draft = studio.project.DeepClone().AsObject(); draft["editorTools"] = Sources;
                Busy(true); Notice("Executando em uma cópia da cena…");
                using var session = new NativeSession();
                worker = session;
                var result = await session.RunToolAsync(draft, studio.scene.S("id"), command.S("path"), values, studio.selection, studio.Catalog);
                if (IsDisposed || Disposing) return;
                var before = studio.scene.Objects("entities").ToDictionary(e => e.S("id"));
                var after = result["scene"].Objects("entities").ToDictionary(e => e.S("id"));
                int added = after.Keys.Except(before.Keys).Count(), removed = before.Keys.Except(after.Keys).Count();
                int edited = after.Keys.Intersect(before.Keys).Count(id => !JsonNode.DeepEquals(before[id], after[id]));
                summary = $"Prévia   +{added}    −{removed}    {edited} alterados";
                Output = result;
                var ids = result.A("selection").Select(v => v!.ToString()).ToHashSet();
                focus = Framing(after, ids, result["scene"].S("mode") == "2D");
                string message = result.A("messages").LastOrDefault()?.ToString() ?? "Resultado pronto para aplicar.";
                Notice(message + "    ·    Ctrl+Z desfaz a operação.");
                DrawPreview(); labels.Invalidate();
            }
            catch (Exception e)
            {
                if (!IsDisposed) { Output = null; focus = null; Notice(e.Message, true); DrawPreview(); }
            }
            finally { worker = null; if (!IsDisposed) Busy(false); }
        }
        static JsonObject? Framing(Dictionary<string, JsonObject> objects, HashSet<string> ids, bool flat)
        {
            if (ids.Count == 0) return null;
            var low = new Vector3(float.MaxValue); var high = new Vector3(float.MinValue);
            foreach (var o in objects.Values.Where(o => ids.Contains(o.S("id"))))
            {
                var t = SceneData.Transform(o);
                var parent = o.S("parent");
                while (objects.TryGetValue(parent, out var p)) { t *= SceneData.Transform(p); parent = p.S("parent"); }
                var extents = new Vector3(new Vector3(t.M11, t.M12, t.M13).Length(), new Vector3(t.M21, t.M22, t.M23).Length(),
                    new Vector3(t.M31, t.M32, t.M33).Length()) * .5f;
                low = Vector3.Min(low, t.Translation - extents); high = Vector3.Max(high, t.Translation + extents);
            }
            var center = (low + high) * .5f; float radius = MathF.Max(.8f, (high - low).Length() * .53f);
            var rotation = flat ? Vector3.Zero : new Vector3(-27, 42, 0);
            var q = Quaternion.CreateFromYawPitchRoll(rotation.Y * MathF.PI / 180, rotation.X * MathF.PI / 180, 0);
            var eye = center + Vector3.Transform(Vector3.UnitZ, q) * radius * 2.3f;
            return new JsonObject
            {
                ["position"] = Coordinates(eye),
                ["rotation"] = Coordinates(rotation),
                ["camera"] = new JsonObject { ["projection"] = flat ? "orthographic" : "perspective", ["size"] = radius, ["fov"] = 54 }
            };
        }
        public void DrawPreview()
        {
            if (!IsHandleCreated || !Visible || preview.Width < 2 || preview.Height < 2 || IsDisposed) return;
            try
            {
                renderer ??= new SceneRenderer(preview.Handle, preview.Width, preview.Height, Path.Combine(Root, "Shaders"), studio.warp);
                if (renderer.Width != preview.Width || renderer.Height != preview.Height) renderer.Resize(preview.Width, preview.Height);
                renderer.Render(studio.project, Output?["scene"]?.AsObject() ?? studio.scene, 0, null, focus ?? studio.lens);
            }
            catch (Exception e) { Notice(e.Message, true); renderer?.Dispose(); renderer = null; }
        }
        public Bitmap CaptureEditor()
        {
            var b = new Bitmap(ClientSize.Width, ClientSize.Height); DrawToBitmap(b, ClientRectangle);
            if (renderer != null)
            {
                using var g = Graphics.FromImage(b); using var render = renderer.Capture(); g.DrawImageUnscaled(render, preview.Location);
            }
            return b;
        }
    }
}
