// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class ScriptMonitorDialog
{
    void Inform(string message, bool error = false)
    {
        if (IsDisposed) return;
        status.Text = Inline(message);
        status.ForeColor = error ? Chrome.Error : Chrome.Text;
        Tips.SetToolTip(status, message);
    }

    void ScriptLog(string message, bool error)
    {
        if (!error) return;
        lastError = message;
        stopForError = pauseRequested = true;
    }

    void Error(Exception ex)
    {
        if (IsDisposed || closing) return;
        running = false;
        pulse.Stop();
        resume.Checked = false;
        lastError = ex.Message;
        Inform(ex.Message, true);
    }

    void Reconcile()
    {
        if (IsDisposed) return;
        bool editable = Editable;
        bool settled = editable && !input.Dirty;
        bool active = settled && monitor.Playing;
        var member = Current;
        bool write = editable && member is { Writable: true, Complete: true };
        input.Editable(write);
        apply.Enabled = reset.Enabled = write && input.Dirty;
        toggle.Text = running ? "Pausar" : "Executar";
        toggle.Enabled = active || running;
        step.Enabled = second.Enabled = active;
        restart.Enabled = settled && !attached;
        mark.Enabled = settled && CanCopy && monitor.Fields.Any(f => f.Copyable);
        mark.Text = marked.Count == 0 ? "Marcar editáveis" : "Desmarcar todos";
        copy.Enabled = settled && CanCopy && marked.Count > 0;
        copy.Text = (attached ? "Parar e copiar" : "Copiar para a cena") + (marked.Count > 0 ? $" ({marked.Count})" : "");
        op.Enabled = expected.Enabled = arm.Enabled = active && member is { Complete: true };
        disarm.Enabled = editable && monitor.Condition != null;
        bool diagnostic = MonitorSource.FromDiagnostic(project, lastError) != null;
        open.Enabled = !waiting && !running && (monitor.Selected != null || diagnostic);
        if (monitor.Selected == null && diagnostic) open.Text = "Abrir diagnóstico .cs";
        else open.Text = attached ? "Parar e abrir arquivo .cs" : "Abrir arquivo .cs";
        rule.Text = monitor.Condition != null ? "Pausar em   " + monitor.Condition.Label(monitor.Scene) :
            monitor.Hit != null ? "Condição atingida   " + monitor.Hit.Label(monitor.Scene) :
            "A condição será verificada ao fim de cada passo.";
        rule.ForeColor = monitor.Condition != null ? Warn : monitor.Hit != null ? Success : Chrome.Text;
        Tips.SetToolTip(rule, rule.Text);
        if (ready) FrameText();
    }

    void FrameText()
    {
        string mode = attached ? "Prévia" : "Sessão isolada";
        string state = !monitor.Playing ? "Fim de jogo" : running ? "Executando" : "Pausa";
        frameLabel.Text = $"{mode}   ·   {state}   ·   Quadro {monitor.Frame}   ·   {monitor.State.N("time"):0.000} s";
        Tips.SetToolTip(frameLabel, monitor.Scene.S("name"));
    }

    async void Run(Func<Task> action, bool periodic = false)
    {
        if (waiting || closing || IsDisposed) return;
        waiting = true;
        try
        {
            if (!periodic) Reconcile();
            await action();
        }
        catch (Exception ex) { Error(ex); }
        finally
        {
            waiting = false;
            if (!IsDisposed)
            {
                if (closing) Close();
                else if (!periodic || !running) Reconcile();
            }
        }
    }

    async Task Connect()
    {
        if (!attached) await session.StartAsync(project, sceneId, language);
        await monitor.RefreshAsync(ownerId);
        if (IsDisposed || closing) return;
        ready = true;
        Bind(true);
        if (stopForError) { resume.Checked = false; Inform(lastError, true); }
        else if (monitor.Instances.Length == 0) Inform("A cena ainda não contém instâncias C# carregadas.");
        else Inform(attached ? "Prévia em pausa. Os passos no monitor usam entrada neutra." :
            "Sessão isolada sem som ou progresso salvo. Marque os campos que deseja copiar para a cena.");
    }

    void Bind(bool newInstance, bool forceReveal = false)
    {
        if (newInstance)
        {
            fields.Offset = 0;
            focusKey = "";
            marked.Clear();
        }
        else marked.RemoveWhere(k => !monitor.Fields.Any(f => f.Key == k && f.Copyable));
        Filter();
        if (newInstance || forceReveal) Reveal(instances, Array.FindIndex(visible, i => i.Same(monitor.Selected)), InstanceH);
        var first = monitor.Fields.FirstOrDefault(f => f.Writable && f.Complete) ?? monitor.Fields.FirstOrDefault();
        string previous = focusKey;
        if (monitor.Hit != null && forceReveal) focusKey = monitor.Hit.Field.Key;
        if (Current == null) focusKey = first?.Key ?? "";
        fieldTitle.Text = monitor.Selected == null ? "Campos" :
            monitor.Selected.Type + $"   /   Campos ({monitor.Fields.Length})";
        if (newInstance || forceReveal) Reveal(fields, Array.FindIndex(monitor.Fields, f => f.Key == focusKey), FieldH);
        UpdateField(newInstance || previous != focusKey);
    }

    void UpdateField(bool resetPlot)
    {
        var member = Current;
        fields.Invalidate();
        plot.Observe(monitor.Frame, member, monitor.Scene, resetPlot);
        if (running && !resetPlot)
        {
            input.Bind(member, monitor.Scene);
            return;
        }
        name.Text = member == null ? "Valor da instância" : member.Name + "    ·    " + member.Kind;
        hint.Text = member == null ? "" : !member.Complete ? "Incompleto   ·   somente leitura" :
            (member.Writable ? "Editável   ·   " : "Somente leitura   ·   ") + member.Hint;
        tip.Text = member?.Tooltip is { Length: > 0 } description ? description :
            member?.Writable == true ? "Aplicar afeta somente a sessão em andamento." : "Campos privados ou imutáveis podem ser observados.";
        Tips.SetToolTip(name, member?.Key ?? "");
        Tips.SetToolTip(tip, tip.Text);
        input.Bind(member, monitor.Scene);
        var watch = monitor.Condition ?? monitor.Hit;
        if (watch?.Script.Same(monitor.Selected) != true || watch.Field.Key != focusKey) watch = null;
        var comparison = member != null && watch != null && watch.Operator != "Mudou"
            ? member with { Value = watch.Target, IsNull = false } : member;
        expected.Bind(comparison, monitor.Scene);
        op.Items.Clear();
        if (member != null)
        {
            op.Items.AddRange(member.Operators);
            op.SelectedItem = watch?.Operator ?? "Mudou";
        }
        changed.Visible = member != null && op.SelectedIndex == 0;
        expected.Visible = op.SelectedIndex > 0;
    }

    bool Settled()
    {
        if (!Editable) return false;
        if (!input.Dirty) return true;
        Inform("Aplique ou reverta o valor em edição antes de continuar.", true);
        return false;
    }

    bool Confirm(string text) => MessageBox.Show(this, text, Text, MessageBoxButtons.YesNo,
        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    void Choose(LiveScript script)
    {
        if (!Settled() || script.Same(monitor.Selected)) return;
        if (marked.Count > 0 && !Confirm("Trocar a instância e limpar a seleção de campos para cópia?")) return;
        Run(async () =>
        {
            await monitor.SelectAsync(script);
            Bind(true);
            Inform(CanCopy ? "Marque os campos editáveis para copiar valores à cena." : "Instância criada durante a execução.");
        });
    }

    void Choose(LiveValue member)
    {
        if (!Settled() || member.Key == focusKey) return;
        focusKey = member.Key;
        Reveal(fields, Array.FindIndex(monitor.Fields, f => f.Key == focusKey), FieldH);
        UpdateField(true);
        Reconcile();
    }

    void ResetInput()
    {
        if (!Editable) return;
        input.Bind(Current, monitor.Scene);
        Reconcile();
        Inform("Valor em edição revertido para o da sessão.");
    }

    void ApplyValue()
    {
        if (!apply.Enabled || !Editable || Current == null) return;
        Run(async () =>
        {
            var current = await monitor.WriteAsync(focusKey, input.Raw);
            UpdateField(false);
            Inform($"{current.Name}   =   {current.Display(monitor.Scene)}   ·   alteração em pausa, apenas nesta sessão.");
        });
    }

    void Mark(LiveValue member)
    {
        if (!Settled() || !CanCopy || !member.Copyable) return;
        if (!marked.Remove(member.Key)) marked.Add(member.Key);
        fields.Invalidate();
        Reconcile();
    }

    void MarkAll()
    {
        if (!Settled() || !CanCopy) return;
        if (marked.Count != 0) marked.Clear();
        else foreach (var f in monitor.Fields.Where(f => f.Copyable)) marked.Add(f.Key);
        fields.Invalidate();
        Reconcile();
    }

    async Task CopyToScene()
    {
        var plan = await monitor.PrepareAsync(project, marked);
        if (IsDisposed || closing) return;
        string destination = monitor.Scene.S("name") + "   /   " + monitor.Selected!.Name + "   /   " + monitor.Selected.Type;
        string prompt = attached ? "Parar a prévia e copiar os campos para a cena?" : "Copiar os campos para a cena e fechar a sessão?";
        if (!Confirm(prompt + "\n\n" + destination + "\n\n" + plan.Summary + "\n\nCtrl+Z desfaz a cópia inteira.")) return;
        Copy = plan;
        clearAccepted = closing = true;
    }

    void OpenSource(LiveScript? item, LiveValue? member = null)
    {
        if (waiting || running || closing) return;
        var source = MonitorSource.For(project, item, member) ?? MonitorSource.FromDiagnostic(project, lastError);
        if (source == null) { Inform("Não foi encontrado um arquivo .cs para esta instância."); return; }
        if ((attached || marked.Count > 0 || input.Dirty) &&
            !Confirm("Encerrar " + (attached ? "a prévia" : "a sessão de teste") +
                " sem copiar os campos e abrir " + source.File.S("name") + "?")) return;
        Source = source;
        clearAccepted = true;
        Close();
    }

    void Arm()
    {
        if (!arm.Enabled || !Settled() || Current == null || monitor.Selected == null) return;
        try
        {
            monitor.Condition = MonitorCondition.Arm(monitor.Selected, Current, op.Text, expected.Raw);
            Inform("Condição definida. Execute ou avance um passo para iniciar a comparação.");
            UpdateRule();
        }
        catch (Exception ex) { Error(ex); }
    }

    void Disarm()
    {
        if (!Editable) return;
        monitor.Condition = null;
        Inform("Condição removida.");
        UpdateRule();
    }

    void UpdateRule()
    {
        fields.Invalidate();
        instances.Invalidate();
        Reconcile();
    }

    void Restart()
    {
        if (attached || !Settled()) return;
        if (marked.Count > 0 && !Confirm("Reiniciar sem copiar os campos marcados?")) return;
        Run(async () =>
        {
            stopForError = false;
            lastError = "";
            await monitor.RestartAsync(ownerId);
            Bind(true);
            Inform(stopForError ? lastError : "Sessão reiniciada com os valores iniciais da cena.", stopForError);
        });
    }

    void ToggleRun()
    {
        if (running)
        {
            pauseRequested = true;
            running = false;
            pulse.Stop();
            if (!waiting) Run(() => RefreshState(false));
            return;
        }
        if (!Settled() || !monitor.Playing) return;
        pauseRequested = stopForError = false;
        running = true;
        Inform("Executando em passos de 1/60 s, com entrada neutra. F5 pausa.");
        Reconcile();
        pulse.Start();
    }

    void Step(int steps)
    {
        if (!Settled() || !monitor.Playing) return;
        pauseRequested = stopForError = false;
        Run(() => Advance(steps));
    }

    async Task Advance(int steps)
    {
        var scene = monitor.Scene;
        await monitor.AdvanceAsync(steps, () => pauseRequested || closing);
        if (IsDisposed || closing) return;
        bool sceneChanged = !ReferenceEquals(scene, monitor.Scene);
        if (monitor.Hit != null || monitor.Interrupted != null || !monitor.Playing || stopForError || pauseRequested)
        {
            running = false;
            pulse.Stop();
            resume.Checked = false;
        }
        if (!running || sceneChanged || monitor.Frame % 6 == 0) await RefreshState(sceneChanged);
    }

    async Task RefreshState(bool sceneChanged)
    {
        var previous = monitor.Selected;
        await monitor.RefreshAsync(ownerId);
        if (IsDisposed || closing) return;
        if (monitor.Hit != null) filter.Clear();
        Bind(sceneChanged || previous?.Same(monitor.Selected) != true, monitor.Hit != null);
        PreviewChanged?.Invoke();
        FrameText();
        if (stopForError) Inform(lastError, true);
        else if (monitor.Interrupted != null) Inform(monitor.Interrupted, true);
        else if (monitor.Hit != null) Inform("Condição atingida no quadro " + monitor.Frame + ". A execução está em pausa.");
        else if (!monitor.Playing) Inform("Fim de jogo. Os valores finais podem ser inspecionados.");
        else if (!running) Inform("Pausa   ·   Quadro " + monitor.Frame + ". F5 continua, F10 avança um passo.");
    }

    void ClosingMonitor(object? sender, FormClosingEventArgs e)
    {
        pulse.Stop();
        running = false;
        pauseRequested = true;
        if (!clearAccepted && (input.Dirty || marked.Count > 0) && !Confirm("Fechar sem copiar os campos ou aplicar o valor em edição?"))
        {
            e.Cancel = true;
            if (!waiting && ready && !input.Dirty) Run(() => RefreshState(false));
            return;
        }
        clearAccepted = closing = true;
        if (waiting)
        {
            e.Cancel = true;
            if (!attached) session.Dispose();
        }
    }
}
