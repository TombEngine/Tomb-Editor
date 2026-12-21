using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The measures of the two files of Tomb Editor that hold the work of many areas at once: <c>Command.cs</c>, the legacy table of the commands (<c>CommandHandler</c>), and
/// <c>EditorActions.cs</c>, the static helpers that the commands, the views and the services call. A measure that counts declarations reads the source as syntax, so a name
/// in a comment or a string is never counted.
/// </summary>
/// <remarks>
/// A source is read as a Debug build compiles it: code under <c>#if DEBUG</c> counts, code that only a Release build compiles does not.
/// </remarks>
internal static class GodFileScan
{
    /// <summary>The path of the legacy table of the commands, relative to the repository root.</summary>
    public const string CommandTable = "TombEditor/Command.cs";

    /// <summary>The path of the static helpers of the editor, relative to the repository root.</summary>
    public const string EditorActions = "TombEditor/EditorActions.cs";

    private const string CommandTableFix =
        "Declare a new command in a command group (a CommandGroupContributor, with its core in the service of its area), and move a legacy command there instead of editing its entry in place (docs/god-files.md).";

    private const string EditorActionsFix =
        "Put new editor logic in the service of its area, and move a method that a change reworks into that service instead of growing it here (docs/god-files.md).";

    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    /// <summary>The measures, each with the file it reads and the count it takes.</summary>
    public static IReadOnlyList<GodFileMeasure> Measures { get; } =
    [
        new(CommandTable, "lines", "lines", CommandTableFix, CountLines),
        new(CommandTable, "AddCommand entries", "entries of the legacy table (calls of AddCommand)", CommandTableFix, CountAddCommandCalls),
        new(EditorActions, "lines", "lines", EditorActionsFix, CountLines),
        new(EditorActions, "methods", "methods of the class EditorActions", EditorActionsFix, CountEditorActionsMethods),
    ];

    /// <summary>
    /// Counts the lines of a text as an editor shows them: a final line break ends the last line and does not start another, and a carriage return before a line break is
    /// part of the break.
    /// </summary>
    /// <param name="source">The text.</param>
    /// <returns>The number of lines.</returns>
    public static int CountLines(string source)
    {
        if (source.Length == 0)
            return 0;

        int breaks = source.Count(static character => character == '\n');

        return source[^1] == '\n' ? breaks : breaks + 1;
    }

    /// <summary>
    /// Counts the calls of <c>AddCommand</c>: each is one entry of the legacy table, or one entry for every pass of a loop around it. The declaration of the method is not a call.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>The number of calls.</returns>
    public static int CountAddCommandCalls(string source)
    {
        return CSharpSyntaxTree.ParseText(source, s_debugBuild).GetRoot().DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Count(static invocation => invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "AddCommand" });
    }

    /// <summary>
    /// Counts the methods that the class <c>EditorActions</c> declares, whatever their access, each overload once. Local functions, properties and the members of other types,
    /// nested ones included, are not methods of the class.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>The number of methods.</returns>
    public static int CountEditorActionsMethods(string source)
    {
        return CSharpSyntaxTree.ParseText(source, s_debugBuild).GetRoot().DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Where(static declaration => declaration.Identifier.ValueText == "EditorActions")
            .Sum(static declaration => declaration.Members.OfType<MethodDeclarationSyntax>().Count());
    }
}

/// <summary>
/// One measure of <see cref="GodFileScan"/>.
/// </summary>
/// <param name="File">The path of the file, relative to the repository root, with forward slashes.</param>
/// <param name="Name">The name of the measure, which keys its ceiling with the file.</param>
/// <param name="What">What the measure counts, for the messages.</param>
/// <param name="Fix">What to do instead, for the message of a count that grew.</param>
/// <param name="Count">Takes the measure of the text of the file.</param>
internal sealed record GodFileMeasure(string File, string Name, string What, string Fix, Func<string, int> Count)
{
    /// <summary>Gets the key of the ceiling of the measure: the file and the name.</summary>
    public string Key
        => File + ": " + Name;

    /// <inheritdoc />
    public override string ToString()
        => Key;
}
