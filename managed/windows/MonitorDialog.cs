// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class ScriptMonitorDialog : Form
{
    const int InstanceH = 47, FieldH = 30;
    readonly JsonObject project;
    readonly string sceneId, ownerId, language;
    readonly NativeSession session;
    readonly ScriptMonitor monitor;
    readonly bool attached;
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 16 };
    readonly HashSet<string> marked = new(StringComparer.Ordinal);
    LiveScript[] visible = [];
    string focusKey = "", lastError = "";
    bool ready, waiting, running, closing, pauseRequested, stopForError, clearAccepted;
    LiveValue? Current => monitor.Fields.FirstOrDefault(f => f.Key == focusKey);
    bool Editable => ready && !waiting && !running;
    bool CanCopy => monitor.Selected?.BelongsTo(project) == true;

    readonly Surface top = new() { BackColor = Chrome.Field }, left = new() { BackColor = Chrome.Body },
        middle = new() { BackColor = Chrome.Body }, detail = new() { BackColor = Chrome.Body },
        bottom = new() { BackColor = Chrome.Field }, columns = new() { BackColor = Chrome.Field };
    readonly DockSurface instances = new() { Name = "instances" }, fields = new() { Name = "fields" };
    readonly TextBox filter = new()
    {
        Name = "search",
        Font = Face(13),
        PlaceholderText = "Filtrar objeto, classe ou ID",
        BackColor = Chrome.Split,
        ForeColor = Chrome.Light,
        BorderStyle = BorderStyle.FixedSingle,
        MaxLength = 128
    };
    readonly Label instanceTitle = Caption("", 232, 28, Chrome.Light, 13, true),
        fieldTitle = Caption("", 380, 32, Chrome.Light, 13, true),
        frameLabel = Caption("", 330, 36, Chrome.Text, 12.5f),
        status = Caption("", 760, 30, Chrome.Text, 12.5f),
        name = Caption("", 284, 28, Chrome.Light, 13, true),
        hint = Caption("", 284, 24, Chrome.Text, 12),
        tip = Caption("", 284, 36, Chrome.Text, 12),
        rule = Caption("", 284, 44, Chrome.Text, 12.5f);
    readonly MonitorInput input = new("live", 284), expected = new("target", 184);
    readonly MonitorPlot plot = new();
    readonly EditorChoice op = new(92) { Name = "operator" };
    readonly Label changed = Caption("Comparar com o valor atual", 185, 26, Chrome.Text, 12.5f);
    readonly CheckBox resume = new()
    {
        Name = "resume",
        Text = "Retomar a prévia ao fechar",
        AutoSize = true,
        ForeColor = Chrome.Light,
        FlatStyle = FlatStyle.Flat,
        Font = Face(12.5f)
    };
    readonly Button step, second, toggle, restart, open, mark, copy, apply, reset, arm, disarm;
    public bool ResumePreview => attached && resume.Checked;
    public MonitorCopy? Copy { get; private set; }
    public MonitorSource? Source { get; private set; }
    public event Action? PreviewChanged;

    static Button Cmd(string name, string command, int width, Action click, bool primary = false)
    {
        var b = Btn(command, width, click);
        b.Name = name;
        b.Height = 27;
        b.Font = Face(12.5f, primary);
        b.TabStop = true;
        b.BackColor = primary ? Chrome.Blue : Chrome.Button;
        b.ForeColor = primary ? Color.White : Chrome.Light;
        b.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        b.FlatAppearance.MouseDownBackColor = Chrome.Selected;
        b.Paint += (_, e) =>
        {
            if (b.Enabled) return;
            e.Graphics.Clear(Chrome.Head);
            PaintText(e.Graphics, b.Text, b.ClientRectangle, 12.5f, Chrome.Quiet, false,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        return b;
    }

    public ScriptMonitorDialog(JsonObject project, string sceneId, string ownerId, string language,
                               NativeSession? preview = null, bool resumePreview = false)
    {
        this.project = project;
        this.sceneId = sceneId;
        this.ownerId = ownerId;
        this.language = language;
        attached = preview != null;
        session = preview ?? new NativeSession { Muted = true };
        monitor = new ScriptMonitor(session);
        Text = "Somnium   /   Monitor de scripts C#";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Chrome.Black;
        ForeColor = Chrome.Light;
        Font = Face(12.5f);
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(1010, 582);
        ClientSize = new Size(1160, 665);
        Controls.AddRange([top, left, middle, detail, bottom]);
        top.Paint += (_, e) => Symbols.Draw(e.Graphics, "script", 13, 12, 22, Chrome.Light);
        top.Add(Caption("Monitor C#", 104, 43, Chrome.Light, 14, true), 44, 1);
        toggle = top.Add(Cmd("play", "Executar", 101, ToggleRun, true), 151, 9);
        step = top.Add(Cmd("step", "Passo", 75, () => Step(1)), 258, 9);
        second = top.Add(Cmd("second", "+ 60 passos", 106, () => Step(60)), 339, 9);
        restart = top.Add(Cmd("restart", "Reiniciar", 95, Restart), 451, 9);
        Tips.SetToolTip(toggle, "F5  •  Executar ou pausar com entradas neutras");
        Tips.SetToolTip(step, "F10  •  Um passo de 1/60 s");
        Tips.SetToolTip(second, "Até 60 passos. Uma condição pode interromper antes.");
        restart.Visible = !attached;
        frameLabel.TextAlign = ContentAlignment.MiddleRight;
        top.Add(frameLabel, attached ? 464 : 560, 5);
        left.Add(instanceTitle, 12, 4);
        left.Paint += (_, e) => Symbols.Draw(e.Graphics, "search", 12, 38, 16, Chrome.Text);
        left.Add(filter, 35, 35);
        Tips.SetToolTip(filter, "Ctrl+F  •  Pesquisar objeto, classe ou ID");
        left.Controls.Add(instances);
        open = left.Add(Cmd("source", attached ? "Parar e abrir arquivo .cs" : "Abrir arquivo .cs", 230,
            () => OpenSource(monitor.Selected)), 12, 0);
        Tips.SetToolTip(open, "F4  •  Abrir o arquivo no editor C#");
        filter.TextChanged += (_, _) => { instances.Offset = 0; Filter(); };
        instances.Render = PaintInstances;
        instances.Report = Error;
        instances.Wheel = (dy, _) => instances.ScrollBy(dy, visible.Length * InstanceH, instances.Height);
        instances.KeyDown += (_, e) => MoveSelection(e, true);

        middle.Add(fieldTitle, 13, 2);
        middle.Controls.AddRange([columns, fields]);
        columns.Paint += (_, e) => PaintColumns(e.Graphics);
        fields.Render = PaintFields;
        fields.Report = Error;
        fields.Wheel = (dy, _) => fields.ScrollBy(dy, monitor.Fields.Length * FieldH, fields.Height);
        fields.KeyDown += (_, e) => MoveSelection(e, false);
        mark = middle.Add(Cmd("mark", "Marcar editáveis", 142, MarkAll), 12, 0);
        copy = middle.Add(Cmd("copy", "Copiar para a cena", 210, () => Run(CopyToScene), true), 0, 0);
        Tips.SetToolTip(copy, "Aplicar os campos marcados em uma só operação. Ctrl+Z desfaz.");

        detail.Add(name, 14, 5);
        detail.Add(hint, 14, 31);
        detail.Add(input, 14, 58);
        input.Edited += Reconcile;
        input.Accept += ApplyValue;
        reset = detail.Add(Cmd("reset", "Reverter", 102, ResetInput), 14, 112);
        apply = detail.Add(Cmd("apply", "Aplicar na sessão", 174, ApplyValue, true), 124, 112);
        detail.Add(tip, 14, 141);
        detail.Paint += (_, e) => { using var p = new Pen(Chrome.Line); e.Graphics.DrawLine(p, 0, 185, detail.Width, 185); };
        detail.Add(Caption("Pausa condicional", 274, 28, Chrome.Light, 13, true), 14, 190);
        detail.Add(op, 14, 223);
        detail.Add(expected, 114, 223);
        detail.Add(changed, 114, 222);
        op.SelectedIndexChanged += (_, _) => { expected.Visible = op.SelectedIndex > 0; changed.Visible = !expected.Visible; };
        expected.Accept += Arm;
        arm = detail.Add(Cmd("arm", "Definir condição", 151, Arm), 14, 279);
        disarm = detail.Add(Cmd("disarm", "Remover", 125, Disarm), 173, 279);
        detail.Add(rule, 14, 310);
        detail.Controls.Add(plot);
        bottom.Add(status, 12, 1);
        status.Name = "status";
        resume.Checked = resumePreview;
        resume.Visible = attached;
        bottom.Add(resume, 0, 6);

        pulse.Tick += (_, _) => { if (running && !waiting) Run(() => Advance(1), true); };
        session.Log += ScriptLog;
        Load += (_, _) => Run(Connect);
        Resize += (_, _) => Arrange();
        FormClosing += ClosingMonitor;
        Arrange();
        instanceTitle.Text = "Instâncias";
        fieldTitle.Text = "Campos";
        Inform(attached ? "Lendo a prévia em pausa…" : "Compilando a cena em uma sessão isolada…");
        Reconcile();
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (w < 950 || h < 505) return;
        int body = h - 81;
        top.SetBounds(0, 0, w, 45);
        frameLabel.Width = w - frameLabel.Left - 14;
        left.SetBounds(0, 47, 254, body);
        filter.Width = left.Width - 47;
        instances.SetBounds(0, 68, left.Width, body - 114);
        open.Top = body - 37;
        middle.SetBounds(256, 47, w - 570, body);
        fieldTitle.Width = middle.Width - 26;
        columns.SetBounds(0, 36, middle.Width, 26);
        fields.SetBounds(0, 62, middle.Width, body - 108);
        mark.Top = copy.Top = body - 37;
        copy.Left = middle.Width - copy.Width - 12;
        detail.SetBounds(w - 312, 47, 312, body);
        plot.SetBounds(14, 361, 284, Math.Max(40, body - 374));
        bottom.SetBounds(0, h - 32, w, 32);
        resume.Left = w - resume.Width - 12;
        status.Width = (attached ? resume.Left : w) - 26;
        columns.Invalidate();
        instances.Invalidate();
        fields.Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F5: ToggleRun(); return true;
            case Keys.F10: Step(1); return true;
            case Keys.F4 when !op.Focused && !input.ContainsFocus && !expected.ContainsFocus:
                OpenSource(monitor.Selected); return true;
            case Keys.Control | Keys.F: filter.Focus(); filter.SelectAll(); return true;
            case Keys.Escape when running: ToggleRun(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            pulse.Dispose();
            session.Log -= ScriptLog;
            if (!attached) session.Dispose();
        }
        base.Dispose(disposing);
    }
}
