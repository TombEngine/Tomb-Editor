using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TombEditor.Commands.LevelGuide;
using TombEditor.Composition;
using TombLib.AgentGuides;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Tests.Commands.LevelGuide;

/// <summary>
/// The guides on how the levels of a game are designed: the list says when each is meant, and an agent reads one whole or one section at a time.
/// </summary>
[TestClass]
public sealed class DesignGuidesTests
{
    // The answers depend on no level, so there is no editor to give.
    private static readonly LevelGuideServices s_services = new(new EditorAccessor(static () => throw new InvalidOperationException("A design guide needs no level.")));

    [TestMethod]
    public void TheListSaysWhenAGuideIsMeant_AndHandsOverNoText()
    {
        DesignGuideAnswer answer = s_services.ReadDesign(new DesignGuideArguments());

        Assert.IsNull(answer.Text);
        Assert.AreEqual(0, answer.Sections.Count);

        DesignGuideInfo guide = answer.Guides.Single();

        Assert.AreEqual("tomb-raider-4", guide.Id);
        StringAssert.StartsWith(guide.Title, "Tomb Raider 4");
        StringAssert.StartsWith(guide.Use, "Use this guide only when the user asks");
        Assert.IsFalse(guide.Use.Contains('\n'));
    }

    [TestMethod]
    public void AGuideReadsWhole_OrOneSectionAtATime()
    {
        DesignGuideAnswer whole = s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4"));

        StringAssert.StartsWith(whole.Text, "# Tomb Raider 4");
        CollectionAssert.AllItemsAreUnique(whole.Sections.Select(static section => section.Id).ToList());

        foreach (GuideSection section in whole.Sections)
            StringAssert.StartsWith(s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4", section.Id)).Text, "## " + section.Title + "\n");
    }

    [TestMethod]
    public void WhatIsMissingIsRefused_WithWhatThereIs()
    {
        string noGuide = Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadDesign(new DesignGuideArguments("tomb-raider-2"))).Message;
        string noSection = Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4", "vehicles"))).Message;

        StringAssert.Contains(noGuide, "tomb-raider-4");
        StringAssert.Contains(noSection, "jumps");
        Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadDesign(new DesignGuideArguments(Section: "jumps")));
        Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadDesign(new DesignGuideArguments(Reference: true)));
    }

    [TestMethod]
    public void TheReferenceIsReadOnlyWhenItIsAskedFor()
    {
        DesignGuideAnswer guide = s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4"));
        DesignGuideAnswer reference = s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4", Reference: true));

        Assert.IsTrue(guide.Guides.Single().HasReference);
        Assert.AreEqual((false, true), (guide.Reference, reference.Reference));
        StringAssert.Contains(guide.Text, "`reference`", "The guide says that there is a reference.");
        StringAssert.StartsWith(reference.Text, "# Reference");
        CollectionAssert.AllItemsAreUnique(reference.Sections.Select(static section => section.Id).ToList());
        StringAssert.StartsWith(s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4", "enemies", Reference: true)).Text, "## Enemies\n");
        Assert.ThrowsException<CommandInvalidArgumentsException>(static () => s_services.ReadDesign(new DesignGuideArguments("tomb-raider-4", "jumps", Reference: true)));
    }

    [TestMethod]
    public void TheGuideOfTombRaider4_LeavesTheTitleLevelOut()
        => Assert.IsFalse(DesignGuides.Find("tomb-raider-4")!.Whole.Contains("Title", StringComparison.Ordinal));

    [TestMethod]
    public void TheTableOfAGuideHoldsTheNumbersThatLevelStyleAnswers()
    {
        foreach (DesignGuideInfo guide in DesignGuides.List)
        {
            if (DesignGuides.FindNumbers(guide.Id) is not { } numbers)
                continue;

            string[] rows = [.. DesignGuides.Find(guide.Id)!.Whole.Split('\n').Where(static line => line.StartsWith("| `", StringComparison.Ordinal))];

            Assert.AreEqual(Enum.GetValues<LevelMeasure>().Length, numbers.Ranges.Count, "Every number of level.style has a range.");
            Assert.AreEqual(numbers.Ranges.Count, rows.Length);

            foreach ((LevelMeasure measure, MeasureRange range) in numbers.Ranges)
            {
                string name = JsonNamingPolicy.CamelCase.ConvertName(measure.ToString());
                string row = rows.Single(line => line.StartsWith($"| `{name}` |", StringComparison.Ordinal));

                StringAssert.EndsWith(row, FormattableString.Invariant($"| {range.Lowest} | {range.Middle} | {range.Highest} |"));
            }
        }

        Assert.IsNotNull(DesignGuides.FindNumbers("tomb-raider-4"));
        Assert.IsNull(DesignGuides.FindNumbers("tomb-raider-2"));
    }
}
