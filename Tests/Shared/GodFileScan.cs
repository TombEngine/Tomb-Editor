using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.IO;

namespace TestSupport;

/// <summary>
/// The measures of a god file: a file that holds the work of many areas at once, and that a ratchet keeps from growing while its areas move out. A measure counts the lines
/// of the text, or reads the source as syntax, so a name in a comment or a string is never counted. Each application lists its files and their measures beside its
/// ceilings (<see cref="GodFileMeasure"/>), and checks each measure against its ceiling with <see cref="AssertAtCeiling"/>.
/// </summary>
/// <remarks>
/// A source is read as a Debug build compiles it: code under <c>#if DEBUG</c> counts, code that only a Release build compiles does not. This file is linked into the test
/// projects whose architecture tests keep the god files of their application from growing.
/// </remarks>
internal static class GodFileScan
{
    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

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
    /// Counts the calls of a method by its plain name, as a class calls its own method: <c>AddCommand(...)</c>. A loop around a call counts it once, a call through another
    /// object (<c>other.AddCommand(...)</c>) is a call of another method, and the declaration of the method is not a call.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="method">The name of the method.</param>
    /// <returns>The number of calls.</returns>
    public static int CountCalls(string source, string method)
    {
        return Parse(source).DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Count(invocation => invocation.Expression is IdentifierNameSyntax identifier && identifier.Identifier.ValueText == method);
    }

    /// <summary>
    /// Counts the methods that a class declares, whatever their access, each overload once, over every part of the class in the source. Local functions, properties and the
    /// members of other types, nested ones included, are not methods of the class.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="className">The name of the class.</param>
    /// <returns>The number of methods.</returns>
    public static int CountMethods(string source, string className)
        => DeclarationsOf(source, className).Sum(static declaration => declaration.Members.OfType<MethodDeclarationSyntax>().Count());

    /// <summary>
    /// Counts the types that a class declares inside itself (classes, structs, records, interfaces, enums and delegates), over every part of the class in the source. The types
    /// nested in those are not counted.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="className">The name of the class.</param>
    /// <returns>The number of nested types.</returns>
    public static int CountNestedTypes(string source, string className)
    {
        return DeclarationsOf(source, className)
            .Sum(static declaration => declaration.Members.Count(static member => member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax));
    }

    /// <summary>
    /// Fails when a measure of the working tree differs from its ceiling: one that grew is told what to do instead, and one that dropped is told to lower its ceiling, so a
    /// later change cannot take the room back.
    /// </summary>
    /// <param name="measure">The measure.</param>
    /// <param name="ceilings">The ceilings, keyed by <see cref="GodFileMeasure.Key"/>.</param>
    /// <param name="ratchet">The name of the test class that holds the measures and their ceilings, for the messages.</param>
    public static void AssertAtCeiling(GodFileMeasure measure, IReadOnlyDictionary<string, int> ceilings, string ratchet)
    {
        Assert.IsTrue(ceilings.TryGetValue(measure.Key, out int ceiling), $"\"{measure.Key}\" has no ceiling in {ratchet}.cs.");

        string[] files = FilesOf(measure);

        if (files.Length == 0)
            Assert.Fail($"{measure.File} is gone. If it moved, point its measures in {ratchet}.cs at its new place; if nothing is left of it, delete its measures and their ceilings there.");

        int count = files.Sum(file => measure.Count(File.ReadAllText(file)));

        if (count > ceiling)
            Assert.Fail($"{measure.File} has {count} {measure.What}, more than its ceiling of {ceiling}. {measure.Fix} A measure that grows on purpose raises its ceiling \"{measure.Key}\" in {ratchet}.cs by hand.");

        if (count < ceiling)
            Assert.Fail($"{measure.File} has {count} {measure.What}, fewer than its ceiling of {ceiling}: lower the ceiling \"{measure.Key}\" in {ratchet}.cs to {count}, so that the file cannot grow back.");
    }

    /// <summary>Fails when a measure has no ceiling, or a ceiling names no measure (one that is gone is stale).</summary>
    /// <param name="measures">The measures.</param>
    /// <param name="ceilings">The ceilings, keyed by <see cref="GodFileMeasure.Key"/>.</param>
    public static void AssertEveryCeilingNamesAMeasure(IEnumerable<GodFileMeasure> measures, IReadOnlyDictionary<string, int> ceilings)
    {
        string[] known = [.. measures.Select(static measure => measure.Key)];

        CollectionAssert.AreEquivalent(known, ceilings.Keys.ToArray(), "A ceiling of a measure that is gone is stale, and every measure has a ceiling.");
    }

    // The files of a measure in the working tree: the file, or the files of its folder that its name matches when the name holds a wildcard.
    private static string[] FilesOf(GodFileMeasure measure)
    {
        string path = Path.Combine(RepositoryLocator.FindRoot(), measure.File);
        string folder = Path.GetDirectoryName(path) ?? string.Empty;
        string name = Path.GetFileName(path);

        if (!name.Contains('*', StringComparison.Ordinal))
            return File.Exists(path) ? [path] : [];

        return Directory.Exists(folder) ? [.. Directory.GetFiles(folder, name).Order(StringComparer.Ordinal)] : [];
    }

    private static IEnumerable<ClassDeclarationSyntax> DeclarationsOf(string source, string className)
    {
        return Parse(source).DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Where(declaration => declaration.Identifier.ValueText == className);
    }

    private static CSharpSyntaxNode Parse(string source)
        => CSharpSyntaxTree.ParseText(source, s_debugBuild).GetCompilationUnitRoot();
}

/// <summary>
/// One measure of a god file, which <see cref="GodFileScan.AssertAtCeiling"/> checks against its ceiling.
/// </summary>
/// <param name="File">
/// The path of the file, relative to the repository root, with forward slashes. A <c>*</c> in the file name makes the measure the sum over the files of that folder that the
/// name matches, such as the parts of a partial class.
/// </param>
/// <param name="Name">The name of the measure, which keys its ceiling with the file.</param>
/// <param name="What">What the measure counts, for the messages.</param>
/// <param name="Fix">What to do instead, for the message of a count that grew.</param>
/// <param name="Count">Takes the measure of the text of one file.</param>
internal sealed record GodFileMeasure(string File, string Name, string What, string Fix, Func<string, int> Count)
{
    /// <summary>Gets the key of the ceiling of the measure: the file and the name.</summary>
    public string Key
        => File + ": " + Name;

    /// <inheritdoc />
    public override string ToString()
        => Key;
}
