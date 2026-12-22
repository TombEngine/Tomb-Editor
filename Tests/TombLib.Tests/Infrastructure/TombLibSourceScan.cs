using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Drawing;
using System.Reflection;
using TestSupport;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// A syntax-level index of the C# sources of TombLib.Data, TombLib.Compilers and TombLib (<c>TombLib/TombLib.Data</c>, <c>TombLib/TombLib.Compilers</c>
/// and <c>TombLib/TombLib</c>): which TombLib types each file names, and which platform-bound APIs it uses.
/// </summary>
/// <remarks>
/// The scan is lexical: a name counts as a use of a TombLib type when the type is declared in a namespace that the name can see (the enclosing
/// namespaces, the using directives, or the qualifier written before it, with a leading alias of a using directive expanded). Comments and
/// literals never count. Each file is parsed twice, with and without the <c>DEBUG</c> symbol, so code in either branch of a conditional block is
/// seen. A type that is reached only through <c>var</c> or a member chain, without its name being written, is not seen; the build of each split
/// library is the final check for those. Only the files under the folders of the three projects are read: sources a project links from elsewhere, such as
/// <c>SharedSources/GlobalPaths.cs</c> (through <c>LinkGlobalPaths</c>, with a shell32 import), are outside the scan. The projects keep the same folder
/// layout under the same root namespace, so a file is known by its path relative to the folder of its project.
/// </remarks>
internal sealed class TombLibSourceScan
{
    private static readonly Lazy<TombLibSourceScan> s_instance = new(LoadWorkingTree);

    private static readonly CSharpParseOptions[] s_parseOptions =
    [
        new(LanguageVersion.Latest, preprocessorSymbols: ["DEBUG", "TRACE"]),
        new(LanguageVersion.Latest, preprocessorSymbols: ["TRACE"])
    ];

    // Attributes that declare a call into native code: platform invoke and COM interfaces.
    private static readonly string[] s_nativeInteropAttributes =
    [
        "DllImport", "DllImportAttribute", "LibraryImport", "LibraryImportAttribute", "ComImport", "ComImportAttribute"
    ];

    // The System.Drawing types: the primitives need no GDI+ (Color, Point, Size, Rectangle and their kin); System.Drawing.Common holds the rest.
    private static readonly HashSet<string> s_drawingPrimitives = GetDrawingTypeNames(typeof(Color).Assembly);
    private static readonly HashSet<string> s_drawingTypes = [.. GetDrawingTypeNames(typeof(Bitmap).Assembly), .. s_drawingPrimitives];

    private readonly HashSet<string> _namespaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _typeFiles = new(StringComparer.Ordinal);

    private TombLibSourceScan(IReadOnlyList<(string Path, string Project, string Text)> sources)
    {
        List<(string Path, string Project, SyntaxTree[] Trees)> parsed = [.. sources
            .OrderBy(source => source.Path, StringComparer.Ordinal)
            .Select(source => (source.Path, source.Project,
                s_parseOptions.Select(options => CSharpSyntaxTree.ParseText(source.Text, options, source.Path)).ToArray()))];

        foreach ((string path, _, SyntaxTree[] trees) in parsed)
            IndexDeclarations(path, trees);

        Files = [.. parsed.Select(source => ScanFile(source.Path, source.Project, source.Trees))];
    }

    /// <summary>Gets the projects whose sources are scanned, each a folder under <c>TombLib/</c> named like its assembly.</summary>
    public static IReadOnlyList<string> Projects { get; } = ["TombLib.Data", "TombLib.Compilers", "TombLib"];

    /// <summary>Gets the scan of the three projects in the working tree, made once per test run.</summary>
    public static TombLibSourceScan Instance
        => s_instance.Value;

    /// <summary>Gets the scanned files, ordered by path.</summary>
    public IReadOnlyList<ScannedSourceFile> Files { get; }

    /// <summary>Scans the given sources as if they were the whole of TombLib, all in one project.</summary>
    /// <param name="sources">The paths, relative and with forward slashes, and the C# text of the files.</param>
    /// <returns>The scan.</returns>
    public static TombLibSourceScan Parse(IReadOnlyList<(string Path, string Text)> sources)
        => new([.. sources.Select(source => (source.Path, "TombLib", source.Text))]);

    /// <summary>Gets the namespace-qualified names of the top-level types the sources declare, without generic arity.</summary>
    public IEnumerable<string> TypeNames
        => _typeFiles.Keys;

