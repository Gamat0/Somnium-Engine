// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal static partial class AuthoringChecks
{
    public static readonly string[] Palette = ["#ef745b", "#f5b94c", "#83cf63", "#46d8bd", "#59aaff", "#aa85fc", "#e571b0", "#79d3e2"];
    static void WriteTestSheet()
    {
        using var sheet = new Bitmap(160, 72);
        using var g = Graphics.FromImage(sheet);
        g.Clear(Color.Transparent);
        var navy = Hex("#192841");
        for (int i = 0; i < 8; i++)
        {
            int x = i % 4 * 40, y = i / 4 * 36 + (int)Math.Round(Math.Sin(i * Math.PI / 4) * 2);
            using var body = new SolidBrush(Hex(Palette[i]));
            using var shadow = new SolidBrush(navy);
            g.FillRectangle(shadow, x + 7, y + 8, 26, 20);
            g.FillRectangle(shadow, x + 4, y + 12, 32, 12);
            g.FillRectangle(body, x + 9, y + 10, 22, 16);
            g.FillRectangle(body, x + 6, y + 14, 28, 8);
            g.FillRectangle(body, x + 18, y + 4, 4, 4);
            g.FillRectangle(shadow, x + 11, y + 14, 4, i == 3 ? 2 : 6);
            g.FillRectangle(shadow, x + 25, y + 14, 4, i == 3 ? 2 : 6);
            g.FillRectangle(Brushes.White, x + 12, y + 14, 2, 2);
            g.FillRectangle(Brushes.White, x + 26, y + 14, 2, 2);
            g.FillRectangle(shadow, x + 18, y + 22, 4, 2);
            g.FillRectangle(body, x + 10, y + 28, 7, i % 2 == 0 ? 4 : 2);
            g.FillRectangle(body, x + 23, y + 28, 7, i % 2 == 0 ? 2 : 4);
        }
        sheet.Save("Robot.png", ImageFormat.Png);
    }
    static async Task CheckSpriteData(string root, JsonObject p)
    {
        WriteTestSheet();
        var file = SpritePlan.Import("Robot.png");
        Reject(() => SpritePlan.Import("Project.somnium"), "imagem inválida");
        var config = new SpriteLayout(4, 2, 1, 6, null, 8, true, false);
        var view = new RectangleF(100, 100, 400, 200);
        Verify(config.Hit(view, new Point(499, 299)) == 7 && config.Hit(view, new Point(99, 299)) == -1 &&
            config.Hit(view, new Point(230, 220)) == 5, "Escolher célula");
        Verify(config.Region(new Size(160, 72), 5) == new RectangleF(40, 36, 40, 36), "Origem superior esquerda");
        Verify(SpriteLayout.From(new JsonObject { ["frames"] = 6 }).End == 5, "Faixa legada");
        Verify(SpriteLayout.From(null).Resize(4, 2).End == 7, "Grade inteira");
        void Check(SpriteLayout layout, params int[] sequence)
        {
            var mesh = layout.Apply(new JsonObject());
            Verify(SpriteLayout.From(mesh) == layout, "Persistência da grade");
            for (int i = 0; i < sequence.Length; i++)
                Verify(layout.Frame(mesh, i / 8.0) == sequence[i], $"Reprodução de sprite no instante {i}");
        }
        Check(config, 1, 2, 3, 4, 5, 6, 1, 2);
        Check(config with { Loop = false }, 1, 2, 3, 4, 5, 6, 6, 6);
        Check(config with { PingPong = true }, 1, 2, 3, 4, 5, 6, 5, 4, 3, 2, 1, 2);
        Check(config with { Loop = false, PingPong = true }, 1, 2, 3, 4, 5, 6, 5, 4, 3, 2, 1, 1);
        Check(config with { Fixed = 7 }, 7, 7, 7);
        Check(config with { Fps = 0 }, 1, 1, 1);
        Reject(() => (config with { Start = 7 }).Apply(new JsonObject()), "intervalo invertido");
        var original = p.ToJsonString();
        var size = new Size(160, 72);
        var plan = new SpritePlan(p, First(p), Catalog, "", file, config, size, true);
        Verify(original == p.ToJsonString() && plan.Target["mesh"].S("shape") == "sprite", "Criação não destrutiva");
        Near(AnimationClip.Read(plan.Target, 6), 40.0 / 36, "Proporção da célula");
        string id = plan.Target.S("id");
        plan.Target["position"]![1] = 2;
        var edit = new SpritePlan(plan.Project, plan.Scene, Catalog, id, file, config with { Fixed = 3 }, size, false);
        Near(AnimationClip.Read(edit.Target, 1), 2, "Editar sprite sem mudar posição");
        Verify(edit.Project.A("assets").Count == 1 && plan.Project.A("assets").Count == 1, "Reutilização da imagem");
        Reject(() => new SpritePlan(p, First(p), Catalog, First(p).S("camera"), file, config, size, true), "sobrescrever objeto que não é sprite");
        File.WriteAllText("Sprite.somnium", edit.Project.ToJsonString());
        var read = Read("Sprite.somnium");
        using var runtime = new NativeSession(Path.Combine(root, "Runtime")) { Muted = true };
        var valid = await runtime.ValidateAsync(read);
        Verify(SpriteLayout.From(Get(First(valid), id)["mesh"] as JsonObject).Fixed == 3, "Quadro fixo após salvar e validar");
        await runtime.StartAsync(read);
        await runtime.TickAsync(15, new GameInput());
        Verify(Get(runtime.Scene, id)["mesh"].S("asset") == file.S("id"), "Referência no jogo");
        Console.WriteLine("OK folha de sprites, importação, grade e 6 modos de reprodução após reabrir o projeto");
    }
    static void CheckSpriteWindow(JsonObject project)
    {
        var before = project.ToJsonString();
        var sc = First(project);
        using var window = new SpriteEditor(project, sc, Catalog, sc.Item("entities", sc.S("camera")))
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-16000, -16000)
        };
        Exception? error = null;
        window.Shown += (_, _) => window.BeginInvoke(new Action(() =>
        {
            try { window.CheckWindow(); }
            catch (Exception failure) { error = failure; }
            finally { window.Close(); }
        }));
        Application.Run(window);
        if (error != null) throw error;
        Verify(before == project.ToJsonString(), "A janela alterou o documento de origem.");
        Console.WriteLine("OK janela de sprites e 8 células distintas renderizadas pelo Direct3D 12 em WARP");
    }
}

