// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // O prefixo seleciona uma origem. Termos entre aspas permanecem inteiros.
    static readonly Regex SearchTokens = new(@"(?:[^\s""]|""[^""]*""?)+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    static (SearchGroup? Group, string Term) SearchPrefix(string query)
    {
        string text = query.TrimStart();
        if (text.StartsWith('>')) return (SearchGroup.Commands, text[1..].TrimStart());
        if (text.Length >= 2 && text[1] == ':')
        {
            SearchGroup? group = char.ToLowerInvariant(text[0]) switch
            {
                'h' => SearchGroup.Hierarchy, 'p' => SearchGroup.Project,
                'c' => SearchGroup.Components, _ => null
            };
            if (group != null) return (group, text[2..].TrimStart());
        }
        return (null, text);
    }
    static int SearchScore(SearchEntry item, string[] words)
    {
        const CompareOptions cmp = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        int score = 0;
        foreach (string term in words)
        {
            int i = matcher.IndexOf(item.Name, term, cmp);
            if (i == 0) score += matcher.Compare(item.Name, term, cmp) == 0 ? 0 : 1;
            else if (i > 0) score += char.IsLetterOrDigit(item.Name[i - 1]) ? 5 : 3;
            else if (matcher.IndexOf(item.Type, term, cmp) >= 0 || matcher.IndexOf(item.Keywords, term, cmp) >= 0) score += 8;
            else if (matcher.IndexOf(item.Path, term, cmp) >= 0 || matcher.Compare(item.Shortcut, term, cmp) == 0) score += 10;
            else return -1;
        }
        return score;
    }
    List<SearchEntry> QuerySearch(List<SearchEntry> catalog, string query, SearchGroup scope, int[] counts)
    {
        Array.Clear(counts);
        var (group, term) = SearchPrefix(query);
        if (group != null) scope = group.Value;
        var types = new List<string>();
        var words = new List<string>();
        var filters = new List<string>();
        bool treeOnly = false;
        foreach (Match match in SearchTokens.Matches(term))
        {
            var token = match.Value.Replace("\"", "").Replace("UnityEngine.", "", StringComparison.OrdinalIgnoreCase);
            int colon = token.IndexOf(':');
            if (colon > 0 && KeyPattern.IsMatch(token))
            {
                string type = token[..colon].ToLowerInvariant(), value = token[(colon + 1)..];
                if (value == "") continue;
                if (type is "t" or "tipo" or "type") types.Add(value);
                else { filters.Add(token); treeOnly = true; }
            }
            else if (token != "") words.Add(token);
        }

        string[] terms = words.ToArray();
        var byType = types.Select(t => HierarchyFilter("t:" + t)).ToArray();
        var fileTypes = types.Select(t => browserAliases.GetValueOrDefault(BrowserWord(t))).ToHashSet();
        var byState = HierarchyFilter(string.Join(' ', filters));
        var hits = new List<(SearchEntry Item, int Score, int Recent)>();
        foreach (var item in catalog)
        {
            if (treeOnly && (item.Entity == null || !byState(item.Entity))) continue;
            if (byType.Length != 0 && !(item.File != null && fileTypes.Contains(item.File.Kind)
                || item.Entity != null && byType.Any(test => test(item.Entity)))) continue;
            int score = SearchScore(item, terms);
            if (score < 0) continue;
            counts[0]++;
            counts[(int)item.Group]++;
            int recent = recentSearch.IndexOf(item.Id);
            if (recent >= 0) counts[(int)SearchGroup.Recent]++;
            if (scope == SearchGroup.All || item.Group == scope || scope == SearchGroup.Recent && recent >= 0)
                hits.Add((item, score, recent < 0 ? int.MaxValue : recent));
        }
        // Sem consulta, preserve a ordem do projeto. Por relevância, um nome
        // exato precede prefixos, palavras, nomes de API e caminhos parciais.
        var ordered = scope == SearchGroup.Recent || terms.Length == 0
            ? hits.OrderBy(t => t.Recent)
            : hits.OrderBy(t => t.Score).ThenBy(t => t.Recent).ThenBy(t => t.Item.Name, browserComparer);
        return ordered.Select(t => t.Item).ToList();
    }
}
