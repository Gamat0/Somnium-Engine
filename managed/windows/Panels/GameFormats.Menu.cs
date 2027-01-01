// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    void GameFormatButton(Sheet s, DockSurface bar, Rectangle box)
    {
        string label = gameFormat == ProjectFormat && box.Width >= 147
            ? $"Projeto   {project.N("width", 1280)} × {project.N("height", 720)}" : gameFormat.Name;
        s.Button(label, box, "Proporção da prévia", () => GameSizeMenu(bar, box), drop: true);
    }
    void GameSizeMenu(DockSurface bar, Rectangle box)
    {
        if (busy) return;
        List<GameFormat>? saved = null;
        try { saved = ReadGameFormats(GameFormatsPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            Log("Não foi possível ler os formatos da vista Jogo. " + ex.Message, true);
        }
        var menu = CreateGameFormatMenu(saved);
        menu.Closed += (_, _) => { if (!IsDisposed) BeginInvoke(menu.Dispose); };
        menu.Show(bar, box.Left, box.Bottom);
    }
    ContextMenuStrip CreateGameFormatMenu(List<GameFormat>? saved)
    {
        var renderer = new DarkMenuRenderer();
        renderer.RenderImageMargin += (_, e) =>
        {
            using var brush = new SolidBrush(Chrome.Head);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        };
        renderer.RenderSeparator += (_, e) =>
        {
            using var brush = new SolidBrush(Chrome.Head);
            using var pen = new Pen(Chrome.Toolbar);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        };
        void Style(ToolStripDropDownMenu list)
        {
            list.ShowImageMargin = false; list.ShowCheckMargin = true;
            list.Font = Face(13); list.BackColor = Chrome.Head; list.ForeColor = Chrome.Light;
            list.Renderer = renderer;
        }
        var menu = new ContextMenuStrip { AccessibleName = "Proporção da prévia" };
        Style(menu);
        ToolStripDropDownMenu Group(string name, bool active)
        {
            var item = new ToolStripMenuItem(name) { Checked = active };
            menu.Items.Add(item);
            var list = (ToolStripDropDownMenu)item.DropDown;
            Style(list);
            return list;
        }
        void Choice(ToolStripDropDownMenu list, GameFormat format, string note = "")
        {
            var item = new ToolStripMenuItem(format.Name.Replace("&", "&&"))
            {
                Checked = gameFormat == format, ShortcutKeyDisplayString = note, Tag = format
            };
            item.Click += (_, _) => gamebar.Guard(() => ChooseGameFormat(format));
            list.Items.Add(item);
        }
        void Command(string label, Action run) =>
            menu.Items.Add(label, null, (_, _) => gamebar.Guard(run));

        Choice(menu, ProjectFormat, $"{project.N("width", 1280)} × {project.N("height", 720)}");
        Choice(menu, FreeFormat, "Painel");
        menu.Items.Add(new ToolStripSeparator());
        foreach (var ratio in AspectFormats)
            Choice(menu, ratio, ratio.Width == ratio.Height ? "Quadrado" : ratio.Width > ratio.Height ? "Paisagem" : "Retrato");
        var references = Group("Tamanhos de referência", gameFormat.Kind == "reference");
        foreach (var size in TargetSizes.Skip(1)) Choice(references, ReferenceFormat(size));
        menu.Items.Add(new ToolStripSeparator());
        if (saved == null)
        {
            menu.Items.Add(new ToolStripMenuItem("Perfil indisponível") { Enabled = false });
            return menu;
        }
        bool inProfile = saved.Contains(gameFormat);
        if (saved.Count > 0)
        {
            var custom = Group("Meus formatos", inProfile);
            foreach (var item in saved) Choice(custom, item, $"{item.Width} × {item.Height}");
        }
        bool fromLayout = gameFormat.Kind == "custom" && !inProfile;
        if (fromLayout) Choice(menu, gameFormat, "Do layout");
        Command("Novo formato…", () => NewGameFormat(saved));
        if (fromLayout) Command("Salvar formato do layout…", () => NewGameFormat(saved, gameFormat));
        if (inProfile)
        {
            var current = gameFormat;
            Command("Remover formato atual…", () =>
            {
                if (MessageBox.Show(this, $"Remover “{current.Name}” dos seus formatos?", "Vista Jogo",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                SaveGameFormat(GameFormatsPath, current, remove: true);
                ChooseGameFormat(ProjectFormat);
            });
        }
        return menu;
    }

    void NewGameFormat(List<GameFormat> saved, GameFormat? fromLayout = null)
    {
        int width = (int)project.N("width", 1280), height = (int)project.N("height", 720);
        if (gameFormat.Width > 0) { width = gameFormat.Width; height = gameFormat.Height; }
        using var dialog = new GameFormatDialog(saved, fromLayout?.Name ?? "", width, height, GameFormatsPath);
        if (dialog.ShowDialog(this) == DialogResult.OK) ChooseGameFormat(dialog.Choice);
    }
}
