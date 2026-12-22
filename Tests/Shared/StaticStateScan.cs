using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace TestSupport;

/// <summary>
/// Finds mutable static state in C# source as syntax: state that every part of a program shares and that any of them can change, which a service with a lifetime of its own
/// should hold instead. The rule works from shapes, so it needs no compilation: a static field that is neither <see langword="const"/> nor <see langword="readonly"/>, a static
/// property with a <see langword="set"/> or <see langword="init"/> accessor, a static member that is an empty mutable collection, a concurrent collection, an <c>AsyncLocal</c> or a
/// <c>ThreadLocal</c>, a <c>[ThreadStatic]</c> field, and a static field-like event. A logger, a lock object, a table of constants or a shared catalog (a readonly field of an
/// immutable type) is not a finding.
/// </summary>
/// <remarks>
/// This file is linked into the test projects whose architecture tests read static state: the rule of Tomb Editor counts the findings, and the rule of TombIDE about the open
/// project adds its own reasons to the ones of a field and a property.
/// </remarks>
internal static class StaticStateScan
{
    // The collections that are mutable even when the field that holds them is readonly. A plain one that is filled where it is declared is a table of constants; one that
    // starts empty is a place to put things.
    private static readonly string[] s_mutableCollections =
        ["List", "Dictionary", "HashSet", "SortedDictionary", "SortedSet", "Queue", "Stack", "ObservableCollection"];

    // The types that are made to be changed from several places, or that carry state through the call context: always a finding.
    private static readonly string[] s_ambientContainers =
        ["ConcurrentDictionary", "ConcurrentBag", "ConcurrentQueue", "ConcurrentStack", "ConditionalWeakTable", "AsyncLocal", "ThreadLocal"];

    /// <summary>
    /// Finds the mutable static state of a source: one finding for each variable of a static field, each static property and each variable of a static event that holds some.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="options">The options to parse the source with (the preprocessor symbols of the build that is read), or <see langword="null"/> for the defaults.</param>
    /// <returns>A description with the line of each finding.</returns>
    public static IReadOnlyList<string> FindMutableStaticState(string source, CSharpParseOptions? options = null)
    {
        SyntaxNode root = CSharpSyntaxTree.ParseText(source, options).GetRoot();
        var findings = new List<string>();

        foreach (SyntaxNode node in root.DescendantNodes())
        {
            switch (node)
            {
                case FieldDeclarationSyntax field when IsStatic(field.Modifiers) && !IsConstant(field.Modifiers):
                    foreach (VariableDeclaratorSyntax variable in field.Declaration.Variables)
                    {
                        if (ReasonForField(field, variable) is { } reason)
                            findings.Add(Describe(field, "the static field " + variable.Identifier.ValueText + " " + reason));
                    }

                    break;

                case PropertyDeclarationSyntax property when IsStatic(property.Modifiers):
                    if (ReasonForProperty(property) is { } propertyReason)
                        findings.Add(Describe(property, "the static property " + property.Identifier.ValueText + " " + propertyReason));

                    break;

                case EventFieldDeclarationSyntax eventField when IsStatic(eventField.Modifiers):
                    foreach (VariableDeclaratorSyntax variable in eventField.Declaration.Variables)
                        findings.Add(Describe(eventField, "the static event " + variable.Identifier.ValueText + " keeps its handlers"));

                    break;
            }
        }

        return findings;
    }