    /// <summary>Gets the files that declare a TombLib type.</summary>
    /// <param name="fullTypeName">The namespace-qualified name of a top-level type, without generic arity.</param>
    /// <returns>The paths relative to the folder of their project, with forward slashes; empty when the type is not declared.</returns>
    public IReadOnlyList<string> GetDeclaringFiles(string fullTypeName)
        => _typeFiles.TryGetValue(fullTypeName, out List<string>? files) ? files : [];

    /// <summary>Gets the full path of the folder of a scanned project in the working tree.</summary>
    /// <param name="project">One of <see cref="Projects"/>.</param>
    /// <returns>The folder path.</returns>
    public static string GetProjectRoot(string project)
        => Path.Combine(RepositoryLocator.FindRoot(), "TombLib", project);

    private static TombLibSourceScan LoadWorkingTree()
    {
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;

        return new TombLibSourceScan([.. Projects.SelectMany(project =>
        {
            string projectRoot = GetProjectRoot(project);

            return Directory.EnumerateFiles(projectRoot, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Contains(obj, StringComparison.Ordinal) && !file.Contains(bin, StringComparison.Ordinal))
                .Select(file => (Path.GetRelativePath(projectRoot, file).Replace(Path.DirectorySeparatorChar, '/'), project, File.ReadAllText(file)));
        })]);
    }

    /// <summary>Gets the namespace-qualified names of the System.Drawing types that are primitives: plain values and colors that need no GDI+.</summary>
    public static IReadOnlySet<string> DrawingPrimitiveTypeNames
        => s_drawingPrimitives;

    private static HashSet<string> GetDrawingTypeNames(Assembly assembly)
    {
        return assembly.GetExportedTypes()
            .Where(type => type.Namespace is not null && type.Namespace.StartsWith("System.Drawing", StringComparison.Ordinal) && !type.IsNested)
            .Select(type => StripArity(type.FullName ?? type.Name))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string StripArity(string name)
    {
        int tick = name.IndexOf('`', StringComparison.Ordinal);
        return tick < 0 ? name : name[..tick];
    }

    private void IndexDeclarations(string path, SyntaxTree[] trees)
    {
        foreach (SyntaxTree tree in trees)
        {
            SyntaxNode root = tree.GetRoot();

            foreach (BaseNamespaceDeclarationSyntax declaration in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
            {
                string name = GetNamespaceName(declaration);

                for (int dot = name.Length; dot > 0; dot = name.LastIndexOf('.', dot - 1))
                    _namespaces.Add(name[..dot]);
            }

            foreach (string type in GetDeclaredTypes(root))
            {
                if (!_typeFiles.TryGetValue(type, out List<string>? files))
                    _typeFiles[type] = files = [];

                if (!files.Contains(path))
                    files.Add(path);
            }
        }
    }

    // Top-level types only: a nested type is always reached through the name of the type that contains it.
    private static IEnumerable<string> GetDeclaredTypes(SyntaxNode root)
    {
        foreach (MemberDeclarationSyntax member in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            if (member.Parent is not (BaseNamespaceDeclarationSyntax or CompilationUnitSyntax))
                continue;

            string? identifier = member switch
            {
                BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
                DelegateDeclarationSyntax type => type.Identifier.ValueText,
                _ => null
            };

            if (identifier is null)
                continue;

            string ns = member.Parent is BaseNamespaceDeclarationSyntax declaration ? GetNamespaceName(declaration) : string.Empty;
            yield return ns.Length == 0 ? identifier : ns + "." + identifier;
        }
    }

    private static string GetNamespaceName(BaseNamespaceDeclarationSyntax declaration)
    {
        string name = declaration.Name.ToString();

        for (SyntaxNode? parent = declaration.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is BaseNamespaceDeclarationSyntax outer)
                name = outer.Name + "." + name;
        }

        return name;
    }

    private ScannedSourceFile ScanFile(string path, string project, SyntaxTree[] trees)
    {
        var typeReferences = new HashSet<string>(StringComparer.Ordinal);
        var drawingTypes = new HashSet<string>(StringComparer.Ordinal);
        var nameChains = new HashSet<string>(StringComparer.Ordinal);
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        bool usesNativeInterop = false;

        foreach (SyntaxTree tree in trees)
        {
            SyntaxNode root = tree.GetRoot();
            var ownTypes = GetDeclaredTypes(root).ToHashSet(StringComparer.Ordinal);
            var scope = new DeclaredNames();

            foreach (SimpleNameSyntax name in root.DescendantNodes().OfType<SimpleNameSyntax>())
            {
                string identifier = name.Identifier.ValueText;
                identifiers.Add(identifier);

                NameUse use = Resolve(name, scope);

                if (use.Chain is not null)
                    nameChains.Add(use.Chain);

                if (use.TombLibType is not null && !ownTypes.Contains(use.TombLibType))
                    typeReferences.Add(use.TombLibType);

                if (use.DrawingType is not null)
                    drawingTypes.Add(use.DrawingType);
            }

            usesNativeInterop |= UsesNativeInterop(root);
        }

        return new ScannedSourceFile(path, project, typeReferences, drawingTypes, nameChains, identifiers, usesNativeInterop);
    }

    private static bool UsesNativeInterop(SyntaxNode root)
    {
        bool hasImportAttribute = root.DescendantNodes().OfType<AttributeSyntax>()
            .Any(attribute => s_nativeInteropAttributes.Contains(GetRightmostIdentifier(attribute.Name)));

        bool hasExternMethod = root.DescendantNodes()
            .Any(node => node is MethodDeclarationSyntax or LocalFunctionStatementSyntax
                && GetModifiers(node).Any(modifier => modifier.IsKind(SyntaxKind.ExternKeyword)));

        return hasImportAttribute || hasExternMethod;
    }

    private static SyntaxTokenList GetModifiers(SyntaxNode node)
    {
        return node switch
        {
            MethodDeclarationSyntax method => method.Modifiers,
            LocalFunctionStatementSyntax function => function.Modifiers,
            _ => default
        };
    }

    private static string GetRightmostIdentifier(NameSyntax name)
    {
        return name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax aliased => aliased.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => name.ToString()
        };
    }