internal sealed partial class SpriteEditor
{
    public void CheckWindow()
    {
        AuthoringChecks.Verify(!accept.Enabled && targetId == "", "Sem imagem disponível");
        Import("Robot.png");
        Import("Robot.png");
        AuthoringChecks.Verify(accept.Enabled && images.Count == 1, "Importação duplicada");
        columns.Value = 4;
        rows.Value = 2;
        first.Value = 1;
        last.Value = 6;
        rate.Value = 8;
        ping.Checked = true;
        Seek(5);
        fixedFrame.Checked = true;
        AuthoringChecks.Verify(sheet.Fixed == 5 && !play.Enabled, "Fixar na janela");
        back.PerformClick();
        AuthoringChecks.Verify(sheet.Fixed == null && play.Enabled, "Histórico da folha");
        Seek(4);
        Toggle();
        AuthoringChecks.Verify(playing, "O relógio não iniciou.");
        Stop();
        Seek(4);
        using var screenshot = new Bitmap(Width, Height);
        DrawToBitmap(screenshot, new Rectangle(Point.Empty, Size));
        screenshot.Save("Sprites.png", ImageFormat.Png);
        Console.WriteLine(Path.GetFullPath("Sprites.png"));
        Accept();
        var plan = Plan!;
        using var control = new DirectView { Size = new Size(300, 300), Location = new Point(0, 0) };
        Controls.Add(control);
        using var renderer = new SceneRenderer(control.Handle, 300, 300, Path.Combine(Root, "Shaders"), true);
        var surface = plan.Target["mesh"]!.AsObject();
        var all = sheet with { Start = 0, End = 7, Loop = true, PingPong = false };
        all.Apply(surface);
        var colors = new HashSet<int>();
        for (int i = 0; i < 8; i++)
        {
            renderer.Render(plan.Project, plan.Scene, i / 8.0);
            using var capture = renderer.Capture();
            var actual = capture.GetPixel(150, 150);
            var expected = Hex(AuthoringChecks.Palette[i]);
            colors.Add(actual.ToArgb());
            AuthoringChecks.Verify(Math.Abs(actual.R - expected.R) < 45 && Math.Abs(actual.G - expected.G) < 45 &&
                Math.Abs(actual.B - expected.B) < 45, $"Célula {i} em D3D12, esperado {expected}, recebido {actual}");
        }
        AuthoringChecks.Verify(colors.Count == 8, "Contagem de cores na reprodução");
    }
}
