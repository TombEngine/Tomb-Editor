using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The ways into the state of Tomb Editor that bypass injection, found in C# source as syntax (no compilation): the editor singleton <c>Editor.Instance</c>, the
/// <c>EditorAccessor</c> that hands the editor to the services of the container, the service locator of TombLib.WPF, and mutable static state. A name in a comment, an XML
/// documentation reference or a string is never a finding.
/// </summary>
/// <remarks>
/// A source is read as a Debug build compiles it: code under <c>#if DEBUG</c> counts, code that only a Release build compiles does not.
/// </remarks>
internal static class AmbientAccessScan
{
    private static readonly CSharpParseOptions s_debugBuild = CSharpParseOptions.Default.WithPreprocessorSymbols("DEBUG");

    /// <summary>The rules, each with the scan that finds its uses.</summary>
    public static IReadOnlyList<AmbientAccessRule> Rules { get; } =
    [
        new(
            "Editor.Instance",
            "uses of the editor singleton Editor.Instance",
            "New code takes the services it needs by injection and adds no use of Editor.Instance (AGENTS.md, Architecture and Composition; docs/editor-state.md, section 6).",
            FindEditorInstanceUses),
        new(
            "EditorAccessor",
            "mentions of EditorAccessor, which hands the editor to the services of the container",
            "Take the service of the state by injection; where the state still lives in Editor, read it through the accessor that the class already has, in one place (docs/editor-state.md, section 6).",
            FindEditorAccessorUses),
        new(
            "ServiceLocator",
            "uses of the service locator of TombLib.WPF",
            "The service locator is for the composition boundaries that already use it (AGENTS.md, Architecture and Composition): take the service by constructor instead.",
            FindServiceLocatorUses),
        new(
            "Mutable static state",
            "static members that hold mutable state",
            "State that the program shares belongs to a service with a lifetime of its own (a singleton of the container, or a service of the level session), not to a static member.",
            static source => StaticStateScan.FindMutableStaticState(source, s_debugBuild)),
    ];

    /// <summary>
    /// Finds the reads and writes of <c>Editor.Instance</c>, however the type is qualified (<c>TombEditor.Editor.Instance</c>, <c>global::TombEditor.Editor.Instance</c>). The
    /// editor's own use of its property without a qualifier is not a finding.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>A description with the line of each use.</returns>
    public static IReadOnlyList<string> FindEditorInstanceUses(string source)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<MemberAccessExpressionSyntax>()
            .Where(static access => access.Name.Identifier.ValueText == "Instance" && LastNameOf(access.Expression) == "Editor")
            .Select(static access => StaticStateScan.Describe(access, access.ToString()))];
    }

    /// <summary>
    /// Finds the mentions of the type <c>EditorAccessor</c>: a field, a parameter, a construction, a type argument. Its own declaration and constructors are not mentions.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>A description with the line of each mention.</returns>
    public static IReadOnlyList<string> FindEditorAccessorUses(string source)
        => FindNames(source, "EditorAccessor");

    /// <summary>
    /// Finds the uses of <c>ServiceLocator</c>, the static service locator of TombLib.WPF.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <returns>A description with the line of each use.</returns>
    public static IReadOnlyList<string> FindServiceLocatorUses(string source)
        => FindNames(source, "ServiceLocator");

    private static IReadOnlyList<string> FindNames(string source, string name)
    {
        return [.. Parse(source).DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(identifier => identifier.Identifier.ValueText == name)
            .Select(static identifier => StaticStateScan.Describe(identifier, Outermost(identifier).ToString()))];
    }

    private static SyntaxNode Parse(string source)
        => CSharpSyntaxTree.ParseText(source, s_debugBuild).GetRoot();

    // The right-most name of an expression: Editor in Editor, TombEditor.Editor and global::TombEditor.Editor.
    private static string? LastNameOf(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => null,
    };

    // The member access or qualified name that a name starts, for the description: ServiceLocator.ResolveService<T> rather than ServiceLocator alone.
    private static SyntaxNode Outermost(IdentifierNameSyntax identifier)
    {
        SyntaxNode node = identifier;

        while (node.Parent is MemberAccessExpressionSyntax or QualifiedNameSyntax && node.Parent.ChildNodes().First() == node)
            node = node.Parent;

        return node;
    }
}

/// <summary>
/// One rule of <see cref="AmbientAccessScan"/>.
/// </summary>
/// <param name="Name">The name of the rule, which keys its ceilings.</param>
/// <param name="What">What the rule counts, for the messages.</param>
/// <param name="Fix">What to do instead, for the message of a count that grew.</param>
/// <param name="Find">Finds the uses in one source, with the line of each.</param>
internal sealed record AmbientAccessRule(string Name, string What, string Fix, Func<string, IReadOnlyList<string>> Find)
{
    /// <inheritdoc />
    public override string ToString()
        => Name;
}