    private NameUse Resolve(SimpleNameSyntax name, DeclaredNames scope)
    {
        string identifier = name.Identifier.ValueText;

        switch (name.Parent)
        {
            case QualifiedNameSyntax qualified when qualified.Right == name:
                return ResolveQualified(name, GetNameText(qualified.Left), identifier);

            case MemberAccessExpressionSyntax access when access.Name == name:
                return ResolveQualified(name, GetNameText(access.Expression), identifier);

            case AliasQualifiedNameSyntax aliased when aliased.Name == name:
                return ResolveQualified(name, aliased.Alias.Identifier.IsKind(SyntaxKind.GlobalKeyword) ? string.Empty : aliased.Alias.Identifier.ValueText,
                    identifier);

            case NameColonSyntax or NameEqualsSyntax:
                return default;

            // A member of the value before it (holder?.Room), never a type.
            case MemberBindingExpressionSyntax binding when binding.Name == name:
                return new NameUse(identifier, null, null);

            case AssignmentExpressionSyntax assignment when assignment.Left == name && assignment.Parent is InitializerExpressionSyntax:
                return default;
        }

        // The first name of an extended property pattern ({ Room.Level: null }) is a member of the value matched, never a type.
        if (IsPatternMemberPath(name))
            return new NameUse(identifier, null, null);

        // In an expression, a member, parameter or local of the same name hides a type (Model.Meshes where Model is a property).
        if (!SyntaxFacts.IsInTypeOnlyContext(name) && scope.Hides(name, identifier))
            return new NameUse(identifier, null, null);

        return ResolveSimple(name, identifier);
    }

    private static bool IsPatternMemberPath(SimpleNameSyntax name)
    {
        SyntaxNode node = name;

        while (node.Parent is MemberAccessExpressionSyntax access && access.Expression == node)
            node = access;

        return node.Parent is ExpressionColonSyntax colon && colon.Expression == node;
    }

    // A name written after a qualifier: Q.N. The qualifier may be relative to an enclosing namespace (LevelData.Level inside namespace TombLib),
    // or start with an alias of a using directive (LD.Room after using LD = TombLib.LevelData).
    private NameUse ResolveQualified(SimpleNameSyntax name, string? qualifier, string identifier)
    {
        if (qualifier is null)
            return default;

        qualifier = ExpandAlias(name, qualifier);
        string chain = qualifier.Length == 0 ? identifier : qualifier + "." + identifier;
        string? tombLibType = _typeFiles.ContainsKey(chain) ? chain : null;
        tombLibType ??= GetEnclosingNamespaces(name).Select(enclosing => enclosing + "." + chain).FirstOrDefault(_typeFiles.ContainsKey);

        string? drawingType = s_drawingTypes.Contains(chain) ? chain : null;
        return new NameUse(chain, tombLibType, drawingType);
    }

