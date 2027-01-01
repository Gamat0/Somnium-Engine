// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Cada sessão possui sua própria cópia. Só o arquivo da sessão que terminou
    // normalmente pode ser descartado aqui. Versões anteriores permanecem disponíveis.
    string? journal;
    bool writingJournal;
    long nextJournal;
    int revision, archivedRevision;
    string RecoveryFolder => Path.Combine(Documents, "Recuperação");
    void ForgetRecovery()
    {
        string? prior = journal;
        journal = null; archivedRevision = revision;
        nextJournal = clock.ElapsedMilliseconds + 60000;
        if (prior == null) return;
        try { File.Delete(prior); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex.Message); }
    }
    void RecoveryTick()
    {
        if (player || covers || Automated || writingJournal || clock.ElapsedMilliseconds < nextJournal) return;
        nextJournal = clock.ElapsedMilliseconds + 60000;
        if (archivedRevision != revision) _ = WriteRecovery();
    }
    async Task WriteRecovery()
    {
        if (writingJournal || archivedRevision == revision) return;
        writingJournal = true;
        string? temp = null;
        try
        {
            int current = revision;
            string data = project.ToJsonString();
            if (data == saved) { ForgetRecovery(); return; }
            var marker = JsonSerializer.Serialize(new { scene = scene.S("id"), selected });
            data = data[..^1] + ",\"_recovery\":" + marker + "}";
            if (System.Text.Encoding.UTF8.GetByteCount(data) > 96L * 1024 * 1024)
                throw new IOException("O projeto excede os 96 MiB da cópia de recuperação.");
            string name = SafeName(project.S("name"));
            Directory.CreateDirectory(RecoveryFolder);
            var path = journal ??= Path.Combine(RecoveryFolder, $"{name[..Math.Min(name.Length, 55)]} - {DateTime.Now:yyyyMMdd-HHmmss}-{Id()}.somnium");
            temp = path + "." + Id() + ".tmp";
            await File.WriteAllTextAsync(temp, data);
            if (IsDisposed || path != journal) return;
            File.Move(temp, path, true);
            archivedRevision = current; temp = null;
        }
        catch (Exception e)
        {
            if (!IsDisposed) Log("Cópia de recuperação não gravada. " + e.Message, true);
        }
        finally
        {
            writingJournal = false;
            if (temp != null) try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Debug.WriteLine(e.Message); }
        }
    }
    void ShowRecovery()
    {
        if (busy || game != null) return;
        try { DesktopLauncher.OpenEditor(PickRecovery(this, Documents), warp); }
        catch (Exception ex) { Failure(ex); }
    }
    internal static ProjectRequest? PickRecovery(Form owner, string documents)
    {
        var options = new List<(FileInfo file, string kind)>();
        foreach (var group in new[] { (Path.Combine(documents, "Recuperação"), "Recuperação"), (Path.Combine(documents, "Backups"), "Antes de salvar") })
            if (Directory.Exists(group.Item1))
                options.AddRange(new DirectoryInfo(group.Item1).EnumerateFiles("*.somnium").Select(f => (f, group.Item2)));
        using var dlg = new Form
        {
            Text = "Recuperar uma versão",
            ClientSize = new Size(782, 458),
            MinimumSize = new Size(620, 400),
            BackColor = Chrome.Body,
            ForeColor = Chrome.Light,
            Font = Face(13),
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false
        };
        var label = dlg.Add(Caption("A versão escolhida será aberta como cópia independente. O arquivo de origem fica preservado.", 752, 28), 14, 9);
        var list = dlg.Add(new ListView
        {
            BackColor = Chrome.Field,
            ForeColor = Chrome.Light,
            BorderStyle = BorderStyle.None,
            FullRowSelect = true,
            MultiSelect = false,
            View = View.Details,
            HideSelection = false,
            Size = new Size(754, 310)
        }, 14, 46);
        list.Columns.Add("Data", 145); list.Columns.Add("Versão", 125); list.Columns.Add("Projeto", 371); list.Columns.Add("Tamanho", 90);
        var info = dlg.Add(Caption("", 755, 25, Chrome.Text, 12), 14, 360);
        var open = dlg.Add(Btn("Abrir como cópia", 153, () => dlg.DialogResult = DialogResult.OK, true), 617, 405);
        var close = dlg.Add(Btn("Voltar", 98, () => dlg.DialogResult = DialogResult.Cancel), 510, 405);
        open.Anchor = close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        label.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top; info.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right | AnchorStyles.Left;
        foreach (var (file, kind) in options.OrderByDescending(o => o.file.LastWriteTimeUtc))
        {
            string title = Path.GetFileNameWithoutExtension(file.Name);
            if (kind == "Recuperação" && title.Length > 33) title = title[..^33];
            list.Items.Add(new ListViewItem(new[]{file.LastWriteTime.ToString("dd/MM/yyyy  HH:mm:ss"),kind,title,
                (file.Length/1048576.0).ToString("N2")+" MiB"})
            { Tag = file.FullName });
        }
        open.Enabled = false; dlg.CancelButton = close; dlg.AcceptButton = open;
        list.SelectedIndexChanged += (_, _) =>
        {
            open.Enabled = list.SelectedItems.Count > 0; info.Text = open.Enabled ? list.SelectedItems[0].Tag?.ToString() : "";
        };
        list.DoubleClick += (_, _) => { if (open.Enabled) dlg.DialogResult = DialogResult.OK; };
        if (list.Items.Count > 0) list.Items[0].Selected = true;
        else info.Text = "Ainda não há cópias. Ao salvar sobre um arquivo, a Somnium preserva a versão anterior.";
        if (dlg.ShowDialog(owner) != DialogResult.OK || list.SelectedItems.Count == 0) return null;
        return new(ProjectKind.Recovery, (string)list.SelectedItems[0].Tag!);
    }
    async Task RestoreSnapshot(JsonObject snapshot)
    {
        var marker = snapshot["_recovery"] as JsonObject;
        using var service = new NativeSession();
        var data = await service.ValidateAsync(snapshot);
        if (IsDisposed) return;
        data["id"] = Id();
        string name = data.S("name");
        data["name"] = name[..Math.Min(238, name.Length)] + " (recuperado)";
        LoadProject(data); revision++;
        if (marker != null && data.Item("scenes", marker.S("scene")) is JsonObject part)
            SelectScene(part.S("id"), part.Item("entities", marker.S("selected")).S("id"));
        Log("Cópia aberta. Use Salvar para escolher o novo arquivo.");
    }
}
