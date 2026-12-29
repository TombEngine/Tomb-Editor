using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// The services of a level session are taken one by one, each by who uses it. No type becomes a bag of them that the rest of the editor reaches through: not a new
/// one, and not the undo history, which holds several of them for its steps. And no static member leads to the open level or to a service of its session, so a class shows in its constructor what it uses.
/// </summary>
[TestClass]
public sealed class SessionServiceAccessTests
{
    // The services that hold or change the state of an open level.
    private static readonly HashSet<string> s_sessionServices = new(StringComparer.Ordinal)
    {
        "ILevelDocument", "ISelectionService", "IPickService", "ILevelLighting", "ILevelFogReading", "ILevelStatistics", "RoomNavigation", "EditorUndoManager", "LevelFileWatcher"
    };

    // The level itself and what gives it: the session, its host, a handle on a service of the open level, and a provider of the services.
    private static readonly HashSet<string> s_waysToALevel = new(StringComparer.Ordinal)
    {
        "Level", "LevelSession", "ILevelSessionHost", "ICurrent", "IServiceProvider"
    };

    [TestMethod]
    public void NoTypeButTheUndoHistoryShowsMoreThanTwoServicesOfASession()
    {
        string[] bags = [.. EditorProjects.All.SelectMany(static project => ProjectSources.SourcesOf(project)).SelectMany(static file => FindBags(file.Source)).Where(static name => name != "EditorUndoManager")];

        Assert.AreEqual(0, bags.Length, "Give each class the services that it uses by constructor instead of one object that has them all: " + string.Join(", ", bags));
    }

    [TestMethod]
    public void OnlyTheStepsOfTheHistoryReachTheSelectionThroughIt()
    {
        string[] ways = [.. ProjectSources.SourcesOf(EditorProjects.App)
            .Where(static file => file.Path != "TombEditor/Undo.cs" && AmbientAccessScan.FolderOf(file.Path) != "TombEditor/Undo")
            .SelectMany(static file => AmbientAccessScan.FindMemberUses(file.Source, "UndoManager", "Selection").Select(use => file.Path + ", " + use))];

        Assert.AreEqual(0, ways.Length, "Take ISelectionService instead of going through the undo history: " + string.Join(Environment.NewLine, ways));
    }

    [TestMethod]
    public void NoTypeOfTheNamesOfTheOldEditorClassExists()
    {
        string[] names = ["Editor", "IEditor", "EditorAccessor", "EditorServices", "IEditorEvent"];

        string[] found = [.. EditorProjects.All.SelectMany(static project => ProjectSources.SourcesOf(project))
            .SelectMany(file => FindTypes(file.Source).Where(names.Contains).Select(name => file.Path + ", " + name))];

        Assert.AreEqual(0, found.Length, "Give each class the services that it uses by constructor: " + string.Join(Environment.NewLine, found));
    }

    [TestMethod]
    public void NoStaticMemberLeadsToTheOpenLevelOrToAServiceOfItsSession()
    {
        (string Path, string Source)[] sources = [.. EditorProjects.All.SelectMany(static project => ProjectSources.SourcesOf(project))];
        HashSet<string> level = [.. s_waysToALevel, .. sources.SelectMany(static file => FindScopedServices(file.Source))];

        Assert.IsTrue(s_sessionServices.IsSubsetOf(level), "The registrations of the services of a session were found.");

        string[] ways = [.. sources.SelectMany(file => FindStaticWays(file.Source, level).Select(way => file.Path + ", " + way))];

        Assert.AreEqual(0, ways.Length, "Take the service by constructor, or a handle on it (ICurrent<T>) in a class that lives as long as the program: " + string.Join(Environment.NewLine, ways));
    }

    [TestMethod]
    [DataRow("class C { public static Level Current; }", 1)]
    [DataRow("class C { static LevelSession? Session { get; set; } }", 1)]
    [DataRow("class C { public static ICurrent<ISelectionService> Names { get; } }", 1)]
    [DataRow("class C { static Func<Level?>? s_getLevel; }", 1)]
    [DataRow("class C { internal static TombLib.LevelData.Level GetLevel() => null; }", 1)]
    [DataRow("class C { static Level Load(string file) => null; }", 0)]
    [DataRow("class C { private Level _level; public Level Level => _level; }", 0)]
    [DataRow("class C { static readonly IReadOnlyList<Action<LevelSession>> s_steps; }", 0)]
    [DataRow("class C { static LevelSettings Defaults => null; }", 0)]
    public void AStaticWayToALevelIsFound(string source, int expected)
        => Assert.AreEqual(expected, FindStaticWays(source, s_waysToALevel).Count, source);

