using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Finds the places in C# sources that decide something by comparing the game version, so that a ratchet can keep them from growing beside the specs of the engines.
/// </summary>
/// <remarks>
/// <para>
/// The sources are read as syntax. A place is a comparison or an <c>is</c> test that names an engine (<c>TRVersion.Game.TR4</c>), takes <c>Native()</c> or asks for the spec of an engine by name;
/// a <c>case</c> or an arm of a <c>switch</c> that names an engine; a call of <c>Equals</c>, <c>CompareTo</c>, <c>Contains</c>, <c>ContainsKey</c> or <c>IndexOf</c> on or with an engine
/// or a list of engines; an entry of a table whose key is an engine; and a use of <c>IsNG</c>, <c>IsTRX</c>, <c>IsTombEngine</c> or <c>UsesMainSfx</c> on something. An engine that is only
/// named, such as the default of a setting or the argument of another call, is no comparison, and neither is a test whether two versions are the same.
/// </para>
/// <para>
/// Not found are an engine behind a constant, a variable or a field, an engine without the name of its enumeration (<c>using static</c>, an alias with another name), a version that is cast to a
/// number, and what a binding in XAML asks of a view model.
/// </para>
/// </remarks>
internal static class EngineComparisonScan
{
    private static readonly HashSet<string> s_engines = [.. Enum.GetNames<TRVersion.Game>()];
    private static readonly HashSet<string> s_groups = [nameof(TRVersion.IsNG), nameof(TRVersion.IsTRX), nameof(Level.IsTombEngine), nameof(TRVersion.UsesMainSfx)];
    private static readonly HashSet<string> s_native = [nameof(TRVersion.Native)];
    private static readonly HashSet<string> s_comparingMethods =
        [nameof(Equals), nameof(IComparable.CompareTo), nameof(Enumerable.Contains), nameof(Dictionary<int, int>.ContainsKey), nameof(Array.IndexOf)];

    private static readonly HashSet<string> s_specGetters = [nameof(EngineSpec.Of), nameof(EngineSpec.OfOrUnknown)];
    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    /// <summary>Finds the comparisons of a source.</summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>The line of each place, from 1, in the order of the source; a line with two places is there twice.</returns>
    public static IReadOnlyList<int> FindLines(string source)
    {
        var places = new HashSet<SyntaxNode>();

        foreach (SyntaxNode node in CSharpSyntaxTree.ParseText(source, s_debugBuild).GetRoot().DescendantNodes())
        {
            SyntaxNode? place = node switch
            {
                MemberAccessExpressionSyntax access when s_groups.Contains(access.Name.Identifier.ValueText) => access,
                MemberBindingExpressionSyntax binding when s_groups.Contains(binding.Name.Identifier.ValueText) => binding,
                MemberAccessExpressionSyntax access when NamesAnEngine(access) => ComparisonAround(access),
                InvocationExpressionSyntax call when CallsNative(call) => ComparisonAround(call),
                BinaryExpressionSyntax test when IsTestForAnEngine(test) => test,
                SubpatternSyntax { NameColon.Name.Identifier.ValueText: { } member } subpattern when s_groups.Contains(member) => subpattern,
                _ => null
            };

            if (place is not null)
                places.Add(place);
        }

        return [.. places.Select(static place => place.GetLocation().GetLineSpan().StartLinePosition.Line + 1).Order()];
    }

    /// <summary>
    /// Finds the comparisons of every product project of the working tree: the sources below the folder of its project file, without build output. The projects of <c>Tests/</c> and
    /// <c>Tools/</c> are no product.
    /// </summary>
    /// <param name="isExempt">Tells whether a file is left out, by its path relative to the repository root with forward slashes.</param>
    /// <returns>The places of each project that has any, as <c>file:line</c>, by the name of the project.</returns>
    public static SortedDictionary<string, List<string>> FindByProject(Func<string, bool> isExempt)
    {
        string root = RepositoryLocator.FindRoot();
        var places = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        List<(string Folder, string Name)> projects = [.. ProductFiles(root, "*.csproj").Select(static file => (FolderOf(file), Path.GetFileNameWithoutExtension(file)))];

        foreach (string file in ProductFiles(root, "*.cs").Where(file => !isExempt(file)))
        {
            IReadOnlyList<int> lines = FindLines(File.ReadAllText(Path.Combine(root, file)));

            if (lines.Count == 0)
                continue;

            // The project with the longest folder owns the file, for the projects that lie in the folder of another one.
            string project = projects.Where(project => file.StartsWith(project.Folder, StringComparison.Ordinal)).MaxBy(static project => project.Folder.Length).Name ?? file;

            if (!places.TryGetValue(project, out List<string>? found))
                places.Add(project, found = []);

            found.AddRange(lines.Select(line => $"{file}:{line}"));
        }

        return places;
    }

