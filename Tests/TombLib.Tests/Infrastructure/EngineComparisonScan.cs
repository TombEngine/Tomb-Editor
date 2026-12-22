using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.IO;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Counts the places in C# sources that decide something by comparing the game version, so that a ratchet can keep them from growing while the rules move into the specs of the engines.
/// </summary>
/// <remarks>
/// The sources are read as syntax. A place is a comparison or an <c>is</c> test that names an engine (<c>TRVersion.Game.TR4</c>) or takes <c>Native()</c>, a <c>case</c> or an arm of a
/// <c>switch</c> that names an engine, and a use of <c>IsNG</c>, <c>IsTRX</c> or <c>IsTombEngine</c> on something. An engine that is only named, such as the default of a setting or the
/// argument of a call, is no comparison, and neither is a test whether two versions are the same.
/// </remarks>
internal static class EngineComparisonScan
{
    private static readonly HashSet<string> s_engines = [.. Enum.GetNames<TRVersion.Game>()];
    private static readonly HashSet<string> s_groups = [nameof(TRVersion.IsNG), nameof(TRVersion.IsTRX), nameof(Level.IsTombEngine)];
    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    /// <summary>Counts the comparisons of a source.</summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>The number of places.</returns>
    public static int Count(string source)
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
                _ => null
            };

            if (place is not null)
                places.Add(place);
        }

        return places.Count;
    }

    /// <summary>
    /// Counts the comparisons of every product project of the working tree: the sources below the folder of its project file, without build output. The projects of <c>Tests/</c> and
    /// <c>Tools/</c> are no product.
    /// </summary>
    /// <param name="isExempt">Tells whether a file is left out, by its path relative to the repository root with forward slashes.</param>
    /// <returns>The count of each project that has any, by the name of the project.</returns>
    public static SortedDictionary<string, int> CountByProject(Func<string, bool> isExempt)
    {
        string root = RepositoryLocator.FindRoot();
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<(string Folder, string Name)> projects = [.. ProductFiles(root, "*.csproj").Select(static file => (FolderOf(file), Path.GetFileNameWithoutExtension(file)))];

        foreach (string file in ProductFiles(root, "*.cs").Where(file => !isExempt(file)))
        {
            int count = Count(File.ReadAllText(Path.Combine(root, file)));

            if (count == 0)
                continue;

            // The project with the longest folder owns the file, for the projects that lie in the folder of another one.
            string project = projects.Where(project => file.StartsWith(project.Folder, StringComparison.Ordinal)).MaxBy(static project => project.Folder.Length).Name ?? file;
            counts[project] = counts.GetValueOrDefault(project) + count;
        }

        return counts;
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

    private static bool CallsNative(InvocationExpressionSyntax call)
    {
        string? method = call.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
            _ => null
        };

        return method == nameof(TRVersion.Native);
    }

    // The comparison that an expression is a side of, or the label or arm whose pattern it is part of; null when the expression is used for something else.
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

                case PatternSyntax or ParenthesizedExpressionSyntax or CastExpressionSyntax or ConditionalAccessExpressionSyntax:
                    continue;

                default:
                    return null;
            }
        }

        return null;
    }

    private static bool IsComparison(BinaryExpressionSyntax binary)
        => binary.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression or SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression
            or SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression;
}