    [TestMethod]
    [DataRow("public class C { public ILevelDocument A { get; } public ISelectionService B { get; } public IPickService D { get; } }", 1)]
    [DataRow("public interface I { ILevelDocument A { get; } TombEditor.Selection.ISelectionService? B { get; } IPickService D { get; } }", 1)]
    [DataRow("public record R(ILevelDocument A, ISelectionService B, ILevelLighting D);", 1)]
    [DataRow("public class C { public ILevelDocument A { get; } public ISelectionService B { get; } private IPickService D { get; } }", 0)]
    [DataRow("public class C(ILevelDocument a, ISelectionService b, ILevelLighting d) { }", 0)]
    [DataRow("public class C { public ILevelDocument A { get; } public Level B { get; } public ISettings D { get; } }", 0)]
    public void ABagIsFoundByTheServicesThatItShows(string source, int expected)
        => Assert.AreEqual(expected, FindBags(source).Count, source);

    private static IEnumerable<string> FindTypes(string source)
        => CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Select(static type => type.Identifier.ValueText);

    // The services that a source registers with the lifetime of a level session.
    private static IEnumerable<string> FindScopedServices(string source)
    {
        return CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(static call => (call.Expression as MemberAccessExpressionSyntax)?.Name)
            .OfType<GenericNameSyntax>()
            .Where(static name => name.Identifier.ValueText is "TryAddScoped" or "AddScoped")
            .Select(static name => NameOf(name.TypeArgumentList.Arguments[0]));
    }

    // The static fields, properties and methods without a parameter that give one of the types, themselves or through a function that is asked.
    private static List<string> FindStaticWays(string source, HashSet<string> types)
    {
        return [.. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<MemberDeclarationSyntax>()
            .Where(static member => member.Modifiers.Any(SyntaxKind.StaticKeyword))
            .Select(static member => (Member: member, Type: member switch
            {
                FieldDeclarationSyntax field => field.Declaration.Type,
                PropertyDeclarationSyntax property => property.Type,
                MethodDeclarationSyntax { ParameterList.Parameters.Count: 0 } method => method.ReturnType,
                _ => null
            }))
            .Where(member => member.Type is { } type && types.Contains(NameOf(Given(type))))
            .Select(static member => member.Member.ToString().Split('\n')[0])];
    }

    // What a value of the type gives: the result of a function, or the value itself.
    private static TypeSyntax Given(TypeSyntax type) => type switch
    {
        NullableTypeSyntax nullable => Given(nullable.ElementType),
        GenericNameSyntax { Identifier.ValueText: "Func" or "Lazy" or "WeakReference" } function => Given(function.TypeArgumentList.Arguments[^1]),
        _ => type,
    };

    // The names of the types that show more than two services of a session, as properties or as the parameters of a record.
    private static List<string> FindBags(string source)
    {
        return [.. CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .Where(static type => CountShown(type) > 2)
            .Select(static type => type.Identifier.ValueText)];
    }

    private static int CountShown(TypeDeclarationSyntax type)
    {
        IEnumerable<TypeSyntax?> shown = type.Members
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => type is InterfaceDeclarationSyntax || property.Modifiers.Any(static modifier => modifier.IsKind(SyntaxKind.PublicKeyword) || modifier.IsKind(SyntaxKind.InternalKeyword)))
            .Select(static property => property.Type);

        if (type is RecordDeclarationSyntax { ParameterList: { } parameters })
            shown = shown.Concat(parameters.Parameters.Select(static parameter => parameter.Type));

        return shown.Count(static service => service is not null && s_sessionServices.Contains(NameOf(service)));
    }

    private static string NameOf(TypeSyntax type) => type switch
    {
        NullableTypeSyntax nullable => NameOf(nullable.ElementType),
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        _ => string.Empty,
    };
}