    // An unqualified name: the enclosing namespaces first (innermost outward), then the global namespace, then the using directives.
    private NameUse ResolveSimple(SimpleNameSyntax name, string identifier)
    {
        string[] candidates = name.Parent is AttributeSyntax ? [identifier, identifier + "Attribute"] : [identifier];

        foreach (string enclosing in GetEnclosingNamespaces(name))
        {
            foreach (string candidate in candidates)
            {
                string full = enclosing + "." + candidate;

                if (_typeFiles.ContainsKey(full))
                    return new NameUse(identifier, full, null);

                if (_namespaces.Contains(full))
                    return new NameUse(identifier, null, null);
            }
        }

        foreach (string candidate in candidates)
        {
            if (_typeFiles.ContainsKey(candidate))
                return new NameUse(identifier, candidate, null);
        }

        string[] usings = GetUsingNamespaces(name);

        foreach (string candidate in candidates)
        {
            string? tombLibType = usings.Select(ns => ns + "." + candidate).FirstOrDefault(_typeFiles.ContainsKey);

            if (tombLibType is not null)
                return new NameUse(identifier, tombLibType, null);
        }

        foreach (string candidate in candidates)
        {
            string? drawingType = usings.Select(ns => ns + "." + candidate).FirstOrDefault(s_drawingTypes.Contains);

            if (drawingType is not null)
                return new NameUse(identifier, null, drawingType);
        }

        return new NameUse(identifier, null, null);
    }

    // The enclosing namespaces, innermost first: inside namespace TombLib.Wad.Tr4Wad these are TombLib.Wad.Tr4Wad, TombLib.Wad and TombLib.
    private static IEnumerable<string> GetEnclosingNamespaces(SyntaxNode node)
    {
        BaseNamespaceDeclarationSyntax? declaration = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault();

        if (declaration is null)
            yield break;

        string name = GetNamespaceName(declaration);

        for (int dot = name.Length; dot > 0; dot = name.LastIndexOf('.', dot - 1))
            yield return name[..dot];
    }

    // Replaces a leading alias of a using directive in scope by the namespace or type it names.
    private static string ExpandAlias(SyntaxNode node, string qualifier)
    {
        if (qualifier.Length == 0)
            return qualifier;

        int dot = qualifier.IndexOf('.', StringComparison.Ordinal);
        string first = dot < 0 ? qualifier : qualifier[..dot];

        string? target = GetUsingDirectives(node)
            .Where(directive => directive.Alias?.Name.Identifier.ValueText == first && directive.Name is not null)
            .Select(directive => GetNameText(directive.Name!))
            .FirstOrDefault(text => text is not null);

        return target is null ? qualifier : target + qualifier[first.Length..];
    }

    private static IEnumerable<UsingDirectiveSyntax> GetUsingDirectives(SyntaxNode node)
    {
        return node.Ancestors()
            .SelectMany(ancestor => ancestor switch
            {
                BaseNamespaceDeclarationSyntax declaration => declaration.Usings,
                CompilationUnitSyntax unit => unit.Usings,
                _ => []
            });
    }

    private static string[] GetUsingNamespaces(SyntaxNode node)
    {
        return [.. GetUsingDirectives(node)
            .Where(directive => directive.Alias is null && directive.StaticKeyword.IsKind(SyntaxKind.None))
            .Select(directive => directive.Name)
            .OfType<NameSyntax>()
            .Select(GetNameText)
            .OfType<string>()];
    }

    // The dotted text of a name or of a member access made of names only; null for any other expression.
    private static string? GetNameText(ExpressionSyntax expression)
    {
        return expression switch
        {
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            QualifiedNameSyntax qualified => Join(GetNameText(qualified.Left), qualified.Right.Identifier.ValueText),
            AliasQualifiedNameSyntax aliased when aliased.Alias.Identifier.IsKind(SyntaxKind.GlobalKeyword) => aliased.Name.Identifier.ValueText,
            AliasQualifiedNameSyntax aliased => aliased.Alias.Identifier.ValueText + "." + aliased.Name.Identifier.ValueText,
            MemberAccessExpressionSyntax access when access.IsKind(SyntaxKind.SimpleMemberAccessExpression)
                => Join(GetNameText(access.Expression), access.Name.Identifier.ValueText),
            _ => null
        };
    }

    private static string? Join(string? left, string right)
        => left is null ? null : left + "." + right;

    private readonly record struct NameUse(string? Chain, string? TombLibType, string? DrawingType);

    // The names that members, parameters and locals declare around a name, cached per type and per member. Members inherited from a base type
    // in another file are not known, which is the price of a scan without a compilation.
    private sealed class DeclaredNames
    {
        private readonly Dictionary<SyntaxNode, HashSet<string>> _cache = [];

