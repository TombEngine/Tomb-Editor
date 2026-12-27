using System.Reflection;
using System.Text;
using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// What a program finds in the folder of the extensions, and the reason it gives for an extension that it cannot start.
/// </summary>
[TestClass]
public sealed class ExtensionFinderTests
{
    [TestMethod]
    public void WithoutTheFolder_ThereAreNoExtensions()
        => Assert.AreEqual(0, Find(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).Count);

    [TestMethod]
    public void AnExtensionIsFoundWithItsDescription_AndAFolderWithoutOneIsLeftOut()
    {
        using var folder = new ExtensionFolder();
        string first = folder.Add("First", ExtensionFolder.OneCommand);
        Directory.CreateDirectory(Path.Combine(folder.Path, "Something else"));

        FoundExtension found = Find(folder.Path).Single();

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

        StringAssert.Contains(Find(folder.Path).Single().Problem, reason);
    }

    [TestMethod]
    public void ADescriptionThatIsNoUtf8_IsNamedAsTheReason_AndTheOthersAreFound()
    {
        using var folder = new ExtensionFolder();
        string extension = folder.AddDescription("Ansi", "");
        folder.Add("Good", ExtensionFolder.OneCommand);
        File.WriteAllBytes(Path.Combine(extension, ExtensionManifestReader.FileName), Encoding.Latin1.GetBytes(ExtensionFolder.Describe("test.Ansi", "Ansi").Replace("Someone", "M\u00fcller")));

        IReadOnlyList<FoundExtension> found = Find(folder.Path);

        CollectionAssert.AreEqual(new[] { "Ansi", "Good" }, found.Select(static one => one.Name).ToArray());
        StringAssert.Contains(found[0].Problem, "extension.json is damaged");
        Assert.IsNull(found[1].Problem);
    }

    [TestMethod]
    public void ADescriptionWithAByteOrderMark_IsRead()
    {
        using var folder = new ExtensionFolder();
        string extension = folder.Add("Marked", ExtensionFolder.OneCommand);
        File.WriteAllText(Path.Combine(extension, ExtensionManifestReader.FileName), ExtensionFolder.Describe("test.Marked", "Marked"), Encoding.UTF8);

        Assert.IsNull(Find(folder.Path).Single().Problem);
    }

    [TestMethod]
    public void ADllThatDoesNotUseTheExtensionLibrary_IsNoExtension()
    {
        using var folder = new ExtensionFolder();
        folder.Add("Other", "public static class Other { }");

        StringAssert.Contains(Find(folder.Path).Single().Problem, "does not use TombLib.Extensions");
    }

    [TestMethod]
    [DataRow("1.0", "1.0", null)]
    [DataRow("1.0", "1.4", null)]
    [DataRow("1.3", "1.2", "needs a newer Test Program")]
    [DataRow("2.0", "1.9", "needs a newer Test Program")]
    [DataRow("1.9", "2.0", "made for older versions")]
    public void AnExtensionFitsTheSameMajorVersionOfTheLibrary_UnlessItNeedsANewerOne(string builtWith, string own, string? reason)
    {
        string? problem = ExtensionCompatibility.FindProblem(Version.Parse(builtWith), new AssemblyName("Library") { Version = Version.Parse(own) }, "Test Program");

        if (reason is null)
            Assert.IsNull(problem);
        else
            StringAssert.Contains(problem, reason);
    }

    [TestMethod]
    [DataRow("{", "extension.json is damaged")]
    [DataRow("[]", "holds no description")]
    [DataRow("""{ "name": "A", "version": "1", "programs": { "TestProgram": "A.dll" } }""", "\"id\" is missing")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1" }""", "\"programs\" in extension.json does not name")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1", "programs": { } }""", "\"programs\" in extension.json does not name")]
    [DataRow("""{ "id": 5 }""", "\"id\" in extension.json is no text")]
    [DataRow("""{ "id": "a b", "name": "A", "version": "1", "programs": { "TestProgram": "A.dll" } }""", "The id \"a b\"")]
    [DataRow("""{ "id": "a..b", "name": "A", "version": "1", "programs": { "TestProgram": "A.dll" } }""", "The id \"a..b\"")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1", "programs": { "TestProgram": "../A.dll" } }""", "is the name of a file")]
    [DataRow("""{ "id": "a", "name": "A", "version": "1", "programs": { "TestProgram": "A.dll" } }""", "A.dll is missing")]
    public void AnExtensionThatCannotBeStarted_IsListedWithTheReason(string description, string reason)
    {
        using var folder = new ExtensionFolder();
        folder.AddDescription("Broken", description);

        FoundExtension found = Find(folder.Path).Single();

        StringAssert.Contains(found.Problem, reason);
    }

    [TestMethod]
    public void AnExtensionForOtherProgramsOnly_IsLeftOut()
    {
        using var folder = new ExtensionFolder();
        folder.AddDescription("Other", """{ "id": "a", "name": "A", "version": "1", "programs": { "AnotherProgram": "A.dll" } }""");

        Assert.AreEqual(0, Find(folder.Path).Count);
    }

    [TestMethod]
    public void AnExtensionForSeveralPrograms_HasADllForEach()
    {
        using var folder = new ExtensionFolder();
        string file = Path.Combine(folder.AddDescription("Both", """{ "id": "a", "name": "A", "version": "1", "programs": { "One": "A.One.dll", "Two": "A.Two.dll" } }"""), ExtensionManifestReader.FileName);

        Assert.AreEqual(("A.One.dll", "A.Two.dll"), (ExtensionManifestReader.Read(file, "One")!.AssemblyFile, ExtensionManifestReader.Read(file, "Two")!.AssemblyFile));
    }

    [TestMethod]
    public void TwoFoldersWithTheSameId_AreBothRefused()
    {
        using var folder = new ExtensionFolder();
        folder.Add("First", ExtensionFolder.OneCommand, id: "test.same");
        folder.Add("Second", ExtensionFolder.OneCommand, id: "Test.Same");
        folder.Add("Third", ExtensionFolder.OneCommand);

        IReadOnlyList<FoundExtension> found = Find(folder.Path);

        CollectionAssert.AreEqual(new[] { true, true, false }, found.Select(static extension => extension.Problem is not null).ToArray());
        StringAssert.Contains(found[0].Problem, "Two folders");
    }

    private static IReadOnlyList<FoundExtension> Find(string folder)
        => ExtensionFinder.Find(new(ExtensionFolder.Program, "Test Program", folder, folder, static () => null));
}
