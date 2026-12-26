using System.Text.Json;
using TombLib.LevelData.Analysis.Statistics;

namespace TombLib.Data.Tests.LevelData.Analysis.Statistics;

/// <summary>The ranges of the levels of a style: how they are made of numbers, where a number lies beside them, and their text.</summary>
[TestClass]
public class StyleNumbersTests
{
    [TestMethod]
    public void TheMiddleOfAnEvenCountIsBetweenTheTwoInTheMiddle()
    {
        Assert.AreEqual(new MeasureRange(1, 3.5, 9), MeasureRange.Of([9, 3, 1, 4]));
        Assert.AreEqual(new MeasureRange(1, 3, 9), MeasureRange.Of([9, 3, 1]));
    }

    [TestMethod]
    public void TheEndsOfARangeBelongToIt()
    {
        var range = new MeasureRange(2, 3, 5);

        CollectionAssert.AreEqual(
            new[] { RangePlace.Unknown, RangePlace.Below, RangePlace.Within, RangePlace.Within, RangePlace.Above },
            new double?[] { null, 1.9, 2, 5, 5.1 }.Select(range.PlaceOf).ToArray());
    }

    [TestMethod]
    public void TheTextReadsBackAsItWasWritten()
    {
        var numbers = new StyleNumbers(6, new Dictionary<LevelMeasure, MeasureRange> { [LevelMeasure.UsualRoom] = new(5, 5.5, 11) });
        StyleNumbers read = StyleNumbers.FromJson(numbers.ToJson());

        Assert.AreEqual((6, new MeasureRange(5, 5.5, 11)), (read.Levels, read.Ranges[LevelMeasure.UsualRoom]));
        StringAssert.Contains(numbers.ToJson(), "usualRoom");
        Assert.ThrowsException<JsonException>(() => StyleNumbers.FromJson("{}"));
    }
}
