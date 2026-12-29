using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.Data.Tests.LevelData.Analysis;

/// <summary>The texts of the level checks: how they are written with their values and in another language, and that the English language file has every one of them, and that their keys stay.</summary>
[TestClass]
public sealed class FindingTextTests
{
    private static readonly FindingFormat s_outer = new("Test.Outer", "The {0} has {1} holes.");
    private static readonly FindingFormat s_inner = new("Test.Inner", "wall {0}");

    [TestMethod]
    public void ATextIsWrittenInEnglish_AndInALanguageTogetherWithTheTextsInIt()
    {
        FindingText text = s_outer.With(s_inner.With(3), 2.5f);
        var german = new Dictionary<string, string> { ["Test.Outer"] = "{1} Loecher hat die {0}.", ["Test.Inner"] = "Wand {0}" };

        Assert.AreEqual("The wall 3 has 2.5 holes.", text.ToString());
        Assert.AreEqual("2.5 Loecher hat die Wand 3.", text.ToString(german.GetValueOrDefault));

        german.Remove("Test.Inner");
        Assert.AreEqual("2.5 Loecher hat die wall 3.", text.ToString(german.GetValueOrDefault), "A text without a translation stays English.");
    }

    [TestMethod]
    public void APlainStringIsATextInEveryLanguage_WithItsBracesAsTheyAre()
    {
        FindingText text = "Set {0} of 100%";

        Assert.IsNull(text.Format);
        Assert.AreEqual("Set {0} of 100%", text.ToString(static _ => "something else"));
    }

    [TestMethod]
    public void ALongListNamesItsFirstThingsAndCountsTheRest()
    {
        Assert.AreEqual("a, b", FindingText.List(["a", "b"], maxItems: 2).ToString());
        Assert.AreEqual("a, b and 3 more", FindingText.List(["a", "b", "c", "d", "e"], maxItems: 2).ToString());
        Assert.AreEqual("a; b", FindingText.List(["a", "b"], separator: "; ").ToString());
    }

    [TestMethod]
    public void AValueIsWrittenDownWhenTheTextIsMade()
    {
        var room = new Room(new Level(), 3, 3, System.Numerics.Vector3.One, "Before");
        FindingText text = s_inner.With(room);
        string before = text.ToString();

        room.Name = "After";

        Assert.AreEqual(before, text.ToString(), "A finding says what was found, also after the level was changed.");
    }

    [TestMethod]
    public void EveryFaceOfASectorHasANameOfItsOwn()
    {
        SectorFace[] faces = [.. Enum.GetValues<SectorFace>().Where(static face => face is not SectorFace.Count && !face.IsReverseDiagonal())];

        Assert.AreEqual(faces.Length, faces.Select(static face => PlaceTexts.Face(face).ToString()).Distinct().Count());
        Assert.AreEqual("lower part of the north wall", PlaceTexts.Face(SectorFace.Wall_PositiveZ_QA).ToString());
        Assert.AreEqual("floor subdivision 2 of the east wall", PlaceTexts.Face(SectorFace.Wall_PositiveX_Floor2).ToString());
        Assert.AreEqual("ceiling subdivision 9 of the diagonal wall", PlaceTexts.Face(SectorFace.Wall_Diagonal_Ceiling9).ToString());
        Assert.AreEqual("second triangle of the ceiling", PlaceTexts.Face(SectorFace.Ceiling_Triangle2).ToString());
    }

    [TestMethod]
    public void TheEnglishLanguageFileHasTheTextsOfTheChecks()
    {
        Dictionary<string, string> formats = Formats().ToDictionary(static format => format.Key, static format => format.English);
        Dictionary<string, string> texts = EnglishTexts();

        Assert.IsTrue(formats.Count > 100, $"Only {formats.Count} texts were found.");
        CollectionAssert.AreEqual(Lines(formats), Lines(texts), "The section LevelChecks of TombEditor.json and the FindingFormat fields have the same keys and texts.");
    }

    // A level keeps the kinds of the messages that its builder ignores, so a renamed one would come back in every level.
    [TestMethod]
    public void TheIdsOfTheMessagesStayTheSame()
    {
        string folder = Path.Combine(RepositoryLocator.FindRoot(), "Tests", "TombLib.Data.Tests", "LevelData", "Analysis", "Goldens");
        FindingFormat[] formats = [.. Formats().DistinctBy(static format => format.Key)];
        IEnumerable<string> kinds = formats.GroupBy(static format => format.Kind).OrderBy(static kind => kind.Key, StringComparer.Ordinal)
            .Select(static kind => string.Join(" + ", kind.Select(static format => format.Key).Where(key => key != kind.Key).Order(StringComparer.Ordinal).Prepend(kind.Key)));

        Assert.IsTrue(formats.All(format => formats.Any(other => other.Key == format.Kind && other.Kind == other.Key)), "The kind of a text is the key of one that has it for its own.");
        Golden.Verify(folder, "FindingIds",
            "# The first key of a line is the id of the kind, by which a message is ignored; the others are texts of the same kind. A released id never changes and is never given to another kind.\n"
            + string.Join('\n', kinds) + '\n');
    }

    private static string[] Lines(Dictionary<string, string> texts)
        => [.. texts.Select(static entry => entry.Key + ": " + entry.Value).Order(StringComparer.Ordinal)];

    // The names and the descriptions of the checks are no fields.
    private static IEnumerable<FindingFormat> Formats()
    {
        IEnumerable<FindingFormat> fields = typeof(LevelChecks).Assembly.GetTypes()
            .SelectMany(static type => type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(static field => field.FieldType == typeof(FindingFormat))
            .Select(static field => (FindingFormat)field.GetValue(null)!);

        return fields.Concat(LevelChecks.All.SelectMany(static check => new[] { check.Name, check.Description }).Select(static text => text.Format).OfType<FindingFormat>());
    }

    private static Dictionary<string, string> EnglishTexts()
    {
        string path = Path.Combine(RepositoryLocator.FindRoot(), "TombLib", "TombLib.WPF", "Resources", "Localization", "EN", "TombEditor.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

        return document.RootElement.GetProperty("LevelChecks").EnumerateObject()
            .SelectMany(static section => section.Value.ValueKind == JsonValueKind.String
                ? [(Key: section.Name, Text: section.Value.GetString()!)]
                : section.Value.EnumerateObject().Select(entry => (Key: section.Name + "." + entry.Name, Text: entry.Value.GetString()!)))
            .ToDictionary(static entry => entry.Key, static entry => entry.Text);
    }
}
