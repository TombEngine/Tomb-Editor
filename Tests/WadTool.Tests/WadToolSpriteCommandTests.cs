using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using TestSupport;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>
/// The sprites of a sprite sequence through the command host: <c>sprite.add</c>, <c>sprite.replace</c>, <c>sprite.remove</c> and <c>sprite.align</c> take image files, alignments and the
/// indices of <c>sprites.list</c>, each edit is one step of the history, and a bad index, path, image or alignment is refused before anything changes.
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

    [TestMethod]
    public void TheAlignmentOfASpriteIsGivenOnAddAndReplace_AndRecalculatedAsOneStep_AndAnAlignmentThatTheEditorDoesNotOfferIsRefused()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var folder = Directory.CreateTempSubdirectory("WadToolSpriteCommandTests");

            try
            {
                host.Tool.DestinationWad = WadFixture.Create();

                string square = Path.Combine(folder.FullName, "square.png");
                string wide = Path.Combine(folder.FullName, "wide.png");

                WadFixture.GradientTexture(8, 8, 1).Image.SaveToFile(square);
                WadFixture.GradientTexture(12, 4, 2).Image.SaveToFile(wide);

                var added = Read(Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(s_sequence, [square], Horizontal: WadSprite.HorizontalAlignment.Left, Vertical: WadSprite.VerticalAlignment.Top, Scale: 2.0f)));

                Assert.AreEqual((0, 0, 16, 16), Rectangle(added.Sprites[2]), "The image hangs right and down from the point, two units to a pixel.");

                var replaced = Read(Run(host, WadToolCommandIds.SpriteReplace, new ReplaceSpriteArguments(s_sequence, 0, wide, added.Fingerprint)));

                Assert.AreEqual((-30, -20, 30, 0), Rectangle(replaced.Sprites[0]), "Left out, the alignment is the one of a sprite that the editor adds: centered, standing on the point, five units to a pixel.");

                int steps = host.History.UndoDescriptions.Count;
                var aligned = Read(Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0, 2, 2], 1.0f, WadSprite.HorizontalAlignment.Right, WadSprite.VerticalAlignment.Center, replaced.Fingerprint)));

                Assert.AreEqual((-12, -2, 0, 2), Rectangle(aligned.Sprites[0]));
                Assert.AreEqual((-8, -4, 0, 4), Rectangle(aligned.Sprites[2]));
                Assert.AreEqual(Rectangle(replaced.Sprites[1]), Rectangle(aligned.Sprites[1]), "A sprite that is not named keeps its alignment.");
                Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "The alignment of several sprites is one step.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0], 1.0f, WadSprite.HorizontalAlignment.Right, WadSprite.VerticalAlignment.Center)).Outcome);
                Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "An alignment that the sprite has already is no step.");

                // A side, an edge or a scale that the sprite editor does not offer, and an index past the list, are refused, and nothing changes.
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunWith(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0], 1.0f), "horizontal", "middle").Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunWith(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0], 1.0f), "vertical", "2").Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0], 0.0f)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0], 101.0f)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [], 1.0f)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAlign, new AlignSpritesArguments(s_sequence, [0, 9], 1.0f)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.SpriteAdd, new AddSpritesArguments(s_sequence, [square], Scale: 0.05f)).Outcome);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunWith(host, WadToolCommandIds.SpriteReplace, new ReplaceSpriteArguments(s_sequence, 0, square), "horizontal", "top").Outcome);
                Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count);
                Assert.AreEqual(3, Sequence(host).Sprites.Count);

                Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);
                Assert.AreEqual((-30, -20, 30, 0), Rectangle(Sequence(host).Sprites[0]), "The undo puts the alignment back.");
            }
            finally
            {
                folder.Delete(true);
            }
        });
    }

    private static WadSpriteSequence Sequence(WadToolTestHost host)
        => host.Tool.DestinationWad.SpriteSequences[new WadSpriteSequenceId(WadFixture.SpriteSequenceId)];

    private static (int Left, int Top, int Right, int Bottom) Rectangle(SpriteSummary sprite)
        => (sprite.Left, sprite.Top, sprite.Right, sprite.Bottom);

    private static (int Left, int Top, int Right, int Bottom) Rectangle(WadSprite sprite)
        => (sprite.Alignment.X0, sprite.Alignment.Y0, sprite.Alignment.X1, sprite.Alignment.Y1);

    private static SpriteList Read(CommandRunResult result)
        => result.ReadValue<SpriteList>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);

    // The arguments as an agent sends them, with one value that the record cannot hold.
    private static CommandRunResult RunWith<TArguments>(WadToolTestHost host, string id, TArguments arguments, string name, string value)
    {
        var json = (CommandRunRequest.Create(id, arguments).Arguments is { } element ? JsonObject.Create(element) : null) ?? throw new AssertFailedException("The arguments are no object.");

        json[name] = value;

        return WadToolCommandTests.RunJson(host, id, json.ToJsonString());
    }
}
