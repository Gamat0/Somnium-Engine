// SPDX-License-Identifier: MIT
using System.Text;

namespace Somnium.Windows;

// Subconjunto de YAML 1.2, seção 8.1. O bloco é consumido antes dos leitores
// de componentes. Até um cabeçalho de objeto, se recuado, é conteúdo literal.
internal sealed class UnityBlockScalar
{
    readonly StringBuilder text = new();
    readonly int parent;
    readonly bool fold;
    readonly char chomp;
    int indentation, leadingSpaces, breaks;
    bool invalid, hasText, previousIndented;
    // Uma unidade a mais deixa o importador diagnosticar excesso sem armazenar
    // o restante do bloco ou entregar um valor truncado ao componente.
    int Remaining => UnityBlock.MaxScriptText + 1 - text.Length;

    internal UnityBlockScalar(string header, int parentIndentation)
    {
        parent = parentIndentation;
        fold = header[0] == '>';
        for (int i = 1; i < header.Length; i++)
        {
            char c = header[i];
            if (c is ' ' or '\t')
            {
                var comment = header.AsSpan(i).TrimStart();
                invalid = !comment.IsEmpty && comment[0] != '#';
                break;
            }
            if (c is '+' or '-' && chomp == 0) chomp = c;
            else if (c is >= '1' and <= '9' && indentation == 0) indentation = parent + (c - '0');
            else { invalid = true; break; }
        }
    }

    // false devolve a linha inteira ao leitor do documento, sem consumir a próxima chave.
    internal bool Consume(string line, bool hasLineBreak)
    {
        int spaces = line.Length - line.AsSpan().TrimStart(' ').Length;
        bool blank = spaces == line.Length;
        if (!blank && spaces <= parent)
        {
            // Tabulação pode fazer parte do texto após o recuo, mas não substitui
            // espaços de recuo. Uma linha dessas não deve virar chave do documento.
            if (line[spaces] != '\t') return false;
            invalid = true;
            return true;
        }
        if (invalid) return true;
        if (blank && (indentation == 0 || spaces <= indentation))
        {
            if (indentation == 0) leadingSpaces = Math.Max(leadingSpaces, spaces);
            if (hasLineBreak) breaks++;
            return true;
        }
        if (indentation == 0) indentation = spaces;
        if (spaces < indentation && line[spaces] == '#') return false;
        if (spaces < indentation || leadingSpaces > indentation)
        {
            invalid = true;
            return true;
        }
        var content = line.AsSpan(indentation);
        bool indented = content[0] is ' ' or '\t';
        if (fold && hasText && !previousIndented && !indented)
        {
            if (breaks == 1 && Remaining > 0) text.Append(' ');
            if (breaks > 0) breaks--;
        }
        text.Append('\n', Math.Min(Remaining, breaks));
        text.Append(content[..Math.Min(Remaining, content.Length)]);
        previousIndented = indented;
        hasText = true;
        breaks = hasLineBreak ? 1 : 0;
        return true;
    }

    internal string AsQuotedScalar()
    {
        // A indicação crua é rejeitada por ScriptString e aparece na prévia.
        if (invalid) return "|";
        int tail = chomp switch { '+' => breaks, '-' => 0, _ => hasText && breaks > 0 ? 1 : 0 };
        text.Append('\n', Math.Min(Remaining, tail));
        // A mesma representação aceita em substituições de Prefab. Escapes e
        // aspas que faziam parte do texto não passam por outra interpretação YAML.
        return JsonSerializer.Serialize(text.ToString());
    }
}