    private static IEnumerable<string> ProductFiles(string root, string pattern)
    {
        string[] skipped = ["Tests", "Tools"];

        return Directory.EnumerateDirectories(root)
            .Where(folder => !skipped.Contains(Path.GetFileName(folder), StringComparer.Ordinal) && !Path.GetFileName(folder).StartsWith('.'))
            .SelectMany(folder => Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(static file => !file.Contains("/bin/", StringComparison.Ordinal) && !file.Contains("/obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
    }

    private static string FolderOf(string file)
        => file[..(file.LastIndexOf('/') + 1)];

    private static bool NamesAnEngine(MemberAccessExpressionSyntax access)
    {
        string? type = access.Expression switch
        {
            MemberAccessExpressionSyntax qualified => qualified.Name.Identifier.ValueText,
            IdentifierNameSyntax name => name.Identifier.ValueText,
            _ => null
        };

        return type == nameof(TRVersion.Game) && s_engines.Contains(access.Name.Identifier.ValueText);
    }

    // Without a pattern word, "version is TRVersion.Game.TR4" is read as a test for a type, so the engine is a qualified name there and not a member access.
    private static bool IsTestForAnEngine(BinaryExpressionSyntax test)
        => test.IsKind(SyntaxKind.IsExpression) && (NamesAnEngineAsAType(test.Right) || test.Left is InvocationExpressionSyntax call && CallsNative(call));

    private static bool NamesAnEngineAsAType(ExpressionSyntax type)
        => type is QualifiedNameSyntax { Right.Identifier.ValueText: { } engine } name && s_engines.Contains(engine)
            && (name.Left is QualifiedNameSyntax qualified ? qualified.Right : name.Left as SimpleNameSyntax)?.Identifier.ValueText == nameof(TRVersion.Game);

    private static bool CallsNative(InvocationExpressionSyntax call)
        => IsMethod(call, s_native);

    // The comparison that an expression is a side of, the label or arm whose pattern it is part of, or the table entry whose key it is; null when the expression is used for something else.
    private static SyntaxNode? ComparisonAround(SyntaxNode node)
    {
        for (SyntaxNode? parent = node.Parent; parent is not null; node = parent, parent = parent.Parent)
        {
            switch (parent)
            {
                case BinaryExpressionSyntax binary:
                    return IsComparison(binary) ? binary : null;

                case IsPatternExpressionSyntax or CaseSwitchLabelSyntax or CasePatternSwitchLabelSyntax:
                    return parent;

                case SwitchExpressionArmSyntax arm:
                    return arm.Pattern == node ? arm : null;

                case InvocationExpressionSyntax call when IsMethod(call, s_comparingMethods):
                    return call;

                case InvocationExpressionSyntax call when GetsASpec(call):
                    continue;

                // The key of a table entry: [engine] = value, or { engine, value }.
                case ImplicitElementAccessSyntax or InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ComplexElementInitializerExpression } when IsKey(node, parent):
                    return parent;

                // The receiver of a method, but not what is read of an engine for another use.
                case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax call } access when access.Expression == node && IsMethod(call, s_comparingMethods):
                    continue;

                case PatternSyntax or SubpatternSyntax or PropertyPatternClauseSyntax or PositionalPatternClauseSyntax:
                case ParenthesizedExpressionSyntax or CastExpressionSyntax or ConditionalAccessExpressionSyntax:
                case ArgumentSyntax or BaseArgumentListSyntax:
                case InitializerExpressionSyntax { RawKind: (int)SyntaxKind.ArrayInitializerExpression or (int)SyntaxKind.CollectionInitializerExpression }:
                case BaseObjectCreationExpressionSyntax or ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax:
                case ExpressionElementSyntax or CollectionExpressionSyntax:
                    continue;

                default:
                    return null;
            }
        }

        return null;
    }

    private static bool IsMethod(InvocationExpressionSyntax call, HashSet<string> names)
        => call.Expression switch
        {
            MemberAccessExpressionSyntax access => names.Contains(access.Name.Identifier.ValueText),
            MemberBindingExpressionSyntax binding => names.Contains(binding.Name.Identifier.ValueText),
            SimpleNameSyntax name => names.Contains(name.Identifier.ValueText),
            _ => false
        };

    private static bool GetsASpec(InvocationExpressionSyntax call)
        => call.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: nameof(EngineSpec) } } && IsMethod(call, s_specGetters);

    private static bool IsKey(SyntaxNode node, SyntaxNode parent)
        => parent is not InitializerExpressionSyntax entry || entry.Expressions[0] == node;

    private static bool IsComparison(BinaryExpressionSyntax binary)
        => binary.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression or SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression
            or SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression;
}
