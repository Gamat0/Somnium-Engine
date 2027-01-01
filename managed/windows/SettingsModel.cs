// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// A janela trabalha numa cópia integral. Validar ou cancelar nunca altera o
// projeto aberto. A troca só acontece depois de o processo de simulação aceitar.
internal sealed partial class SettingsModel
{
    public sealed record ActionBinding(string Key, string Label, string Default);
    public static readonly ActionBinding[] Actions =
    [
        new("left", "Esquerda", "KeyA,ArrowLeft"), new("right", "Direita", "KeyD,ArrowRight"),
        new("up", "Cima", "KeyW,ArrowUp"), new("down", "Baixo", "KeyS,ArrowDown"),
        new("jump", "Pular", "Space"), new("use", "Interagir", "KeyE,Enter"), new("fire", "Disparar", "Mouse0,KeyF")
    ];
    public static readonly string[] Reserved = ["Escape", "F5", "F7", "F8", "F9", "F11", "KeyP"];

    public JsonObject Draft { get; }
    public JsonObject Scene { get; private set; }
    public JsonObject Inputs => Draft["input"]!.AsObject();
    public JsonObject Table => Draft["translations"]!.AsObject();
    public JsonArray Languages => Table.A("locales");
    public JsonArray Rows => Table.A("rows");
    readonly JsonObject original;
    public bool Changed => !JsonNode.DeepEquals(original, Draft);

    public SettingsModel(JsonObject source, string sceneId)
    {
        original = source;
        Draft = source.DeepClone().AsObject();
        Scene = Draft.Item("scenes", sceneId) ?? Draft.Objects("scenes").First();
    }

    public void SelectScene(string sceneId) => Scene = Draft.Item("scenes", sceneId) ??
        throw new InvalidDataException("A cena selecionada não existe.");

    static IEnumerable<string> KeysOf(string raw) =>
        raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct();

    public static string AddBinding(string raw, string code)
    {
        var keys = KeysOf(raw).Append(code.Trim()).Where(s => s != "").Distinct();
        string result = string.Join(',', keys);
        if (result.Length > 256) throw new InvalidDataException("A ação aceita até 256 caracteres.");
        return result;
    }

    public string InputWarning()
    {
        Dictionary<string, string> assigned = [];
        var entries = Actions.Select(a => (a.Label, Keys: KeysOf(Inputs.S(a.Key)).Append("pad:" + a.Key).Distinct()))
            .Concat(Draft.Objects("inputActions").Select(a => (Label: a.S("name"), Keys: KeysOf(a.S("bindings")))));
        foreach (var action in entries)
            foreach (var code in action.Keys)
            {
                if (Reserved.Contains(code)) return code + " também controla o editor ou o menu do jogo.";
                if (assigned.TryGetValue(code, out var other))
                    return code + " aciona " + other + " e " + action.Label + " ao mesmo tempo.";
                assigned[code] = action.Label;
            }
        foreach (var item in Draft.Objects("inputActions"))
            if (item.S("bindings").Length == 0) return "A ação " + item.S("name") + " ainda não tem nenhum comando.";
        return "";
    }

    public static string LanguageCode(string value)
    {
        string language = value.Trim();
        if (language.Length is < 2 or > 64 ||
            !Regex.IsMatch(language, @"\A[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*\z"))
            throw new InvalidDataException("Use um código de idioma como pt-BR, en ou es-ES.");
        try { language = CultureInfo.GetCultureInfo(language).Name; }
        catch (CultureNotFoundException) { /* A validação final usa os idiomas da simulação. */ }
        return language;
    }

    public int AddLanguage(string value)
    {
        if (Languages.Count >= 32) throw new InvalidDataException("A tabela aceita até 32 idiomas.");
        string language = LanguageCode(value);
        if (Languages.Any(node => string.Equals(node!.ToString(), language, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Esse idioma já existe na tabela.");
        Languages.Add(language);
        foreach (var row in Rows) row.A("values").Add("");
        return Languages.Count - 1;
    }

    public void SetFallback(int index)
    {
        if ((uint)index >= Languages.Count) throw new InvalidDataException("Selecione um idioma.");
        if (index == 0) return;
        static void MoveFirst(JsonArray list, int column)
        {
            var value = list[column];
            list.RemoveAt(column);
            list.Insert(0, value);
        }
        MoveFirst(Languages, index);
        foreach (var row in Rows) MoveFirst(row.A("values"), index);
    }

    public void RemoveLanguage(int index)
    {
        if (Languages.Count <= 1) throw new InvalidDataException("Mantenha ao menos um idioma.");
        if ((uint)index >= Languages.Count) throw new InvalidDataException("Selecione um idioma.");
        Languages.RemoveAt(index);
        foreach (var row in Rows) row.A("values").RemoveAt(index);
    }

    public JsonObject AddKey()
    {
        if (Rows.Count >= 4096) throw new InvalidDataException("A tabela aceita até 4096 chaves.");
        var keys = Rows.Select(r => r.S("key")).ToHashSet();
        int next = 1;
        while (keys.Contains("texto_" + next)) next++;
        var values = new JsonArray();
        for (int i = 0; i < Languages.Count; i++) values.Add("");
        var row = new JsonObject { ["key"] = "texto_" + next, ["values"] = values };
        Rows.Add(row);
        return row;
    }

    public void SetCell(int index, int column, string text)
    {
        var row = Rows[index]!.AsObject();
        if (column == 0) row["key"] = text.Trim().TrimStart('@');
        else row.A("values")[column - 1] = text;
    }

    public string Cell(int index, int column) =>
        column == 0 ? Rows[index].S("key") : Rows[index].A("values")[column - 1]!.ToString();

    public (int Row, string Error)? TranslationError()
    {
        HashSet<string> names = [];
        for (int i = 0; i < Rows.Count; i++)
        {
            string key = Rows[i].S("key");
            if (!Regex.IsMatch(key, @"\A[0-9A-Za-z_-]{1,80}\z"))
                return (i, "A chave precisa de 1 a 80 letras sem acentos, números, hífens ou sublinhados.");
            if (!names.Add(key)) return (i, "Chave repetida na tabela de idiomas. Confira @" + key + ".");
            if (Rows[i].A("values").Any(v => v!.ToString().Length > 2048))
                return (i, "Cada tradução aceita até 2.048 caracteres.");
        }
        return null;
    }

    public async Task<JsonObject> Validate(NativeSession session)
    {
        string title = Draft.S("name").Trim();
        if (title.Length == 0) throw new InvalidDataException("Dê um nome ao projeto.");
        Draft["name"] = title;
        if (InputError() is { } invalid) throw new InvalidDataException(invalid.Error);
        if (AxisError() is { } axisIssue) throw new InvalidDataException(axisIssue.Error);
        if (TranslationError() is { } problem) throw new InvalidDataException(problem.Error);
        return await session.ValidateAsync(Draft);
    }
}