    /// <summary>
    /// Gets why one variable of a static field holds mutable state: it is thread-static, it is not readonly, or it holds a collection that is meant to be filled.
    /// </summary>
    /// <param name="field">The static field, which is not a constant.</param>
    /// <param name="variable">One variable of the field.</param>
    /// <returns>The reason, worded to follow "the static field X", or <see langword="null"/> when the variable holds no mutable state.</returns>
    public static string? ReasonForField(FieldDeclarationSyntax field, VariableDeclaratorSyntax variable)
    {
        string typeName = TypeNameOf(field.Declaration.Type);

        if (IsThreadStatic(field))
            return "is thread-static";

        if (!field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
            return "is not readonly";

        return IsHiddenState(typeName, variable.Initializer?.Value) ? "holds mutable state (" + typeName + ")" : null;
    }

    /// <summary>
    /// Gets whether a field is marked <c>[ThreadStatic]</c>.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns><see langword="true"/> when one of its attributes is <c>ThreadStatic</c>.</returns>
    public static bool IsThreadStatic(FieldDeclarationSyntax field)
        => field.AttributeLists.SelectMany(static list => list.Attributes).Any(static attribute => attribute.Name.ToString().Contains("ThreadStatic", StringComparison.Ordinal));

    /// <summary>
    /// Gets why a static property holds mutable state: it has a setter, or its initializer is a collection that is meant to be filled.
    /// </summary>
    /// <param name="property">The static property.</param>
    /// <returns>The reason, worded to follow "the static property X", or <see langword="null"/> when the property holds no mutable state.</returns>
    public static string? ReasonForProperty(PropertyDeclarationSyntax property)
    {
        bool hasSetter = property.AccessorList?.Accessors.Any(static accessor => accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration)) is true;

        if (hasSetter)
            return "has a setter";

        // A property computed from other members (an expression body or a getter body) has no storage of its own.
        return property.Initializer is not null && IsHiddenState(TypeNameOf(property.Type), property.Initializer.Value) ? "holds mutable state (" + TypeNameOf(property.Type) + ")" : null;
    }

    /// <summary>Gets a value that tells whether the modifiers make a member static.</summary>
    /// <param name="modifiers">The modifiers of the member.</param>
    /// <returns><see langword="true"/> for a static member.</returns>
    public static bool IsStatic(SyntaxTokenList modifiers)
        => modifiers.Any(SyntaxKind.StaticKeyword);

    /// <summary>Gets a value that tells whether the modifiers make a field a constant.</summary>
    /// <param name="modifiers">The modifiers of the field.</param>
    /// <returns><see langword="true"/> for a constant.</returns>
    public static bool IsConstant(SyntaxTokenList modifiers)
        => modifiers.Any(SyntaxKind.ConstKeyword);

    /// <summary>
    /// Gets the simple name of a type without its generic arguments, array brackets, nullable mark or namespace: <c>Dictionary&lt;string, int&gt;?</c> is <c>Dictionary</c>.
    /// </summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple name.</returns>
    public static string TypeNameOf(TypeSyntax type)
    {
        return type switch
        {
            NullableTypeSyntax nullable => TypeNameOf(nullable.ElementType),
            ArrayTypeSyntax array => TypeNameOf(array.ElementType),
            QualifiedNameSyntax qualified => TypeNameOf(qualified.Right),
            GenericNameSyntax generic => generic.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => TypeNameOf(alias.Name),
            _ => type.ToString(),
        };
    }

    /// <summary>Describes a finding with the line of the node that holds it.</summary>
    /// <param name="node">The declaration.</param>
    /// <param name="what">What was found.</param>
    /// <returns>The description, <c>line N: what</c>.</returns>
    public static string Describe(SyntaxNode node, string what)
        => "line " + (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1) + ": " + what;

    private static bool IsHiddenState(string typeName, ExpressionSyntax? initializer)
        => s_ambientContainers.Contains(typeName) || (s_mutableCollections.Contains(typeName) && IsEmptyInitializer(initializer));

    // No value, new(), new Dictionary<string, int>() or []: an empty collection that code will fill later. A table that is filled where it is declared is a table of constants.
    private static bool IsEmptyInitializer(ExpressionSyntax? initializer) => initializer switch
    {
        null => true,
        ImplicitObjectCreationExpressionSyntax creation => creation.Initializer is null,
        ObjectCreationExpressionSyntax creation => creation.Initializer is null,
        CollectionExpressionSyntax collection => collection.Elements.Count == 0,
        _ => false,
    };
}
