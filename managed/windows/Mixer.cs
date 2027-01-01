// SPDX-License-Identifier: MIT
using Timer = System.Windows.Forms.Timer;
using Source = Somnium.Windows.MixerModel.Source;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    void OpenMixer()
    {
        if (!CanEdit) return;
        using var window = new MixerDialog(project, scene.S("id"), ActiveEntity?.S("id"));
        if (window.ShowDialog(this) != DialogResult.OK || window.Result is not JsonObject accepted) return;
        Change(() => MixerModel.Apply(accepted, project, scene));
        Log("Mixagem atualizada. Ctrl + Z restaura os volumes e os clipes anteriores.");
    }
}

internal sealed partial class MixerDialog : Form
{
    readonly MixerModel mix;
    readonly Surface top = new() { BackColor = Chrome.Field }, footer = new() { BackColor = Chrome.Field },
        browser = new() { BackColor = Chrome.Body }, inspector = new() { BackColor = Chrome.Body };
    readonly DockSurface channels = new() { Name = "channels" }, master = new() { Name = "master" },
        waveform = new() { Name = "waveform" };
    readonly TextBox filter = new()
    {
        Font = Face(12.5f),
        BackColor = Chrome.Split,
        ForeColor = Chrome.Light,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = "Buscar fontes",
        Name = "search"
    };
    readonly EditorChoice clips = new(306) { Name = "clips" }, receiver = new(270) { Name = "receiver" };
    readonly Label message = Caption("", 400, 32, Chrome.Text, 12.5f),
        title = Caption("", 306, 29, Chrome.Light, 14, true), descriptor = Caption("", 306, 24, Chrome.Text, 12),
        listener = Caption("", 306, 24, Chrome.Text, 12), clipInfo = Caption("", 306, 22, Chrome.Text, 12),
        sourceDb = Caption("", 108, 24, Chrome.Text, 12.5f), total = Caption("", 233, 25, Chrome.Text, 12.5f);
    readonly NumericUpDown percent = new()
    {
        Name = "gain",
        ForeColor = Chrome.Light,
        BackColor = Chrome.Split,
        Width = 95,
        Font = Face(13),
        Minimum = 0,
        Maximum = 100,
        DecimalPlaces = 2,
        BorderStyle = BorderStyle.FixedSingle,
        Increment = 1
    };
    readonly CheckBox auto = Option("Tocar ao iniciar a cena", "autoplay"), loop = Option("Repetir clipe WAV", "loop"),
        spatial = Option("Som espacial", "spatial");
    readonly Timer pulse = new() { Interval = 45 };
    readonly List<Source> visible = [];
    readonly List<JsonObject> candidates = [];
    readonly Button pause, playAll, stopAll, play, stop, add, apply, cancel;
    Dictionary<string, NativeAudio.Meter> meters = [];
    NativeAudio.Waveform? wave;
    Source? current;
    bool populating, committing, released;
    internal JsonObject? Result { get; private set; }
    internal MixerModel Model => mix;
    internal Source? Selected => current;