        public bool Hides(SyntaxNode name, string identifier)
        {
            foreach (SyntaxNode ancestor in name.Ancestors())
            {
                bool declares = ancestor switch
                {
                    TypeDeclarationSyntax or EnumDeclarationSyntax => Get(ancestor, GetMemberNames).Contains(identifier),
                    BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax or FieldDeclarationSyntax or EventFieldDeclarationSyntax
                        => Get(ancestor, GetLocalNames).Contains(identifier),
                    _ => false
                };

                if (declares)
                    return true;
            }

            return false;
        }

        private HashSet<string> Get(SyntaxNode node, Func<SyntaxNode, IEnumerable<string>> collect)
        {
            if (!_cache.TryGetValue(node, out HashSet<string>? names))
                _cache[node] = names = collect(node).ToHashSet(StringComparer.Ordinal);

            return names;
        }

        private static IEnumerable<string> GetMemberNames(SyntaxNode type)
        {
            IEnumerable<SyntaxToken> parameters = type is TypeDeclarationSyntax { ParameterList: { } list }
                ? list.Parameters.Select(parameter => parameter.Identifier)
                : [];

            IEnumerable<SyntaxToken> members = type.ChildNodes().SelectMany(member => member switch
            {
                BaseFieldDeclarationSyntax field => field.Declaration.Variables.Select(variable => variable.Identifier),
                PropertyDeclarationSyntax property => [property.Identifier],
                EventDeclarationSyntax declaredEvent => [declaredEvent.Identifier],
                MethodDeclarationSyntax method => [method.Identifier],
                BaseTypeDeclarationSyntax nested => [nested.Identifier],
                DelegateDeclarationSyntax nested => [nested.Identifier],
                EnumMemberDeclarationSyntax value => [value.Identifier],
                _ => Enumerable.Empty<SyntaxToken>()
            });

            return parameters.Concat(members).Select(token => token.ValueText);
        }

        private static IEnumerable<string> GetLocalNames(SyntaxNode member)
        {
            return member.DescendantNodes().Select(node => node switch
            {
                ParameterSyntax parameter => parameter.Identifier,
                VariableDeclaratorSyntax variable => variable.Identifier,
                SingleVariableDesignationSyntax designation => designation.Identifier,
                ForEachStatementSyntax loop => loop.Identifier,
                CatchDeclarationSyntax exception => exception.Identifier,
                LocalFunctionStatementSyntax function => function.Identifier,
                QueryClauseSyntax clause => GetRangeVariable(clause),
                QueryContinuationSyntax continuation => continuation.Identifier,
                _ => default
            })
            .Where(token => !token.IsKind(SyntaxKind.None))
            .Select(token => token.ValueText);
        }

        private static SyntaxToken GetRangeVariable(QueryClauseSyntax clause)
        {
            return clause switch
            {
                FromClauseSyntax from => from.Identifier,
                LetClauseSyntax let => let.Identifier,
                JoinClauseSyntax join => join.Identifier,
                _ => default
            };
        }
    }
}

/// <summary>What one source file of TombLib or TombLib.Data uses.</summary>
/// <param name="Path">The path relative to the folder of its project, with forward slashes.</param>
/// <param name="Project">The project that compiles the file: one of <see cref="TombLibSourceScan.Projects"/>.</param>
/// <param name="TypeReferences">The namespace-qualified names of the TombLib types the file names, without the types it declares itself.</param>
/// <param name="DrawingTypes">The namespace-qualified names of the System.Drawing types the file names.</param>
/// <param name="NameChains">The dotted names as written (a using directive, a qualified name, or the qualifier part of one).</param>
/// <param name="Identifiers">Every identifier the file names outside declarations, comments and literals.</param>
/// <param name="UsesNativeInterop">
/// Whether the file calls native code directly: a <c>DllImport</c>, <c>LibraryImport</c> or <c>extern</c> method, or a <c>ComImport</c> interface.
/// </param>
internal sealed record ScannedSourceFile(
    string Path,
    string Project,
    IReadOnlySet<string> TypeReferences,
    IReadOnlySet<string> DrawingTypes,
    IReadOnlySet<string> NameChains,
    IReadOnlySet<string> Identifiers,
    bool UsesNativeInterop)
{
    /// <summary>Determines whether the file names a namespace or a type by a dotted name that starts with the given one.</summary>
    /// <param name="root">A dotted name, such as <c>SharpDX</c> or <c>Microsoft.Win32</c>.</param>
    /// <returns><see langword="true"/> when a name the file writes is the root or starts with it.</returns>
    public bool Names(string root)
        => NameChains.Any(chain => chain == root || chain.StartsWith(root + ".", StringComparison.Ordinal));
}
