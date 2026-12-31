namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The rules for extensions that use each other, from the description files alone: the order of the start, and which links are left out so that as many extensions as possible start.
/// </summary>
[TestClass]
public sealed class ExtensionLinkRuleTests
{
    [TestMethod]
    [DataRow("A B", "A ?B, B ?A", "B, A", "B: A StartsLater")]
    [DataRow("B A", "A ?B, B ?A", "B, A", "B: A StartsLater")]
    [DataRow("A B", "A ?B, B A", "A, B", "A: B StartsLater")]
    [DataRow("B A", "A ?B, B A", "A, B", "A: B StartsLater")]
    [DataRow("A B C", "A ?B, B C, C A", "A, C, B", "A: B StartsLater")]
    [DataRow("C B A", "A ?B, B C, C A", "A, C, B", "A: B StartsLater")]
    [DataRow("A B C", "A ?B, B ?C, C ?A", "C, B, A", "C: A StartsLater")]
    [DataRow("C B A", "A ?B, B ?C, C ?A", "C, B, A", "C: A StartsLater")]
    public void ACircleWithAnOptionalLink_LosesTheSameLinkInEveryOrderOfTheFolders(string found, string uses, string order, string problems)
    {
        ExtensionLinks links = Create(found, uses);

        Assert.AreEqual(order, string.Join(", ", links.GetGiversFirst().Select(static link => link.Extension.Name)));
        Assert.AreEqual(problems, Describe(links));
    }

    [TestMethod]
    [DataRow("A B", "A B, B A", "A: A B Circle; B: B A Circle")]
    [DataRow("A B", "A A", "A: A Circle")]
    [DataRow("A B", "A ?B, B A Absent", "A: B CannotStart; B:  Missing")]
    [DataRow("A B C", "A ?B, B A C, C Absent", "A: B CannotStart; B: C CannotStart; C:  Missing")]
    [DataRow("A B", "A B, B A Absent", "A: B CannotStart; B:  Missing; B: A CannotStart")]
    [DataRow("A B C", "A B, B A, C ?A", "A: A B Circle; B: B A Circle; C: A CannotStart")]
    public void OnlyExtensionsThatNeedEachOther_AreRefusedAsACircle(string found, string uses, string problems)
        => Assert.AreEqual(problems, Describe(Create(found, uses)));

    [TestMethod]
    [DataRow("C A B", "C: B A SameLibrary")]
    [DataRow("C ?A B", "C: A B SameLibrary")]
    [DataRow("C ?A ?B", "C: B A SameLibrary")]
    [DataRow("B A", "B: A B SameLibrary")]
    [DataRow("B ?A", "B: A B SameLibrary")]
    [DataRow("C A, B C", "")]
    public void AGiverWithASharedDllOfTheSameName_CannotBeUsedBesideTheOther(string uses, string problems)
        => Assert.AreEqual(problems, Describe(Create("A B C", uses, sharing: "A B")));

    [TestMethod]
    public void AGiverThatIsNotUsed_LeavesTheNameOfItsSharedDllToAnother()
        => Assert.AreEqual("C: A TurnedOff", Describe(Create("A B C", "C ?A ?B", off: "A", sharing: "A B")));

    [TestMethod]
    public void AnExtensionThatIsOff_SaysWhatHappensWhenItIsTurnedOn()
    {
        ExtensionLinks links = Create("A B", "A B, B A", off: "A");

        Assert.AreEqual("A: A B Circle; B: A TurnedOff", Describe(links));
    }

    [TestMethod]
    [Timeout(20000)]
    public void ManyExtensionsThatAllUseEachOther_AreAnsweredAtOnce()
    {
        string[] names = [.. Enumerable.Range(0, 30).Select(static i => $"X{i:00}")];
        string found = string.Join(' ', names);
        string uses = string.Join(", ", names.Select((name, i) => $"{name} {string.Join(' ', names.Take(i))}"));

        Assert.AreEqual(string.Empty, Describe(Create(found, uses)));
    }

    /// <summary>Makes extensions that are found in an order. <c>A B ?C</c> says that A needs B and can also work with C. Those that share something all have a shared DLL of one name.</summary>
    private static ExtensionLinks Create(string found, string uses, string off = "", string sharing = "")
    {
        Dictionary<string, ExtensionUse[]> usesByName = uses.Split(", ").Select(static text => text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(static parts => parts[0], static parts => parts.Skip(1).Select(static use => new ExtensionUse("test." + use.TrimStart('?'), new Version(1, 0), use[0] == '?')).ToArray());

        FoundExtension[] extensions = [.. found.Split(' ').Select(name => new FoundExtension(name, new("test." + name, name, "1.0", string.Empty, string.Empty, name + ".dll")
        {
            Uses = usesByName.GetValueOrDefault(name, []),
            SharedFile = sharing.Split(' ').Contains(name) ? (name == "A" ? "Someone.Shared.dll" : "someone.shared.DLL") : null
        }, null))];

        return new ExtensionLinks(extensions, extension => extension.Name == off ? ExtensionState.TurnedOff : ExtensionState.TurnedOn);
    }

    private static string Describe(ExtensionLinks links)
    {
        IEnumerable<string> problems =
            from extension in links.GetGiversFirst().Select(static link => link.Extension).OrderBy(static extension => extension.Name)
            from problem in links.FindProblems(extension)
            select $"{extension.Name}: {string.Join(' ', problem.Extensions.Select(static other => other.Name))} {problem.Kind}";

        return string.Join("; ", problems);
    }
}
