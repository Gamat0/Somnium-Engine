// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    const string ClickClass = "EventoDeClique";

    // Um emissor comum e editável. O arquivo é criado somente quando o
    // autor escolhe a ação, e pode ser reutilizado por outros botões.
    static string ClickSource(string name) =>
        "using Somnium;\nusing Somnium.Events;\n\npublic class " + name + " : SomniumBehaviour\n" +
        "{\n    public UnityEvent aoClicar = new();\n\n    void OnClick() => aoClicar.Invoke();\n}\n";

    static bool StandardClickSource(JsonObject? file)
    {
        string name = file.S("name");
        if (!name.StartsWith(ClickClass, StringComparison.Ordinal) || !name.EndsWith(".cs", StringComparison.Ordinal)) return false;
        string stem = name[..^3];
        return stem.AsSpan(ClickClass.Length).IndexOfAnyExceptInRange('0', '9') < 0 &&
            file.S("code").ReplaceLineEndings("\n").Trim() == ClickSource(stem).Trim();
    }

    bool HasClickEvent(JsonObject obj) => obj.Objects("components").Any(c =>
        StandardClickSource(project.Item("scripts", c.S("script"))) ||
        (scriptTypes.TryGetValue(c.S("script"), out var spec) &&
        spec.Objects("events").Any(field => field.S("name") == "aoClicar" && field.A("parameters").Count == 0)));

    void AddClickEvent(JsonObject[] buttons)
    {
        if (!CanEdit || buttons.Any(o => o.Root != project || o["ui"].S("type") != "button")) return;
        var pending = buttons.Where(o => !HasClickEvent(o)).ToArray();
        if (pending.Length == 0) return;
        if (pending.Any(o => o.A("components").Count >= 64))
        {
            Log("Um dos botões já tem 64 componentes C#.", true);
            return;
        }
        var file = project.Objects("scripts").FirstOrDefault(StandardClickSource);
        if (file == null)
        {
            string name = new ComponentTemplateNames(project).Suggest(ClickClass);
            var source = new ScriptSource(Id(), name + ".cs", ClickSource(name));
            try { ScriptWorkspace.Validate(ScriptSnapshot().Append(source)); }
            catch (InvalidDataException e) { Log(e.Message, true); return; }
            file = source.ToJson();
        }
        Change(() =>
        {
            if (file.Parent == null) project.A("scripts").Add(file);
            foreach (var obj in pending)
            {
                Attach(obj, file);
                expanded.Add("component-" + obj.A("components").Last().S("id"));
            }
        });
        expanded.Remove("ui");
        inspectorFilter.Clear();
        details.Offset = 0;
        Inspect();
        Log(file.S("name") + "   ·   Configure Ao Clicar no Inspetor. Ctrl + Z desfaz a operação.");
    }
}
