using Nickelony.Toolkit.Commands;
using System.Text.RegularExpressions;
using TombEditor.Commands.LevelGuide;
using TombEditor.Composition;
using TombLib.AgentGuides;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>The guide on playing a level on the side: an agent reads it whole or one section at a time, and it carries every script that its steps name.</summary>
[TestClass]
public sealed class PlayTestGuideTests
{
    // The answers depend on no level, so there is no editor to give.
    private static readonly LevelGuideServices s_services = new(new EditorAccessor(static () => throw new InvalidOperationException("The play test guide needs no level.")));

    [TestMethod]
    public void TheGuideReadsWhole_OrOneSectionAtATime()
    {
        PlayTestGuideAnswer whole = s_services.ReadPlay(new LevelGuideArguments());

        StringAssert.StartsWith(whole.Text, "# Playing a level on the side\n");
        Assert.IsNull(whole.Section);
        CollectionAssert.AllItemsAreUnique(whole.Sections.Select(static section => section.Id).ToList());

        foreach (GuideSection section in whole.Sections)
            StringAssert.StartsWith(s_services.ReadPlay(new LevelGuideArguments(section.Id)).Text, "## " + section.Title + "\n");

        string refusal = Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadPlay(new LevelGuideArguments("no-such-section"))).Message;

        StringAssert.Contains(refusal, "the-scripts");
    }

    [TestMethod]
    public void TheSectionOfTheScriptsHoldsEveryFileThatTheGuideNames()
    {
        string scripts = PlayTestGuide.Embedded.FindSection("the-scripts")!;
        string[] files = [.. Regex.Matches(PlayTestGuide.Embedded.Whole, @"(?<![\w.])(?<name>[\w-]+\.(ps1|cs|lua))\b").Select(static match => match.Groups["name"].Value).Distinct().Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(new[] { "TestGame.cs", "TestSound.cs", "play-test.ps1", "robot.lua", "title.lua" }, files);

        foreach (string file in files)
            StringAssert.Matches(scripts, new Regex(@"^\*\*`" + Regex.Escape(file) + @"`\*\*\n\n```(powershell|csharp|lua)\n", RegexOptions.Multiline));
    }
}
