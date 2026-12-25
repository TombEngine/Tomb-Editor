using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// The services of a level session are taken one by one, each by who uses it. No type becomes a bag of them that the rest of the editor reaches through, as the editor was: not a new
/// one, and not the undo history, which holds several of them for its steps.
/// </summary>
[TestClass]
public sealed class SessionServiceAccessTests
{
    // The services that hold or change the state of an open level.
    private static readonly HashSet<string> s_sessionServices = new(StringComparer.Ordinal)
    {
        "ILevelDocument", "ISelectionService", "IPickService", "ILevelLighting", "ILevelStatistics", "RoomNavigation", "EditorUndoManager", "LevelFileWatcher"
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
    [DataRow("public class C { public ILevelDocument A { get; } public ISelectionService B { get; } public IPickService D { get; } }", 1)]
    [DataRow("public interface I { ILevelDocument A { get; } TombEditor.Selection.ISelectionService? B { get; } IPickService D { get; } }", 1)]
    [DataRow("public record R(ILevelDocument A, ISelectionService B, ILevelLighting D);", 1)]
    [DataRow("public class C { public ILevelDocument A { get; } public ISelectionService B { get; } private IPickService D { get; } }", 0)]
    [DataRow("public class C(ILevelDocument a, ISelectionService b, ILevelLighting d) { }", 0)]
    [DataRow("public class C { public ILevelDocument A { get; } public Level B { get; } public ISettings D { get; } }", 0)]
    public void ABagIsFoundByTheServicesThatItShows(string source, int expected)
        => Assert.AreEqual(expected, FindBags(source).Count, source);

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