    public MixerDialog(JsonObject project, string sceneId, string? entity, bool silent = false)
    {
        mix = new MixerModel(project, sceneId, silent);
        Text = "Somnium   /   Mixer de áudio   /   " + mix.Scene.S("name");
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Chrome.Black; ForeColor = Chrome.Light; Font = Face(12.5f);
        AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(965, 623); ClientSize = new Size(1120, 661);
        ShowInTaskbar = false; KeyPreview = true;
        Controls.AddRange([top, footer, browser, inspector, master, channels]);
        top.Paint += (_, e) => Symbols.Draw(e.Graphics, "sound", 14, 12, 18, Chrome.Light);
        top.Add(Caption("Mixer de áudio", 157, 40, Chrome.Light, 14, true), 41, 1);
        playAll = top.Add(Command("Reproduzir todas", 136, () =>
        {
            int count = mix.PlayAll();
            Note(count == 1 ? "Uma fonte em reprodução." : count + " fontes em reprodução.");
        }, true), 192, 8);
        pause = top.Add(Command("Pausar", 86, () => mix.Pause(!mix.Paused)), 335, 8);
        stopAll = top.Add(Command("Parar", 74, () => { mix.Stop(); Note("Pré-escuta encerrada."); }), 428, 8);
        top.Add(Command("Limpar M / S", 118, () => { mix.ClearListening(); Note(); }), 524, 8);
        top.Add(total, 660, 8);
        master.Render = DrawMaster;
        master.Report = channels.Report = waveform.Report = Report;
        channels.Render = DrawChannels;
        channels.Wheel = (delta, _) => channels.ScrollBy(delta, visible.Count * RowHeight, channels.Height);
        waveform.Render = DrawWaveform;
        browser.Paint += (_, e) => Symbols.Draw(e.Graphics, "search", 11, 12, 15, Chrome.Text);
        browser.Add(filter, 31, 8);
        browser.Add(receiver, 0, 7);
        add = browser.Add(Command("+ Fonte", 89, AddSource), 0, 6);
        filter.TextChanged += (_, _) => { channels.Offset = 0; Filter(); };
        inspector.Add(title, 16, 8);
        inspector.Add(descriptor, 16, 35);
        inspector.Add(Caption("Clipe ou efeito", 225, 23, Chrome.Light, 12.5f, true), 16, 70);
        inspector.Add(clips, 16, 96);
        inspector.Add(clipInfo, 16, 123);
        inspector.Add(waveform, 16, 151);
        waveform.Size = new Size(306, 110);
        play = inspector.Add(Command("Reproduzir", 144, () => Preview(current!), true), 16, 271);
        stop = inspector.Add(Command("Parar fonte", 154, () => mix.Stop(current!)), 168, 271);
        inspector.Add(Caption("Volume (%)", 97, 25, Chrome.Text, 12.5f), 16, 315);
        inspector.Add(percent, 116, 316);
        inspector.Add(sourceDb, 222, 315);
        inspector.Add(auto, 17, 354);
        inspector.Add(loop, 17, 384);
        inspector.Add(spatial, 17, 414);
        inspector.Add(listener, 17, 449);
        inspector.Add(Caption("M   Silenciar     ·     S   Solo", 303, 24, Chrome.Text, 12), 17, 491);
        inspector.Add(Caption("M e S valem apenas na pré-escuta.", 306, 22, Chrome.Text, 12), 17, 514);
        inspector.AutoScroll = true;
        footer.Add(message, 13, 5);
        cancel = footer.Add(Command("Cancelar", 96, Close), 0, 8);
        apply = footer.Add(Command("Aplicar", 106, async () => await Submit(), true), 0, 8);
        title.UseMnemonic = descriptor.UseMnemonic = listener.UseMnemonic = clipInfo.UseMnemonic = message.UseMnemonic = false;
        clips.SelectedIndexChanged += (_, _) =>
        {
            if (populating || current == null || clips.SelectedItem is not MixerModel.ClipOption option) return;
            Guard(() =>
            {
                Note();
                mix.Assign(current, option);
                SelectSource(current);
                Filter();
            });
        };
        percent.ValueChanged += (_, _) =>
        {
            if (!populating && current != null) SetGain(current, (double)percent.Value / 100);
        };
        foreach (var check in new[] { auto, loop, spatial })
            check.CheckedChanged += (_, _) =>
            {
                if (populating || current == null) return;
                Guard(() =>
                {
                    bool stopped = check == loop && meters.ContainsKey(current.Id);
                    mix.SetOption(current, check.Name, check.Checked);
                    if (stopped) Note("Repetição alterada. Reproduza a fonte novamente para ouvir a mudança.");
                });
            };
        Resize += (_, _) => Arrange();
        FormClosing += BeforeClose;
        pulse.Tick += (_, _) => RefreshMeters();
        Arrange();
        PopulateCandidates(entity);
        Filter();
        Note();
        SelectSource(mix.Sources.FirstOrDefault(s => s.Id == entity) ?? mix.Sources.FirstOrDefault());
        RevealCurrent();
        RefreshMeters();
    }

    static CheckBox Option(string label, string key)
    {
        var check = new CheckBox { Name = key, Text = label, AutoSize = true, Font = Face(12.5f), ForeColor = Chrome.Light };
        check.Paint += (_, e) =>
        {
            if (check.Enabled) return;
            e.Graphics.Clear(Chrome.Body);
            using var outline = new Pen(Chrome.Dim);
            e.Graphics.DrawRectangle(outline, 1, (check.Height - 12) / 2, 11, 11);
            if (check.Checked) Symbols.Draw(e.Graphics, "check", 0, (check.Height - 13) / 2, 13, Chrome.Quiet);
            PaintText(e.Graphics, label, new Rectangle(15, 0, check.Width - 15, check.Height), 12.5f, Chrome.Quiet);
        };
        return check;
    }

