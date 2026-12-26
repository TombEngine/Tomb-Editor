using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System.Text.Json;
using WadTool.Commands;

namespace WadTool.Tests.Commands;

/// <summary>The message of a run of the menus: a conversion that completed says what it changed, and the value of every other command, which has another shape, is not read.</summary>
[TestClass]
public class ConversionResultReporterTests
{
    private static readonly JsonElement s_twoChanged = JsonSerializer.SerializeToElement(new { changed = 2 });

    [TestMethod]
    [DataRow(WadToolCommandIds.LightingToNormals)]
    [DataRow(WadToolCommandIds.LightingToVertexColors)]
    [DataRow(WadToolCommandIds.UvToTiled)]
    [DataRow(WadToolCommandIds.UvToUvMapped)]
    [DataRow(WadToolCommandIds.TexturesConsolidate)]
    public void AConversionThatCompletedSaysWhatItChanged(string id)
        => StringAssert.Contains(ConversionResultReporter.MessageOf(id, new CommandRunResult(CommandRunOutcome.Completed, s_twoChanged)), "2");

    [TestMethod]
    public void TheValueOfAnotherCommandIsNotRead()
    {
        JsonElement opened = JsonSerializer.SerializeToElement(new { area = "destination", moveables = 130 });

        Assert.IsNull(ConversionResultReporter.MessageOf("wad.open", new CommandRunResult(CommandRunOutcome.Completed, opened)));
    }

    [TestMethod]
    public void AConversionThatDidNotCompleteSaysNothing()
        => Assert.IsNull(ConversionResultReporter.MessageOf(WadToolCommandIds.UvToTiled, new CommandRunResult(CommandRunOutcome.Failed, message: "It failed.")));
}
