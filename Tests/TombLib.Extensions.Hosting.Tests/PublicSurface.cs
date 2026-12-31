using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.IO;
using System.Text;
using SymbolAccessibility = Microsoft.CodeAnalysis.Accessibility;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// Writes what an extension can see of a library as text: each type with its members, one in a line, in an order that does not depend on the source.
/// </summary>
internal static class PublicSurface
{
    private static readonly SymbolDisplayFormat s_typeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeVariance | SymbolDisplayGenericsOptions.IncludeTypeConstraints);

    private static readonly SymbolDisplayFormat s_memberFormat = new(
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeType
            | SymbolDisplayMemberOptions.IncludeRef | SymbolDisplayMemberOptions.IncludeConstantValue,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeDefaultValue
            | SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>Describes a library.</summary>
    /// <param name="file">The DLL.</param>
    /// <returns>The text, which begins with the name and the version of the library.</returns>
    public static string Describe(string file)
    {
        var reference = MetadataReference.CreateFromFile(file);

        // A test run that starts from another program has the library beside the tests and not in the list.
        IEnumerable<string> others = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(IExtension).Assembly.Location)
            .DistinctBy(Path.GetFileName)
            .Where(other => Path.GetFileName(other) != Path.GetFileName(file));

        var compilation = CSharpCompilation.Create("Surface", references: others.Select(static other => MetadataReference.CreateFromFile(other)).Append(reference));
        var library = (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(reference)!;
        var text = new StringBuilder();

        text.AppendLine($"{library.Identity.Name} {library.Identity.Version.ToString(3)}");

        foreach (INamedTypeSymbol type in FindTypes(library.GlobalNamespace).OrderBy(static type => type.ToDisplayString(s_typeFormat), StringComparer.Ordinal))
        {
            text.AppendLine();
            text.AppendLine(DescribeType(type));

            foreach (string member in DescribeMembers(type))
                text.AppendLine("    " + member);
        }

        return text.ToString();
    }

    private static IEnumerable<INamedTypeSymbol> FindTypes(INamespaceOrTypeSymbol container)
    {
        foreach (INamespaceOrTypeSymbol member in container.GetMembers().OfType<INamespaceOrTypeSymbol>())
        {
            if (member is INamedTypeSymbol type && IsVisible(type))
                yield return type;

            foreach (INamedTypeSymbol inner in FindTypes(member))
            {
                if (member.IsNamespace || IsVisible(member))
                    yield return inner;
            }
        }
    }

    private static string DescribeType(INamedTypeSymbol type)
    {
        string modifiers = type switch
        {
            { TypeKind: TypeKind.Class, IsStatic: true } => "static ",
            { TypeKind: TypeKind.Class, IsAbstract: true } => "abstract ",
            { TypeKind: TypeKind.Class, IsSealed: true } => "sealed ",
            { TypeKind: TypeKind.Struct, IsReadOnly: true } => "readonly ",
            _ => string.Empty
        };

        string kind = type.TypeKind == TypeKind.Class && type.IsRecord ? "record" : type.TypeKind.ToString().ToLowerInvariant();

        IEnumerable<string> bases = type.TypeKind == TypeKind.Enum
            ? [type.EnumUnderlyingType!.ToDisplayString(s_memberFormat)]
            : type.Interfaces.Prepend(type.TypeKind == TypeKind.Class && type.BaseType is { SpecialType: SpecialType.None } parent ? parent : null)
                .OfType<INamedTypeSymbol>()
                .Where(each => !type.IsRecord || each.Name != nameof(IEquatable<int>))
                .Select(static each => each.ToDisplayString(s_memberFormat));

        string list = string.Join(", ", bases);

        return DescribeAttributes(type) + $"public {modifiers}{kind} {type.ToDisplayString(s_typeFormat)}" + (list.Length > 0 ? " : " + list : string.Empty);
    }

    private static IEnumerable<string> DescribeMembers(INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Enum)
        {
            return type.GetMembers().OfType<IFieldSymbol>().OrderBy(static field => Convert.ToInt64(field.ConstantValue))
                .Select(static field => DescribeAttributes(field) + $"{field.Name} = {field.ConstantValue}");
        }

        return type.GetMembers()
            .Where(static member => member is not INamedTypeSymbol && IsVisible(member) && !IsGenerated(member))
            .Where(static member => member is not IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove })
            .Select(static member => (member.Name, Text: DescribeAttributes(member) + DescribeMember(member)))
            .OrderBy(static member => member.Name, StringComparer.Ordinal)
            .ThenBy(static member => member.Text, StringComparer.Ordinal)
            .Select(static member => member.Text);
    }

    private static string DescribeMember(ISymbol member)
    {
        string text = member.ToDisplayString(s_memberFormat);

        // The format writes no such words.
        if (member is IEventSymbol)
            return "event " + text;

        return member.ContainingType.TypeKind == TypeKind.Interface && !member.IsAbstract ? "with a body: " + text : text;
    }

    private static string DescribeAttributes(ISymbol symbol)
        => string.Concat(symbol.GetAttributes()
            .Where(static attribute => attribute.AttributeClass!.Name is "FlagsAttribute" or "ObsoleteAttribute" or "ExperimentalAttribute")
            .Select(static attribute => $"[{attribute.AttributeClass!.Name[..^"Attribute".Length]}] ")
            .Order(StringComparer.Ordinal));

    private static bool IsVisible(ISymbol symbol)
        => symbol.DeclaredAccessibility is SymbolAccessibility.Public or SymbolAccessibility.Protected or SymbolAccessibility.ProtectedOrInternal;

    // What the compiler adds to every record follows from its parameters.
    private static bool IsGenerated(ISymbol symbol)
        => symbol.GetAttributes().Any(static attribute => attribute.AttributeClass!.Name == "CompilerGeneratedAttribute");
}