    Button Command(string caption, int width, Action run, bool primary = false)
    {
        var button = Btn(caption, width, () => Guard(run));
        button.Height = 26;
        button.TabStop = true;
        button.BackColor = primary ? Chrome.Blue : Chrome.Button;
        button.FlatAppearance.MouseOverBackColor = primary ? Chrome.Active : Chrome.Over;
        button.ForeColor = primary ? Color.White : Chrome.Light;
        button.Font = Face(12.5f, primary);
        button.Paint += (_, e) =>
        {
            if (button.Enabled) return;
            e.Graphics.Clear(Chrome.Head);
            TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, Chrome.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
        return button;
    }

    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        int contentWidth = w - 344;
        top.SetBounds(0, 0, w, 42);
        total.Width = w - total.Left - 15;
        total.TextAlign = ContentAlignment.MiddleRight;
        master.SetBounds(0, 43, contentWidth, 86);
        browser.SetBounds(0, 130, contentWidth, 39);
        filter.Width = contentWidth - 409;
        add.Left = contentWidth - add.Width - 10;
        receiver.Left = add.Left - receiver.Width - 7;
        channels.SetBounds(0, 170, contentWidth, h - 214);
        inspector.SetBounds(contentWidth + 1, 43, 343, h - 87);
        footer.SetBounds(0, h - 43, w, 43);
        apply.Left = w - apply.Width - 12;
        cancel.Left = apply.Left - cancel.Width - 7;
        message.Width = cancel.Left - 26;
    }

    void Guard(Action command)
    {
        if (committing || released) return;
        try { command(); }
        catch (Exception ex) { Report(ex); }
        if (!released && !IsDisposed) RefreshMeters();
    }

    void Note(string text = "A pré-escuta usa o volume do projeto. Aplicar grava as alterações no projeto em memória.", bool error = false)
    {
        message.Text = text;
        message.ForeColor = error ? Chrome.Error : Chrome.Text;
        Tips.SetToolTip(message, text);
    }
    void Report(Exception ex) => Note(ex.Message, true);

    void PopulateCandidates(string? preferred)
    {
        candidates.Clear();
        candidates.AddRange(mix.Candidates.OrderBy(o => o.S("name")));
        receiver.BeginUpdate();
        receiver.Items.Clear();
        foreach (var obj in candidates) receiver.Items.Add(obj.S("name"));
        add.Enabled = receiver.Enabled = candidates.Count > 0;
        if (candidates.Count > 0) receiver.SelectedIndex = Math.Max(0, candidates.FindIndex(e => e.S("id") == preferred));
        receiver.EndUpdate();
        Tips.SetToolTip(receiver, "Escolha um objeto da cena para acrescentar uma fonte de áudio.");
    }

    void AddSource()
    {
        if (receiver.SelectedIndex < 0) return;
        var source = mix.Add(candidates[receiver.SelectedIndex].S("id"));
        filter.Clear();
        PopulateCandidates(null);
        Filter(); SelectSource(source); RevealCurrent();
        Note("Fonte criada em " + source.Name + ". Use Aplicar para confirmar.");
    }

    void Filter()
    {
        string term = filter.Text.Trim();
        visible.Clear();
        visible.AddRange(mix.Sources.Where(s => term.Length == 0 || s.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            (mix.Clip(s)?.Label.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false)));
        channels.Clamp(visible.Count * RowHeight, channels.Height);
        channels.Invalidate();
    }

    void RevealCurrent()
    {
        if (current == null) return;
        int at = visible.IndexOf(current) * RowHeight;
        if (at < 0) return;
        if (at < channels.Offset) channels.Offset = at;
        if (at + RowHeight > channels.Offset + channels.Height) channels.Offset = at + RowHeight - channels.Height;
        channels.Invalidate();
    }

    void SelectSource(Source? source)
    {
        populating = true;
        current = source;
        wave = null;
        try
        {
            bool exists = source != null;
            title.Text = source?.Name ?? "Nenhuma fonte de áudio";
            descriptor.Text = source == null ? "Escolha um objeto e use + Fonte." :
                source.Active ? "Fonte de áudio    ·    Ativa" : "Fonte de áudio    ·    Objeto inativo";
            clips.Enabled = auto.Enabled = spatial.Enabled = percent.Enabled = exists;
            if (clips.Items.Count == 0) clips.Items.AddRange(mix.Clips.ToArray());
            clips.SelectedItem = source == null ? null : mix.Clip(source);
            percent.Value = source != null ? Math.Clamp((decimal)source.Volume * 100, 0, 100) : 0;
            sourceDb.Text = source == null ? "" : Decibels(source.Volume);
            spatial.Checked = source?.Sound.B("spatial") == true;
            auto.Checked = source?.Sound.B("autoplay") == true;
            loop.Checked = source?.Sound.B("loop") == true;
            loop.Enabled = source != null && mix.Clip(source)?.Imported == true;
            listener.Text = "Ouvinte    " + mix.ListenerName;
            Tips.SetToolTip(listener, "Posição do primeiro controlador ativo, da câmera principal ou da origem da cena.");
            try { if (source != null) wave = mix.Waveform(source); }
            catch (Exception ex) { Report(ex); }
            play.Enabled = wave != null;
            stop.Enabled = source != null && meters.ContainsKey(source.Id);
            clipInfo.Text = wave == null ? source?.Playable == true ? "Clipe incompatível ou ausente." : "Sem clipe selecionado." :
                $"{wave.Duration:0.000} s     ·     {wave.Rate} Hz     ·     {(wave.Channels == 1 ? "Mono" : "Estéreo")}";
            channels.Invalidate();
            waveform.Invalidate();
        }
        finally { populating = false; }
    }

