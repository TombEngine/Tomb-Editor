using TombEditor.ExtensionHosting;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What the editor finds in the folder of the extensions, and the reason it gives for an extension that it cannot start.
/// </summary>
[TestClass]
public sealed class ExtensionFinderTests
{
    [TestMethod]
    public void WithoutTheFolder_ThereAreNoExtensions()
        => Assert.AreEqual(0, ExtensionFinder.Find(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).Count);

    [TestMethod]
    public void AnExtensionIsFoundWithItsDescription_AndAFolderWithoutOneIsLeftOut()
    {
        using var folder = new ExtensionFolder();
        string first = folder.Add("First", ExtensionFolder.OneCommand);
        Directory.CreateDirectory(Path.Combine(folder.Path, "Something else"));

        FoundExtension found = ExtensionFinder.Find(folder.Path).Single();

        Assert.AreEqual(new FoundExtension(first, new("test.First", "First", "1.2", "Someone", "A test.", "First.dll"), null), found);
    }

    [TestMethod]
    [DataRow("This is no library.", "is damaged or no .NET library")]
    [DataRow("", "is damaged or no .NET library")]
    public void ADllThatIsNone_IsNamedAsTheReason(string content, string reason)
    {
        using var folder = new ExtensionFolder();
        string extension = folder.AddDescription("Damaged", ExtensionFolder.Describe("Test.Damaged", "Damaged"));
        File.WriteAllText(Path.Combine(extension, "Damaged.dll"), content);

        StringAssert.Contains(ExtensionFinder.Find(folder.Path).Single().Problem, reason);
    }

    [TestMethod]
    public void ADllThatDoesNotUseTheExtensionLibrary_IsNoExtension()
    {
        using var folder = new ExtensionFolder();
        folder.Add("Other", "public static class Other { }");

        StringAssert.Contains(ExtensionFinder.Find(folder.Path).Single().Problem, "does not use TombEditor.Extensions");
    }

    [TestMethod]
    [DataRow("1.0", "1.0", null)]
    [DataRow("1.0", "1.4", null)]
    [DataRow("1.3", "1.2", "needs a newer Tomb Editor")]
    [DataRow("2.0", "1.9", "needs a newer Tomb Editor")]
    [DataRow("1.9", "2.0", "made for older versions")]
    public void AnExtensionFitsTheSameMajorVersionOfTheLibrary_UnlessItNeedsANewerOne(string builtWith, string own, string? reason)
    {
        string? problem = ExtensionCompatibility.FindProblem(Version.Parse(builtWith), Version.Parse(own));

        if (reason is null)
            Assert.IsNull(problem);
        else
            StringAssert.Contains(problem, reason);
    }

    [TestMethod]
    [DataRow("{", "extension.json is damaged")]
    [DataRow("[]", "holds no description")]
    [DataRow("""{ "name": "A", "version": "1", "assembly": "A.dll" }""", "\"id\" is missing")]
    [DataRow("""{ "id": 5 }""", "\"id\" in extension.json is no text")]
    [DataRow("""{ "id": "a b", "name": "A", "version": "1", "assembly": "A.dll" }""", "The id \"a b\"")]
    [DataRow("""{ "id": "a..b", "name": "A", "version": "1", "assembly": "A.dll" }""", "The id \"a..b\"")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1", "assembly": "../A.dll" }""", "is the name of a file")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1", "assembly": "A.dll" }""", "A.dll is missing")]
    public void AnExtensionThatCannotBeStarted_IsListedWithTheReason(string description, string reason)
    {
        using var folder = new ExtensionFolder();
        folder.AddDescription("Broken", description);

        FoundExtension found = ExtensionFinder.Find(folder.Path).Single();

        StringAssert.Contains(found.Problem, reason);
    }

    [TestMethod]
    public void TwoFoldersWithTheSameId_AreBothRefused()
    {
        using var folder = new ExtensionFolder();
        folder.Add("First", ExtensionFolder.OneCommand, id: "test.same");
        folder.Add("Second", ExtensionFolder.OneCommand, id: "Test.Same");
        folder.Add("Third", ExtensionFolder.OneCommand);

        IReadOnlyList<FoundExtension> found = ExtensionFinder.Find(folder.Path);

        CollectionAssert.AreEqual(new[] { true, true, false }, found.Select(static extension => extension.Problem is not null).ToArray());
        StringAssert.Contains(found[0].Problem, "Two folders");
    }
}
