// SPDX-License-Identifier: MIT
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Somnium.Compiler;

public static partial class Builder
{
    sealed class Cursor(Document document, SemanticModel model, int position)
    {
        readonly SyntaxNode root = document.Tree.GetRoot();

        SyntaxToken Token(int offset)
        {
            var token = root.FindToken(Math.Clamp(offset, 0, root.FullSpan.End));
            if (token.IsKind(SyntaxKind.EndOfFileToken)) token = token.GetPreviousToken();
            return token;
        }

        bool IsText()
        {
            if (position == 0) return false;
            var trivia = root.FindTrivia(position - 1);
            if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia
                or SyntaxKind.DisabledTextTrivia) return true;
            var token = Token(position - 1);
            return token.Parent is LiteralExpressionSyntax or InterpolatedStringTextSyntax &&
                token.Span.Contains(position - 1) && !token.IsKind(SyntaxKind.NumericLiteralToken);
        }

        public object? Resolve(string kind)
        {
            if (IsText()) return null;
            return kind switch {
                "complete" => Complete(),
                "signature" => Signatures(),
                "hover" or "definition" => Inspect(kind),
                _ => null
            };
        }

        // Os nomes convertidos pelo importador ficam somente na árvore de
        // análise. O texto apresentado ao autor continua na notação de origem.
        string Display(ISymbol s)
        {
            var text = s.ToDisplayString(format);
            return document.Unity && Api(s) ? text.Replace("SomniumBehaviour", "MonoBehaviour") : text;
        }

        static bool InternalAlias(ISymbol s) => Api(s) && (s.Name.StartsWith("Unity", StringComparison.Ordinal) ||
            s.ContainingType?.Name == "Transform" && s.Name is "worldPosition" or "worldRotation" or
                "worldEulerAngles" or "worldForward" or "worldRight" or "worldUp" or "TranslateRelative" or
                "RotateRelative" or "TransformWorldDirection" or "InverseTransformWorldDirection");

        object Complete()
        {
            var token = Token(position - 1);
            if (token.IsKind(SyntaxKind.IdentifierToken) && token.SpanStart < position && position <= token.Span.End)
                token = token.GetPreviousToken();
            var member = token.IsKind(SyntaxKind.DotToken);
            IEnumerable<ISymbol> candidates;
            if (member)
            {
                var expression = token.Parent switch {
                    MemberAccessExpressionSyntax access => access.Expression,
                    MemberBindingExpressionSyntax binding => binding.Ancestors()
                        .OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault()?.Expression,
                    QualifiedNameSyntax qualified => qualified.Left,
                    _ => null
                };
                if (expression == null) return new { member, items = Array.Empty<object>() };
                var target = model.GetSymbolInfo(expression).Symbol;
                var owner = target as INamespaceOrTypeSymbol ?? model.GetTypeInfo(expression).Type;
                if (owner == null || owner is ITypeSymbol { TypeKind: TypeKind.Error })
                    return new { member, items = Array.Empty<object>() };
                var shared = target is INamespaceOrTypeSymbol;
                candidates = model.LookupSymbols(position, owner, includeReducedExtensionMethods: !shared)
                    .Where(s => s is INamespaceOrTypeSymbol ? shared : s.IsStatic == shared);
            }
            else
            {
                candidates = model.LookupSymbols(position)
                    .Where(s => s is not INamespaceSymbol || s.Name is "Somnium" or "System");
            }
            var items = candidates.Where(Visible)
                .Where(s => !document.Unity || !InternalAlias(s))
                .GroupBy(s => (s.Name, s.Kind)).Take(1200).Select(group => {
                    var s = group.First();
                    string name = document.Unity && Api(s) && s.Name == "SomniumBehaviour" ? "MonoBehaviour" : s.Name;
                    var method = s as IMethodSymbol;
                    return new {
                        name, kind = Kind(s), key = Key(s), text = Display(s), count = group.Count(),
                        generic = method?.Arity ?? 0, arguments = method?.Parameters.Length ?? 0,
                        local = s.Locations.Any(l => l.IsInSource)
                    };
                }).ToArray();
            var context = model.GetEnclosingSymbol(position);
            return new { member, items, inMethod = context is IMethodSymbol, inType = context is INamedTypeSymbol };
        }

