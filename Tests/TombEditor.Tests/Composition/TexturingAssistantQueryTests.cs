using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The texturing assistant through the real host: the texts of its two queries, the tile size found in a loaded page, a floor turned against its neighbors that the check finds with
/// the fix as a texture for <c>textures.apply-faces</c> while it changes nothing, and the refusals of arguments that name nothing.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TexturingAssistantQueryTests
{
    private const int FloorRow = 8;

    private static readonly GroupCommandRow[] s_rows =
    [
        new(TexturingAssistantCommandIds.Tiles, CommandKind.Query, "TexturingAssistant.Tiles"),
        new(TexturingAssistantCommandIds.Check, CommandKind.Query, "TexturingAssistant.Check")
    ];

    private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "te-texturing-assistant-" + Guid.NewGuid().ToString("N"));

    [ClassCleanup]
    public static void DeleteFiles()
    {
        if (Directory.Exists(s_folder))
            Directory.Delete(s_folder, recursive: true);
    }

    [TestMethod]
    public void TheQueriesHaveTheirKindsAndEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<TexturingAssistantCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheTileSizeOfALoadedPageIsFoundInThePicture_WithTheFingerprintOfTheTextureList()
    {
        string path = Save("tiles.png", TexturePictures.ColoredTiles(256, 128, 64));

        (TextureTilesResult tiles, string fingerprint) = WithFixture(workspace =>
        {
            int texture = Load(workspace, path);

            return (Run<TextureTilesResult>(workspace, TexturingAssistantCommandIds.Tiles, "{\"texture\": " + texture + "}"), TextureListFingerprint(workspace));
        });

        Assert.AreEqual((64, TileSizeSource.Detected), (tiles.TileSize, tiles.TileSizeSource));
        Assert.AreEqual((4, 2, 8, 8, 0), (tiles.Columns, tiles.Rows, tiles.TileCount, tiles.Tiles.Count, tiles.Remaining));
        Assert.AreEqual((8, 0), (tiles.Total, tiles.Offset));
        Assert.AreEqual(new TextureRect(64.0f, 64.0f, 128.0f, 128.0f), tiles.Tiles[5].Area);
        Assert.IsTrue(tiles.Tiles.All(static tile => tile.Joins is not null));
        Assert.AreEqual(fingerprint, tiles.Fingerprint);
    }

    [TestMethod]
    public void TilesArePagedWithOffsetAndLimit_AndAListOfTilesAnswersOffsetZero()
    {
        string path = Save("paged.png", TexturePictures.ColoredTiles(256, 128, 64));

        (TextureTilesResult page, TextureTilesResult listed) = WithFixture(workspace =>
        {
            int texture = Load(workspace, path);
            string start = "{\"texture\": " + texture + ", \"tileSize\": 64, \"joins\": false";

            return (Run<TextureTilesResult>(workspace, TexturingAssistantCommandIds.Tiles, start + ", \"offset\": 2, \"limit\": 3}"),
                Run<TextureTilesResult>(workspace, TexturingAssistantCommandIds.Tiles, start + ", \"tiles\": [5, 1], \"offset\": 4}"));
        });

        Assert.AreEqual((8, 2, 3), (page.Total, page.Offset, page.Remaining));
        CollectionAssert.AreEqual(new[] { 2, 3, 4 }, page.Tiles.Select(static tile => tile.Index).ToArray());
        Assert.AreEqual((8, 0, 0), (listed.Total, listed.Offset, listed.Remaining));
        CollectionAssert.AreEqual(new[] { 5, 1 }, listed.Tiles.Select(static tile => tile.Index).ToArray());
    }

    [TestMethod]
    public void ACheckFindsAFloorTurnedAgainstItsNeighbors_WithTheTileAsTheFix_AndChangesNothing()
    {
        string path = Save("pattern.png", TexturePictures.Patterned(64, 64, 64));

        (TextureCheckResult first, TextureCheckResult second, int steps, int texture) = WithFixture(workspace =>
        {
            int index = Load(workspace, path);
            string tile = "{\"texture\": " + index + ", \"tile\": 0";

            _ = Run<TexturingResult>(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [" + Floors(1, 5) + "], \"texture\": " + tile + "}, \"uvMode\": \"raw\"}");
            _ = Run<TexturingResult>(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [" + Floors(3, 3) + "], \"texture\": " + tile + ", \"quarterTurns\": 1}, \"uvMode\": \"raw\"}");

            // The second triangle of a flat floor is no face of its own, so what it stores is not checked.
            _ = Run<TexturingResult>(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [" + Floors(1, 5).Replace("\"floor\"", "\"floor_Triangle2\"", StringComparison.Ordinal) + "], \"texture\": " + tile + ", \"quarterTurns\": 3}, \"uvMode\": \"raw\"}");

            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;
            const string Arguments = "{\"rooms\": [0], \"area\": {\"x0\": 1, \"z0\": 8, \"x1\": 5, \"z1\": 8}, \"kinds\": [\"turned\"]}";
            TextureCheckResult check = Run<TextureCheckResult>(workspace, TexturingAssistantCommandIds.Check, Arguments);
            TextureCheckResult again = Run<TextureCheckResult>(workspace, TexturingAssistantCommandIds.Check, Arguments);

            return (check, again, workspace.Undo.Bridge.History.UndoDescriptions.Count - before, index);
        });

        TextureFindingInfo finding = first.Findings.Single();

        Assert.AreEqual(TextureFindingKind.Turned, finding.Kind);
        Assert.AreEqual(new TextureFaceRef(0, 3, FloorRow, SectorFace.Floor), finding.Face);
        Assert.AreEqual(2, finding.Neighbors.Count);
        Assert.AreEqual(new SuggestedTexture(texture, new TextureRect(0.0f, 0.0f, 64.0f, 64.0f), 0, false), finding.Fix?.Apply);
        Assert.AreEqual(0, steps, "A check only reads the level.");
        Assert.AreEqual(first.Fingerprint, second.Fingerprint);
    }

    [TestMethod]
    public void TheQueriesRefuseATextureARoomAnAreaOfSeveralRoomsAndRatiosThatDoNotExist()
    {
        CommandRunOutcome[] outcomes = WithFixture(static workspace => new[]
        {
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Tiles, "{\"texture\": 99}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Tiles, "{\"texture\": 0, \"tiles\": [1000]}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Check, "{\"rooms\": [99]}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Check, "{\"rooms\": [0, 1], \"area\": {\"x0\": 1, \"z0\": 1, \"x1\": 2, \"z1\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Check, "{\"stretchRatio\": 1.0}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TexturingAssistantCommandIds.Check, "{\"kinds\": []}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 6).ToArray(), outcomes);
    }

    // The floor faces of the sectors from x0 to x1 on the floor row of the hall, as a JSON list of face addresses.
    private static string Floors(int x0, int x1)
        => string.Join(", ", Enumerable.Range(x0, x1 - x0 + 1).Select(static x => "{\"x\": " + x + ", \"z\": " + FloorRow + ", \"face\": \"floor\"}"));

    private static int Load(Workspace workspace, string path)
    {
        LoadTexturesResult loaded = Run<LoadTexturesResult>(workspace, TexturingCommandIds.Load, "{\"paths\": [" + JsonSerializer.Serialize(path) + "]}");

        return loaded.Loaded.Single().Index;
    }

    private static string Save(string name, ImageC image)
    {
        Directory.CreateDirectory(s_folder);

        string path = Path.Combine(s_folder, Guid.NewGuid().ToString("N") + "-" + name);

        image.SaveToFile(path);
        return path;
    }

    private static string TextureListFingerprint(Workspace workspace)
        => Run<TextureListResult>(workspace, LevelInfoCommandIds.ListTextures, null).Fingerprint;

    private static T Run<T>(Workspace workspace, string id, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

        return run.ReadValue<T>()!;
    }

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
