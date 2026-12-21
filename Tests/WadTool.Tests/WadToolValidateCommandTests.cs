using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>
/// <c>wad.validate</c> through the command host: it lists the problems of the destination wad against its game version in pages, for every object or the named ones, and changes
/// nothing; <c>wad.new</c> takes exactly one game version that it lists.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolValidateCommandTests
{
    [TestMethod]
    public void TheProblemsOfTheWadAreListedInPagesWithTheirPlace_AndTheWadIsNotChanged()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            // The vertex-colored meshes of the fixture have shiny faces, which the classic games ignore.
            var clean = Read(Run(host, new ValidateWadArguments()));

            Assert.AreEqual("destination", clean.Area);
            Assert.AreEqual("TR4", clean.GameVersion);
            Assert.AreEqual(6, clean.Objects);
            Assert.AreEqual((0, 4, 4), (clean.Errors, clean.Warnings, clean.Total));
            Assert.AreEqual(0, clean.Remaining);

            var first = clean.Problems[0];

            Assert.AreEqual(WadProblemKind.ShineOnVertexColors, first.Kind);
            Assert.AreEqual(WadProblemSeverity.Warning, first.Severity);
            Assert.AreEqual(new WadObjectIdArgument(WadObjectIdArgument.Moveable, 35), first.Id);
            Assert.AreEqual(2, first.Bone);
            CollectionAssert.AreEqual(new[] { 1, 2 }, first.Faces.ToArray());
            Assert.IsNull(first.Animation);

            int steps = host.History.UndoDescriptions.Count;
            host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations[0].NextAnimation = 9;

            var broken = Read(Run(host, new ValidateWadArguments(Offset: 0, Limit: 2)));

            Assert.AreEqual((1, 4, 5), (broken.Errors, broken.Warnings, broken.Total));
            Assert.AreEqual(2, broken.Problems.Count);
            Assert.AreEqual(3, broken.Remaining);
            Assert.AreEqual(WadProblemKind.NextAnimationMissing, broken.Problems[0].Kind);
            Assert.AreEqual(WadProblemSeverity.Error, broken.Problems[0].Severity);
            Assert.AreEqual(0, broken.Problems[0].Animation);

            var last = Read(Run(host, new ValidateWadArguments(Offset: 4)));

            Assert.AreEqual(1, last.Problems.Count);
            Assert.AreEqual(0, last.Remaining);
            Assert.AreEqual(broken.Fingerprint, last.Fingerprint, "Every page of one problem list answers the fingerprint of the whole list.");
            Assert.AreNotEqual(clean.Fingerprint, broken.Fingerprint, "A change of the problems changes the fingerprint, so a page of another list is told apart.");
            Assert.AreEqual(new WadObjectIdArgument(WadObjectIdArgument.Static, 5), last.Problems[0].Id);

            var named = Read(Run(host, new ValidateWadArguments(Ids: [new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 5)])));

            Assert.AreEqual(1, named.Objects);
            Assert.AreEqual(1, named.Total);

            // A page past the limits and an object that the wad does not have are refused; the check changes nothing.
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunOutcome(host, new ValidateWadArguments(Limit: 0)));
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunOutcome(host, new ValidateWadArguments(Limit: 501)));
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunOutcome(host, new ValidateWadArguments(Offset: -1)));
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunOutcome(host, new ValidateWadArguments(Ids: [new(WadObjectIdArgument.Static, 99)])));
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunOutcome(host, new ValidateWadArguments(Area: "elsewhere")));
            Assert.AreEqual(steps, host.History.UndoDescriptions.Count);
            Assert.AreEqual(9, host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations[0].NextAnimation);
        });
    }

    [TestMethod]
    public void ANewWadTakesOneListedGameVersion_NotANumberAListOrAnEngineOfAGame()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            foreach (string version in new[] { "TR1,TR2", "4", "TRNG", "TR3X" })
            {
                var refused = WadToolCommandTests.Run(host, WadToolCommandIds.WadNew, new NewWadArguments(version, DiscardUnsavedChanges: true));

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, version);
                StringAssert.Contains(refused.Message, "TR1, TR2, TR3, TR4, TR5, TombEngine");
            }

            Assert.AreEqual(CommandRunOutcome.Completed, WadToolCommandTests.Run(host, WadToolCommandIds.WadNew, new NewWadArguments(" tr5 ", DiscardUnsavedChanges: true)).Outcome);
            Assert.AreEqual(TRVersion.Game.TR5, host.Wads.Destination.GameVersion);
        });
    }

    private static CommandRunResult Run(WadToolTestHost host, ValidateWadArguments arguments)
        => WadToolCommandTests.Run(host, WadToolCommandIds.WadValidate, arguments);

    private static CommandRunOutcome RunOutcome(WadToolTestHost host, ValidateWadArguments arguments)
        => Run(host, arguments).Outcome;

    private static WadValidationResult Read(CommandRunResult result)
        => result.ReadValue<WadValidationResult>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
}