        object? Inspect(string kind)
        {
            var token = Token(position);
            if (position > 0 && !token.IsKind(SyntaxKind.IdentifierToken) && token.SpanStart == position)
                token = Token(position - 1);
            if (token.Parent is not { } node || position < token.SpanStart || position > token.Span.End) return null;
            ISymbol? symbol = model.GetDeclaredSymbol(node);
            if (symbol == null && node is ExpressionSyntax expr)
            {
                var info = model.GetSymbolInfo(expr);
                symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault() ?? model.GetTypeInfo(expr).Type;
            }
            if (symbol is null or ITypeSymbol { TypeKind: TypeKind.Error }) return null;
            if (kind == "definition")
            {
                var location = symbol.OriginalDefinition.Locations.FirstOrDefault(l => l.IsInSource);
                if (location?.SourceTree is { } tree)
                    return new { file = tree.FilePath, range = documents[tree.FilePath].Lines(location.SourceSpan) };
                if (Api(symbol)) return new { key = Key(symbol), name = Title(symbol) };
                return null;
            }
            var span = document.Span(token.Span);
            var source = document.Original.GetText().ToString(TextSpan.FromBounds(span[0], span[1]));
            var label = Display(symbol);
            if (document.Unity && Api(symbol) && source.Length != 0 && source != symbol.Name &&
                symbol is IMethodSymbol or IPropertySymbol)
                label = label.Replace("." + symbol.Name, "." + source);
            return new { key = Key(symbol), text = label, range = span };
        }

        object? Signatures()
        {
            var token = Token(position - 1);
            var args = token.Parent?.AncestorsAndSelf().OfType<ArgumentListSyntax>().FirstOrDefault(list =>
                list.OpenParenToken.Span.End <= position &&
                (list.CloseParenToken.IsMissing || list.CloseParenToken.SpanStart >= position));
            if (args?.Parent is not ExpressionSyntax expression) return null;
            int current = args.Arguments.GetSeparators().Count(s => s.Span.End <= position);
            var info = model.GetSymbolInfo(expression);
            var group = expression switch {
                InvocationExpressionSyntax call => model.GetMemberGroup(call.Expression).OfType<IMethodSymbol>(),
                BaseObjectCreationExpressionSyntax creation =>
                    (model.GetTypeInfo(creation).Type as INamedTypeSymbol)?.InstanceConstructors
                        .Where(c => model.IsAccessible(position, c)) ?? [],
                _ => []
            };
            var methods = group.Concat(info.CandidateSymbols.OfType<IMethodSymbol>()).ToList();
            if (info.Symbol is IMethodSymbol found) methods.Insert(0, found);
            var list = methods.Where(m => model.IsAccessible(position, m)).DistinctBy(Display)
                .OrderByDescending(m => SymbolEqualityComparer.Default.Equals(m, info.Symbol))
                .ThenByDescending(m => m.Parameters.Length > current || m.Parameters.LastOrDefault()?.IsParams == true)
                .ThenBy(m => m.Parameters.Length).Take(48).Select(m => {
                    var named = args.Arguments.ElementAtOrDefault(current)?.NameColon?.Name.Identifier.ValueText;
                    var p = named == null ? null : m.Parameters.FirstOrDefault(p => p.Name == named);
                    return new {
                        text = Display(m), key = Key(m),
                        index = p?.Ordinal ?? Math.Clamp(current, 0, Math.Max(0, m.Parameters.Length - 1)),
                        parameters = m.Parameters.Select(p => p.ToDisplayString(format)).ToArray()
                    };
                }).ToArray();
            return list.Length == 0 ? null : list;
        }
    }
}
