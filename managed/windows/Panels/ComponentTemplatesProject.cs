// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

// A galeria prepara o código. O editor selecionado cuida da criação e do vínculo.
internal sealed partial class Studio
{
    void OpenComponentTemplates()
    {
        if (busy || player || covers || game != null) return;
        if (project.A("scripts").Count >= 512) { Log("O projeto já possui 512 arquivos C#.", true); return; }
        if (ActiveEntity?.A("components").Count >= 64)
        {
            Log("O objeto já possui 64 componentes C#. Desmarque-o para criar apenas o arquivo.", true);
            return;
        }
        try
        {
            using var gallery = new ComponentTemplatesDialog(project, ActiveEntity);
            if (gallery.ShowDialog(this) == DialogResult.OK && gallery.Chosen != null)
                ShowScriptEditor(gallery.Chosen.ToJson(), true, 1, 1);
        }
        catch (Exception ex) { Log(ex.Message, true); }
    }
}

internal sealed class ComponentTemplateNames
{
    static readonly Regex Declarations = new(
        @"\b(?:class|struct|enum|interface|namespace|record)\s+(?:(?:class|struct)\s+)?@?([\p{L}_][\p{L}\p{Nd}_]*)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    static readonly Regex Members = new(@"^(?:(?:private|public|protected) +)?(?:readonly +)?[\w.]+(?:<[\w., ]+>)? +(\w+)\b",
        RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    static readonly HashSet<string> Reserved = new((
        "abstract as base bool break byte case catch char checked class const continue decimal default delegate do " +
        "double else enum event explicit extern false finally fixed float for foreach goto if implicit in int " +
        "interface internal is lock long namespace new null object operator out override params private protected " +
        "public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw " +
        "true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while __arglist __makeref " +
        "__reftype __refvalue Somnium SomniumBehaviour Component GameObject Transform Game Input KeyCode Time Debug " +
        "Mathf Quaternion Vector2 Vector3 Color AudioSource Light UIElement Collider Rigidbody Camera Animator Renderer " +
        "Tooltip TooltipAttribute Range RangeAttribute Header HeaderAttribute HideInInspector SerializeField " +
        "Bounds BoundsInt Pose SendMessageOptions Events Pool Collision Color32 Coroutine Matrix4x4 Physics Physics2D Plane Ray Ray2D RaycastHit RaycastHit2D " +
        "Vector2Int Vector3Int Vector4 WaitForSeconds WaitForFixedUpdate WaitUntil WaitWhile WaitForEndOfFrame " +
        "AnimationCurve Gradient GradientAlphaKey GradientColorKey GradientMode Keyframe Rect RectInt Space WeightedMode WrapMode " +
        "var dynamic record required file scoped nint nuint notnull unmanaged System enabled gameObject transform " +
        "Destroy Instantiate TryGetComponent GetComponent").Split(' '), StringComparer.Ordinal);

    readonly HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
    readonly ScriptSource[] current;

    public ComponentTemplateNames(JsonObject project)
    {
        current = project.Objects("scripts").Select(ScriptSource.Read).ToArray();
        foreach (var file in current)
        {
            used.Add(Path.GetFileNameWithoutExtension(file.Name).Normalize());
            // A classe também pode ser declarada em um arquivo com nome diferente.
            // Ignorar comentários e literais evita bloquear nomes de exemplos.
            var plain = file.Code.ToCharArray();
            CSharpColors.Colorize(file.Code, 0, file.Code.Length, (start, length, color) =>
            {
                if (color == CSharpColors.Comments || color == CSharpColors.Strings) Array.Fill(plain, ' ', start, length);
            });
            foreach (Match match in Declarations.Matches(new string(plain))) used.Add(match.Groups[1].Value.Normalize());
        }
    }

    public string Suggest(ComponentTemplate model) => Suggest(model.Class);

    public string Suggest(string stem)
    {
        string name = stem;
        for (int n = 2; used.Contains(name); n++) name = stem + n;
        return name;
    }

    public string Validate(ComponentTemplate model, string text)
    {
        if (current.Length >= 512) throw new InvalidDataException("O projeto já possui 512 scripts.");
        string value = text.Trim();
        if (value.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) value = value[..^3];
        if (value.Length == 0) throw new InvalidDataException("Escolha um nome para a classe.");
        string name;
        try { name = ScriptWorkspace.FileName(value + ".cs")[..^3]; }
        catch (ArgumentException) { throw new InvalidDataException("O nome contém um caractere inválido."); }
        if (!Regex.IsMatch(name, @"\A[\p{L}_][\p{L}\p{Nd}_]*\z") || Reserved.Contains(name))
            throw new InvalidDataException("Escolha um nome válido que não seja reservado pelo C# ou pela API.");
        if (used.Contains(name)) throw new InvalidDataException("Já existe um arquivo ou tipo com esse nome.");
        if (model.Fields.Any(f => f.Name == name) || Members.Matches(model.Body).Any(m => m.Groups[1].Value == name))
            throw new InvalidDataException("O nome coincide com um campo ou método do modelo.");
        return name;
    }

    public ScriptSource Create(ComponentTemplate model, string text)
    {
        string name = Validate(model, text);
        var source = new ScriptSource(Id(), name + ".cs", model.Code(name));
        ScriptWorkspace.Validate(current.Append(source));
        return source;
    }
}
