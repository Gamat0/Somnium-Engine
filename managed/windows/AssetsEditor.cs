// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class AssetsEditor : Form
{
    readonly AssetsPreview preview;
    readonly TextBox name;
    readonly Label details;
    readonly Button remove, save;
    readonly Button? play, stop;
    readonly ListBox uses;
    readonly AssetPayload initial;
    public string NewName => name.Text.Trim();
    public AssetPayload? Replacement { get; private set; }
    public AssetUse? Jump { get; private set; }
    public bool Remove { get; private set; }

    public AssetsEditor(JsonObject project, JsonObject item, bool warp)
    {
        initial = AssetPayload.From(item);
        string id = item.S("id");
        var references = AssetsLibrary.References(project, id);
        string kind = initial.Kind switch { "audio" => "Áudio", "image" => "Textura", "model" => "Modelo 3D", _ => "Script C#" };
        Text = "Gerenciar recurso   •   " + kind;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Hex("#373737");
        ForeColor = Hex("#dedede");
        Font = Face(13);
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new(692, 510);
        ClientSize = new(850, 578);
        this.Add(Caption("Nome", 67, 27), 15, 12);
        name = this.Add(Input(initial.Name, 580), 84, 14);
        name.MaxLength = 256;
        name.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        var replace = Command("Substituir arquivo…", 681, 11, 154, Replace);
        replace.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        this.Add(Caption("ID", 67, 26), 15, 44);
        var key = this.Add(Input(id, 580), 84, 45);
        key.ReadOnly = true;
        key.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        preview = this.Add(new AssetsPreview(warp) { Size = new(493, 384) }, 15, 83);
        preview.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
        details = this.Add(Caption("", 493, 30, ForeColor, 12), 15, 470);
        details.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
        var title = this.Add(Caption($"Referências    ({references.Count})", 310, 27, ForeColor, 14, true), 524, 82);
        title.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        uses = this.Add(new ListBox
        {
            Size = new(311, 267),
            BackColor = Hex("#242424"),
            ForeColor = ForeColor,
            Font = Face(13),
            BorderStyle = BorderStyle.None,
            HorizontalScrollbar = true,
            IntegralHeight = false
        }, 524, 113);
        uses.Anchor = AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
        uses.Items.AddRange(references.ToArray());
        if (references.Count == 0) uses.Items.Add("Sem referências diretas");
        uses.DoubleClick += (_, _) => GoToReference();
        var go = Command("Localizar na cena", 524, 389, 311, GoToReference);
        go.Enabled = false;
        go.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        uses.SelectedIndexChanged += (_, _) => go.Enabled = uses.SelectedItem is AssetUse { SceneId.Length: > 0 };
        var note = this.Add(Caption(references.Count == 0
            ? "A exclusão afeta somente a cópia no projeto. Verifique também usos dinâmicos nos scripts."
            : "Remova os vínculos antes de excluir. Substituir o arquivo preserva o ID e as referências.",
            311, 78, Hex("#c4c4c4"), 12), 524, 423);
        note.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;

        string tip = initial.Kind switch
        {
            "model" => "Arraste para girar. Use a roda para zoom e clique duas vezes para restaurar.",
            "script" => "Renomear o arquivo mantém o conteúdo do código.",
            "image" => "BMP, TIFF e ICO são incorporados em PNG.",
            _ => ""
        };
        if (initial.Kind is "audio" or "model")
        {
            play = Command(initial.Kind == "audio" ? "Ouvir" : "Animar", 15, 501, 88, () => preview.Play(true));
            stop = Command(initial.Kind == "audio" ? "Parar" : "Pausar", 107, 501, 88, () => preview.Play(false));
            play.Anchor = stop.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            if (initial.Kind == "model")
            {
                var orbit = this.Add(Caption("Arraste para girar    ·    Roda para zoom", 305, 29, Hex("#bdbdbd"), 12), 205, 500);
                orbit.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
                Tips.SetToolTip(preview, tip);
            }
        }
        else
        {
            var foot = this.Add(Caption(tip, 495, 29, Hex("#bdbdbd"), 12), 15, 500);
            foot.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
        }
        remove = Command("Excluir do projeto", 15, 537, 145, Delete);
        remove.Enabled = references.Count == 0;
        remove.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        remove.ForeColor = Hex("#ffb5a9");
        var cancel = Command("Cancelar", 609, 537, 108, () => DialogResult = DialogResult.Cancel);
        cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        CancelButton = cancel;
        save = Command("Aplicar", 727, 537, 108, () => DialogResult = DialogResult.OK);
        save.BackColor = Hex("#416489");
        save.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        name.TextChanged += (_, _) => Sync();
        Sync();
        Present(initial);
    }

    Button Command(string label, int x, int y, int w, Action callback)
    {
        var button = this.Add(Btn(label, w, callback), x, y);
        button.Height = 29;
        button.BackColor = Hex("#505050");
        button.Font = Face(12);
        button.Paint += (_, e) =>
        {
            if (button.Enabled) return;
            e.Graphics.Clear(Hex("#424242"));
            PaintText(e.Graphics, button.Text, button.ClientRectangle, 12, Hex("#a2a2a2"), false,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        return button;
    }

    void Sync() => save.Enabled = NewName.Length > 0 && (NewName != initial.Name || Replacement != null);

    void GoToReference()
    {
        if (uses.SelectedItem is not AssetUse { SceneId.Length: > 0 } target) return;
        if (save.Enabled && MessageBox.Show(this, "Descartar as mudanças e localizar a referência?", Text,
            MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        Jump = target;
        DialogResult = DialogResult.Retry;
    }

    void Delete()
    {
        if (!remove.Enabled) return;
        if (MessageBox.Show(this, $"Excluir “{initial.Name}” do projeto?\nO arquivo de origem ficará intacto.", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Remove = true;
        DialogResult = DialogResult.OK;
    }

    void Present(AssetPayload file)
    {
        if (play != null && stop != null) play.Enabled = stop.Enabled = false;
        try
        {
            details.Text = preview.Display(file);
            if (play != null && stop != null) play.Enabled = stop.Enabled = file.Kind == "audio" || preview.Animated;
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or FormatException or JsonException or ArgumentException)
        {
            details.Text = "Prévia indisponível";
            preview.ShowError(e.Message);
        }
    }

    void Replace()
    {
        using var dialog = new OpenFileDialog { Title = "Substituir arquivo", Filter = AssetPayload.Filter(initial.Kind) };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var file = AssetPayload.ReadFile(dialog.FileName);
            if (file.Kind != initial.Kind) throw new InvalidDataException("Selecione um recurso do mesmo tipo.");
            Replacement = file;
            Present(file);
            details.Text = "Substituição    ·    " + details.Text;
            Sync();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or
            FormatException or JsonException or ArgumentException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
