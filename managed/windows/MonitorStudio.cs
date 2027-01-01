// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed record MonitorSource(JsonObject File, int Line, int Column)
{
    public static MonitorSource? FromDiagnostic(JsonObject project, string message)
    {
        var hit = Regex.Match(message, @"(?<![\p{L}\p{N}_])([\p{L}_][\p{L}\p{N}_]{0,79}\.cs)\((\d{1,7}),(\d{1,7})\)");
        var file = hit.Success ? project.Objects("scripts").FirstOrDefault(f => f.S("name") == hit.Groups[1].Value) : null;
        return file == null ? null : new(file, int.Parse(hit.Groups[2].Value), int.Parse(hit.Groups[3].Value));
    }

    public static MonitorSource? For(JsonObject project, LiveScript? script, LiveValue? member = null)
    {
        if (script == null || project.Item("scripts", script.Source) is not { } file) return null;
        if (member == null) return new(file, 1, 1);
        string source = file.S("code").Replace("\r\n", "\n");
        var found = Regex.Match(source, @"\b" + Regex.Escape(member.Name) + @"\b(?=\s*[,;=])");
        if (!found.Success) return new(file, 1, 1);
        int line = 1, column = 1;
        for (int i = 0; i < found.Index; ++i)
        {
            if (source[i] == '\n') { line++; column = 1; }
            else column++;
        }
        return new(file, line, column);
    }
}

internal sealed partial class Studio
{
    void OpenScriptMonitor()
    {
        if (player || covers || busy) return;
        var preview = game;
        bool resume = preview != null && !paused && preview.State.S("status") == "playing";
        MonitorCopy? copy = null;
        MonitorSource? source = null;
        if (preview != null) Pause(true);
        try
        {
            busy = true;
            using var panel = new ScriptMonitorDialog(project, scene.S("id"), selected, PreviewLocale, preview, resume);
            if (preview != null)
                panel.PreviewChanged += () => { if (ReferenceEquals(preview, game) && !IsDisposed) DrawFrame(); };
            panel.ShowDialog(this);
            resume = panel.ResumePreview;
            copy = panel.Copy;
            source = panel.Source;
        }
        catch (Exception ex) { Log(ex.Message, true); }
        finally
        {
            busy = false;
            if (preview != null && ReferenceEquals(preview, game) && !IsDisposed && copy == null && source == null)
                Pause(!resume);
        }
        if (IsDisposed || copy == null && source == null) return;
        if (preview != null && ReferenceEquals(preview, game)) Stop();
        if (game != null) return;
        if (copy != null)
        {
            Change(() => copy.Apply(project));
            if (scene.S("id") != copy.Scene || selected != copy.Owner) SelectScene(copy.Scene, copy.Owner);
            Log($"Monitor C#   ·   {copy.Count} campo(s) copiado(s) para a cena. Ctrl+Z desfaz a operação.");
        }
        if (source != null) ShowScriptEditor(source.File, false, source.Line, source.Column);
    }
}