    void SetGain(Source? source, double gain)
    {
        if (source == null) mix.Master = gain;
        else
        {
            mix.SetVolume(source, gain);
            if (current == source)
            {
                populating = true;
                try { percent.Value = Math.Round((decimal)source.Volume * 100, 2); }
                finally { populating = false; }
                sourceDb.Text = Decibels(gain);
            }
        }
        RefreshMeters();
    }

    void Preview(Source source)
    {
        mix.Play(source);
        Note(mix.Audible(source) ? "Reproduzindo   " + source.Name : "A fonte está silenciada por M ou Solo.");
    }

    void RefreshMeters()
    {
        if (released || IsDisposed) return;
        bool wasPlaying = meters.Count > 0;
        meters = mix.Meters();
        if (wasPlaying && meters.Count == 0 && message.Text.StartsWith("Reproduzindo")) Note("Pré-escuta concluída.");
        if (mix.Failure is string error) { mix.Stop(); meters.Clear(); Note(error, true); }
        int count = meters.Count;
        playAll.Enabled = mix.Sources.Count > 0;
        pause.Enabled = stopAll.Enabled = count > 0;
        pause.Text = mix.Paused ? "Continuar" : "Pausar";
        stop.Enabled = current != null && meters.ContainsKey(current.Id);
        total.Text = $"{mix.Sources.Count} fontes    ·    {count} em pré-escuta";
        pulse.Enabled = count > 0 && !mix.Paused;
        channels.Invalidate(); waveform.Invalidate(); master.Invalidate();
    }

    void BeforeClose(object? sender, FormClosingEventArgs e)
    {
        if (Result != null) return;
        if (committing) { e.Cancel = true; return; }
        mix.Stop();
        if (mix.Changed && MessageBox.Show(this, "Descartar as alterações de áudio?", "Somnium",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            e.Cancel = true;
    }

    async Task Submit()
    {
        if (committing || !ValidateChildren(ValidationConstraints.Enabled | ValidationConstraints.Visible)) return;
        mix.Stop();
        if (!mix.Changed) { DialogResult = DialogResult.Cancel; return; }
        committing = true;
        foreach (Control child in Controls) child.Enabled = false;
        UseWaitCursor = true;
        Note("Conferindo as fontes da cena…");
        try
        {
            using var session = new NativeSession { Muted = true };
            var accepted = await session.ValidateAsync(mix.Draft);
            if (!IsDisposed) { Result = accepted; DialogResult = DialogResult.OK; }
        }
        catch (Exception ex) { if (!IsDisposed) Report(ex); }
        finally
        {
            committing = false;
            if (!IsDisposed)
            {
                foreach (Control child in Controls) child.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (committing) return true;
        switch (keyData)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Control | Keys.F: filter.Focus(); filter.SelectAll(); return true;
            case Keys.Control | Keys.Enter: _ = Submit(); return true;
            case Keys.Space when channels.Focused && current != null:
                Guard(() => { if (meters.ContainsKey(current.Id)) mix.Stop(current); else Preview(current); });
                return true;
            case Keys.M when channels.Focused && current != null:
                Guard(() => mix.ToggleMute(current)); return true;
            case Keys.S when channels.Focused && current != null:
                Guard(() => mix.ToggleSolo(current)); return true;
            case Keys.Left or Keys.Right when channels.Focused && current != null:
                SetGain(current, Math.Clamp(current.Volume + (keyData == Keys.Left ? -.01 : .01), 0, 1));
                return true;
            case Keys.Up or Keys.Down when channels.Focused && visible.Count > 0:
                int index = current == null ? 0 : visible.IndexOf(current) + (keyData == Keys.Up ? -1 : 1);
                SelectSource(visible[Math.Clamp(index, 0, visible.Count - 1)]);
                RevealCurrent();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !released)
        {
            released = true;
            pulse.Dispose();
            mix.Dispose();
        }
        base.Dispose(disposing);
    }
}
