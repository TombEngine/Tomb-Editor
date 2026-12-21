using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>
/// The sprites of a sprite sequence through the command host: <c>sprite.add</c>, <c>sprite.replace</c> and <c>sprite.remove</c> take image files and the indices of <c>sprites.list</c>, each
/// edit is one step of the history, and a bad index, path or image is refused before anything changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolSpriteCommandTests
{
    private static readonly WadObjectIdArgument s_sequence = new(WadObjectIdArgument.SpriteSequence, WadFixture.SpriteSequenceId);

    [TestMethod]
    public void SpritesAreAddedReplacedAndRemovedFromImageFiles_AndBadIndicesPathsAndImagesChangeNothing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var folder = Directory.CreateTempSubdirectory("WadToolSpriteCommandTests");

            try
            {
                host.Tool.DestinationWad = WadFixture.Create();
                host.Dialogs.Strict = true;
                host.Messages.Strict = true;

                string square = Path.Combine(folder.FullName, "square.png");
                string wide = Path.Combine(folder.FullName, "wide.png");
                string broken = Path.Combine(folder.FullName, "broken.png");

                WadFixture.GradientTexture(8, 8, 1).Image.SaveToFile(square);
                WadFixture.GradientTexture(12, 4, 2).Image.SaveToFile(wide);
                File.WriteAllText(broken, "not an image");

                var list = Read(Run(host, WadToolCommandIds.SpritesList, new ObjectArguments(s_sequence)));
                int steps = host.History.UndoDescriptions.Count;

                Assert.AreEqual(2, list.Sprites.Count);

                var added = Read(Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(s_sequence, [square, wide], list.Fingerprint)));

                CollectionAssert.AreEqual(new[] { 16, 32, 8, 12 }, added.Sprites.Select(static sprite => sprite.Width).ToArray());
                Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "The add is one step.");

                // The old list is stale now.
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.SpriteRemove, new RemoveSpritesArguments(s_sequence, [0], list.Fingerprint)).Outcome);

                var replaced = Read(Run(host, WadToolCommandIds.SpriteReplace, new ReplaceSpriteArguments(s_sequence, 0, wide, added.Fingerprint)));

                Assert.AreEqual(12, replaced.Sprites[0].Width);
                Assert.AreEqual(4, replaced.Sprites[0].Height);

                var removed = Read(Run(host, WadToolCommandIds.SpriteRemove, new RemoveSpritesArguments(s_sequence, [1, 3], replaced.Fingerprint)));

                CollectionAssert.AreEqual(new[] { 12, 8 }, removed.Sprites.Select(static sprite => sprite.Width).ToArray());
                Assert.AreEqual(steps + 3, host.History.UndoDescriptions.Count);

                // An index past the list, a missing file, a file that is no image and an object that is no sequence are refused, and nothing changes.
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteReplace, new ReplaceSpriteArguments(s_sequence, 2, square)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteRemove, new RemoveSpritesArguments(s_sequence, [5])).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(s_sequence, [Path.Combine(folder.FullName, "missing.png")])).Outcome);
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(s_sequence, [square, broken])).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(new(WadObjectIdArgument.Moveable, 35), [square])).Outcome);
                Assert.AreEqual(2, host.Tool.DestinationWad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites.Count);
                Assert.AreEqual(steps + 3, host.History.UndoDescriptions.Count);

                // The undo puts the sprites back.
                Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);
                Assert.AreEqual(4, host.Tool.DestinationWad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)].Sprites.Count);
                Assert.AreEqual(0, host.Dialogs.Calls);
                Assert.AreEqual(0, host.Messages.Calls);
            }
            finally
            {
                folder.Delete(true);
            }
        });
    }

    private static SpriteList Read(CommandRunResult result)
        => result.ReadValue<SpriteList>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
