using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Texturing command group: the claim of the Textures commands, the table of the cores, the pictures that the previews attach, the faces that a rule textures and the one undo step of a run, the refusals of the engine and
/// of a stale fingerprint, and one completing run of each core for the tests of the list of an agent.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TexturingCommandTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(TexturingCommandIds.Preview, CommandKind.Query, "Texturing.Preview"),
        new(TexturingCommandIds.Sheet, CommandKind.Query, "Texturing.Sheet"),
        new(TexturingCommandIds.GetTileMaps, CommandKind.Query, "Texturing.GetTileMaps"),
        new(TexturingCommandIds.Apply, CommandKind.Action, "Texturing.Apply"),
        new(TexturingCommandIds.ApplyFaces, CommandKind.Action, "Texturing.ApplyFaces"),
        new(TexturingCommandIds.Clear, CommandKind.Action, "Texturing.Clear"),
        new(TexturingCommandIds.CopyRoom, CommandKind.Action, "Texturing.CopyRoom"),
        new(TexturingCommandIds.Load, CommandKind.Action, "Texturing.Load"),
        new(TexturingCommandIds.Remove, CommandKind.Action, "Texturing.Remove"),
        new(TexturingCommandIds.Replace, CommandKind.Action, "Texturing.Replace"),
        new(TexturingCommandIds.AddAnimatedSet, CommandKind.Action, "Texturing.AddAnimatedSet"),
        new(TexturingCommandIds.EditAnimatedSet, CommandKind.Action, "Texturing.EditAnimatedSet"),
        new(TexturingCommandIds.RemoveAnimatedSet, CommandKind.Action, "Texturing.RemoveAnimatedSet"),
        new(TexturingCommandIds.SetFootstep, CommandKind.Action, "Texturing.SetFootstep"),
        new(TexturingCommandIds.SetBump, CommandKind.Action, "Texturing.SetBump")
    ];

    private static readonly string[] s_portalOpacityCommands = ["ToggleNoOpacity", "ToggleOpacity", "ToggleOpacity2"];

    private static readonly Lazy<string> s_loadableTexture = new(CreateLoadableTexture);

    [TestMethod]
    public void TheCoresOfTheGroupHaveTheirKindsAndEnglishTexts()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
        });
    }

    [TestMethod]
    public void TheGroupClaimsTheTexturesCommands_AndLeavesThePortalOpacityToTheSectorsGroup()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            string[] expected = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Textures).Select(static command => command.Name).Except(s_portalOpacityCommands)];
            string[] claimedBySectors = [.. rig.Services.GetServices<ICommandGroup>().OfType<SectorsCommandContributor>().Single().ClaimedIds];

            Assert.IsTrue(expected.Length > 20, "The group holds the whole Textures section of the menu and the keys.");
            InteractiveClaim.Verify<TexturingCommandContributor>(rig, expected);

            foreach (string id in s_portalOpacityCommands)
            {
                CollectionAssert.Contains(claimedBySectors, id, id + " changes the selected portal, beside the toggle of its classic mirror.");
                Assert.AreEqual(CommandType.Textures, CommandHandler.GetCommand(id).Type, id);
            }
        });
    }

    [TestMethod]
    public void ThePreviewAndTheSheetAttachOnePngEach_NamedInTheAnswer()
    {
        (CommandRunResult preview, CommandRunResult sheet, string fingerprint) = WithFixture(static workspace => (
            HostRuns.Run(workspace, TexturingCommandIds.Preview, "{\"texture\": 0, \"tile\": 5, \"size\": 128}", asAgent: true),
            HostRuns.Run(workspace, TexturingCommandIds.Sheet, "{\"texture\": 0, \"cellSize\": 32}", asAgent: true),
            Fingerprint(workspace)));

        Assert.AreEqual(CommandRunOutcome.Completed, preview.Outcome, preview.Message);
        Assert.AreEqual(CommandRunOutcome.Completed, sheet.Outcome, sheet.Message);

        TexturePreviewResult tile = preview.ReadValue<TexturePreviewResult>()!;
        TextureSheetResult page = sheet.ReadValue<TextureSheetResult>()!;

        Assert.AreEqual(new TextureRect(64.0f, 64.0f, 128.0f, 128.0f), tile.Area, "Tile 5 of a texture of 4 by 4 tiles is the second of the second row.");
        Assert.AreEqual((128, 128), (tile.Width, tile.Height));
        Assert.IsTrue(tile.Blank, "The texture of the fixture is empty.");
        Assert.AreEqual(tile.Image, preview.Attachments.Single().Name);
        Assert.AreEqual("image/png", preview.Attachments.Single().MediaType);

        Assert.AreEqual((4, 4, 1, 16), (page.TextureColumns, page.TextureRows, page.PageCount, page.Tiles.Count));
        Assert.AreEqual(page.Image, sheet.Attachments.Single().Name);
        Assert.AreEqual((fingerprint, fingerprint), (tile.Fingerprint, page.Fingerprint), "Both answer the fingerprint of textures.list, which textures.remove and the animatedSets commands check.");
    }

    [TestMethod]
    public void ALoadedTextureKeepsAPathRelativeToTheLevelFolder_AsTheLoadDialogStoresIt()
    {
        string folder = Path.GetDirectoryName(s_loadableTexture.Value) ?? string.Empty;
        string stored = WithFixture(workspace =>
        {
            workspace.Level.Settings.LevelFilePath = Path.Combine(folder, "level.prj2");

            CommandRunResult run = HostRuns.Run(workspace, TexturingCommandIds.Load, "{\"paths\": [\"loadable.png\"]}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
            return workspace.Level.Settings.Textures[^1].Path;
        });

        Assert.AreEqual(LevelSettings.VariableCreate(VariableType.LevelDirectory) + Path.DirectorySeparatorChar + "loadable.png", stored, "The level still finds the texture when its folder moves.");
    }

    [TestMethod]
    public void ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack()
    {
        WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            TextureArea before = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);
            TextureArea ceiling = hall.Sectors[6, 6].GetFaceTexture(SectorFace.Ceiling);
            CommandRunResult run = HostRuns.Run(workspace, TexturingCommandIds.Apply, "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\"]}, \"texture\": {\"texture\": 0, \"tile\": 1}}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            TexturingResult result = run.ReadValue<TexturingResult>()!;
            TextureArea after = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);

            Assert.IsTrue(result.FacesChanged > 0 && result.FacesChanged <= result.FacesMatched);
            Assert.AreEqual(new TextureRect(64.0f, 0.0f, 128.0f, 64.0f), ToRect(after.GetRect()), "The floor shows tile 1.");
            Assert.AreEqual(ceiling, hall.Sectors[6, 6].GetFaceTexture(SectorFace.Ceiling), "The rule took no ceiling.");

            workspace.Undo.Undo();

            Assert.AreEqual(before, hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor), "One undo step takes the whole run back.");
            return 0;
        });
    }

    [TestMethod]
    public void ApplyNamesTheSectorsWhoseUnlikeTrianglesGotTheSameTexture_AndTheHalfFilterTexturesThemApart()
    {
        WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            CommandRunResult all = HostRuns.Run(workspace, TexturingCommandIds.Apply, "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\"]}, \"texture\": {\"texture\": 0, \"tile\": 1}}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, all.Outcome, all.Message);

            // One half of the floor at (3, 2) rises to a corner and the other is flat.
            AlikeTriangles slope = all.ReadValue<TexturingResult>()!.AlikeTriangles![0];

            Assert.AreEqual((3, 2, TriangleDifference.Slope), (slope.X, slope.Z, slope.Triangles.Difference));

            CommandRunResult top = HostRuns.Run(workspace, TexturingCommandIds.Apply, "{\"room\": 0, \"area\": {\"x0\": 3, \"z0\": 2, \"x1\": 3, \"z1\": 2}, \"faces\": {\"surfaces\": [\"floor\"], \"half\": \"higher\"}, \"texture\": {\"texture\": 0, \"tile\": 2}}", asAgent: true);
            TexturingResult answer = top.ReadValue<TexturingResult>()!;

            Assert.AreEqual((1, 1), (answer.FacesMatched, answer.FacesChanged));
            Assert.IsNull(answer.AlikeTriangles, "Only one half took the texture.");
            Assert.AreEqual(answer.Changed[0].Face, slope.Triangles.Higher);

            CommandRunResult read = HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 0, \"area\": {\"x0\": 3, \"z0\": 2, \"x1\": 4, \"z1\": 2}}", asAgent: true);
            IReadOnlyList<SectorInfo> sectors = read.ReadValue<SectorsResult>()!.Sectors;

            Assert.AreEqual(slope.Triangles, sectors[0].FloorTriangles);
            Assert.IsNull(sectors[0].CeilingTriangles);
            Assert.IsNull(sectors[1].FloorTriangles, "A level floor has two triangles that are alike.");
            Assert.AreEqual(hall.Sectors[3, 2].Floor.Max, new[] { slope.Triangles.First, slope.Triangles.Second }.Max(static triangle => triangle.Highest));
            return 0;
        });
    }

    [TestMethod]
    public void TheFacePastTheCrossingOfAStepIsAppliedReplacedReadAndClearedLikeAnyWall()
    {
        WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            Sector sector = hall.Sectors[2, 2];
            int height = sector.Floor.XnZn;

            sector.Floor.DiagonalSplit = DiagonalSplit.XnZn;
            sector.Floor.SetStepDiagonal(height - Level.FullClickHeight, height + Level.FullClickHeight);
            hall.BuildGeometry();

            CommandRunResult apply = HostRuns.Run(workspace, TexturingCommandIds.ApplyFaces,
                "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"wall_Diagonal_QA_Reverse\"}], \"texture\": {\"texture\": 0, \"tile\": 1}}", asAgent: true);
            Assert.AreEqual(CommandRunOutcome.Completed, apply.Outcome, apply.Message);
            Assert.AreEqual(new TextureRect(64.0f, 0.0f, 128.0f, 64.0f), Face().Area);
            Assert.IsTrue(Face().Drawn);

            CommandRunResult replace = HostRuns.Run(workspace, TexturingCommandIds.Replace, "{\"from\": {\"texture\": 0, \"tile\": 1}, \"to\": {\"texture\": 0, \"tile\": 2}, \"rooms\": [0]}", asAgent: true);
            Assert.AreEqual(CommandRunOutcome.Completed, replace.Outcome, replace.Message);
            Assert.AreEqual(new TextureRect(128.0f, 0.0f, 192.0f, 64.0f), Face().Area);

            CommandRunResult clear = HostRuns.Run(workspace, TexturingCommandIds.Clear, "{\"room\": 0, \"faces\": {\"surfaces\": [\"wall\"]}}", asAgent: true);
            Assert.AreEqual(CommandRunOutcome.Completed, clear.Outcome, clear.Message);
            Assert.IsNull(sector.GetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse).Texture);

            return 0;

            FaceTexture Face() => HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}, \"faces\": true}", asAgent: true)
                .ReadValue<SectorsResult>()!.Sectors.Single().Faces!.Single(static face => face.Face == SectorFace.Wall_Diagonal_QA_Reverse);
        });
    }

    [TestMethod]
    public void ReplaceMovesTheFacesOfATileToAnother_InTheRoomsGiven_AndOneUndoTakesItBack()
    {
        WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            TextureTileZeroOnTheFloors(workspace);

            TextureArea before = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);
            int steps = workspace.Undo.Bridge.History.UndoDescriptions.Count;
            // The water set of the fixture has a frame of tile 0, and the frames of the animated sets belong to the level, not to a room: they stay out of this replace.
            CommandRunResult elsewhere = HostRuns.Run(workspace, TexturingCommandIds.Replace, "{\"from\": {\"texture\": 0, \"tile\": 0}, \"to\": {\"texture\": 0, \"tile\": 3}, \"rooms\": [" + FixtureLevel.IslandSlot + "], \"animatedSets\": false}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, elsewhere.Outcome, elsewhere.Message);
            Assert.AreEqual(0, elsewhere.ReadValue<ReplaceTextureResult>()!.FacesChanged, "The island has no face of tile 0.");
            Assert.AreEqual(0, elsewhere.ReadValue<ReplaceTextureResult>()!.FramesChanged, "The frames of the animated sets were left out.");
            Assert.AreEqual(steps, workspace.Undo.Bridge.History.UndoDescriptions.Count, "A replace that changes nothing makes no step.");

            CommandRunResult run = HostRuns.Run(workspace, TexturingCommandIds.Replace, "{\"from\": {\"texture\": 0, \"tile\": 0}, \"to\": {\"texture\": 0, \"tile\": 3}, \"rooms\": [0]}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            ReplaceTextureResult result = run.ReadValue<ReplaceTextureResult>()!;

            Assert.IsTrue(result.FacesChanged > 0);
            Assert.AreEqual(result.FacesChanged, result.Rooms.Single(static room => room.Room == 0).Faces);
            Assert.AreEqual(1, result.FramesChanged, "The frame of tile 0 of the water set moves with the faces.");
            Assert.AreEqual(new TextureRect(192.0f, 0.0f, 256.0f, 64.0f), result.To);
            Assert.AreEqual(Fingerprint(workspace), result.Fingerprint, "The answer carries the new fingerprint of textures.list, which the animatedSets commands check.");
            Assert.AreEqual(new TextureRect(192.0f, 0.0f, 256.0f, 64.0f), ToRect(hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).GetRect()), "The floor shows tile 3.");
            Assert.AreEqual(steps + 1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "The replace is one step.");

            workspace.Undo.Undo();

            Assert.AreEqual(before, hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor), "One undo step takes the whole replace back.");

            CommandRunResult skewed = HostRuns.Run(workspace, TexturingCommandIds.Replace, "{\"from\": {\"texture\": 0, \"tile\": 0}, \"to\": {\"texture\": 0, \"area\": {\"x0\": 0, \"y0\": 64, \"x1\": 128, \"y1\": 128}}}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, skewed.Outcome, "An area scaled across and not down is refused.");

            CommandRunResult cleared = HostRuns.Run(workspace, TexturingCommandIds.Replace, "{\"from\": {\"texture\": 0, \"tile\": 0}, \"rooms\": [0]}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, cleared.Outcome, cleared.Message);
            Assert.IsNull(cleared.ReadValue<ReplaceTextureResult>()!.To);
            Assert.IsNull(hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture, "Without to the faces lose their texture.");
            return 0;
        });
    }

    [TestMethod]
    public void TheFootstepSoundsAndBumpLevelsOfSquaresAreSetAsUndoStepsOfTheLevelSettings()
    {
        WithFixture(static workspace =>
        {
            LevelTexture texture = workspace.Level.Settings.Textures[0];
            int steps = workspace.Undo.Bridge.History.UndoDescriptions.Count;
            CommandRunResult sounds = HostRuns.Run(workspace, TexturingCommandIds.SetFootstep, "{\"area\": {\"texture\": 0, \"area\": {\"x0\": 0, \"y0\": 0, \"x1\": 128, \"y1\": 128}}, \"sound\": \"grass\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, sounds.Outcome, sounds.Message);

            SetFootstepResult footstep = sounds.ReadValue<SetFootstepResult>()!;

            Assert.AreEqual((4, 4), (footstep.Squares, footstep.SquaresChanged));
            Assert.AreEqual(TextureFootStep.Type.Grass, workspace.Level.Settings.Textures[0].GetFootStepSound(1, 1));
            Assert.AreEqual(TextureFootStep.Type.Wood, workspace.Level.Settings.Textures[0].GetFootStepSound(3, 0), "A square outside the area keeps its sound.");
            Assert.AreEqual(steps + 1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "One step of the level settings.");

            CommandRunResult read = HostRuns.Run(workspace, TexturingCommandIds.GetTileMaps, "{\"texture\": 0, \"area\": {\"x0\": 64, \"y0\": 0, \"x1\": 256, \"y1\": 128}}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, read.Outcome, read.Message);

            TileMapsResult maps = read.ReadValue<TileMapsResult>()!;

            Assert.AreEqual((3, 2), (maps.Columns, maps.Rows));
            Assert.AreEqual(TextureFootStep.Type.Grass, maps.Sounds![1][0], "Square (1, 1) is row 1, entry 0 of an area that starts at column 1.");
            Assert.AreEqual(TextureFootStep.Type.Wood, maps.Sounds[0][2], "Square (3, 0) keeps its sound, and the query reads it.");
            Assert.AreEqual(BumpMappingLevel.None, maps.BumpLevels![0][0]);
            Assert.AreEqual(footstep.Fingerprint, maps.Fingerprint);
            Assert.AreEqual(steps + 1, workspace.Undo.Bridge.History.UndoDescriptions.Count, "The query makes no step.");

            CommandRunResult count = HostRuns.Run(workspace, TexturingCommandIds.SetFootstep, "{\"area\": {\"texture\": 0, \"tile\": 0}, \"sound\": \"count\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, count.Outcome, "count ends the enumeration and is no sound: " + count.Message);
            StringAssert.Contains(count.Message, "custom8");

            workspace.Undo.Undo();

            Assert.AreEqual(TextureFootStep.Type.Stone, workspace.Level.Settings.Textures[0].GetFootStepSound(1, 1), "The undo puts the sounds back.");

            CommandRunResult same = HostRuns.Run(workspace, TexturingCommandIds.SetBump, "{\"area\": {\"texture\": 0, \"tile\": 2}, \"level\": \"level2\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, same.Outcome, same.Message);
            Assert.AreEqual(0, same.ReadValue<SetBumpResult>()!.SquaresChanged);
            Assert.AreEqual(steps, workspace.Undo.Bridge.History.UndoDescriptions.Count, "A square that has the level already makes no step.");

            CommandRunResult bump = HostRuns.Run(workspace, TexturingCommandIds.SetBump, "{\"area\": {\"texture\": 0, \"tile\": 0, \"tileSize\": 128}, \"level\": \"level3\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, bump.Outcome, bump.Message);
            Assert.AreEqual(4, bump.ReadValue<SetBumpResult>()!.SquaresChanged);
            Assert.AreEqual(BumpMappingLevel.Level3, workspace.Level.Settings.Textures[0].GetBumpMapLevel(1, 1));

            string before = TextureMaps(workspace);
            CommandRunResult offGrid = HostRuns.Run(workspace, TexturingCommandIds.SetFootstep, "{\"area\": {\"texture\": 0, \"area\": {\"x0\": 32, \"y0\": 0, \"x1\": 128, \"y1\": 64}}, \"sound\": \"mud\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, offGrid.Outcome, offGrid.Message);
            StringAssert.Contains(offGrid.Message, "64");

            workspace.Level.Settings.Textures[0].BumpPath = "custom_bump.png";
            CommandRunResult custom = HostRuns.Run(workspace, TexturingCommandIds.SetBump, "{\"area\": {\"texture\": 0, \"tile\": 0}, \"level\": \"none\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Unavailable, custom.Outcome, custom.Message);
            Assert.IsNull(HostRuns.Run(workspace, TexturingCommandIds.GetTileMaps, "{\"texture\": 0}", asAgent: true).ReadValue<TileMapsResult>()!.BumpLevels, "A custom bump file takes the place of the levels.");
            workspace.Level.Settings.Textures[0].BumpPath = null;

            workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;
            CommandRunResult custom3 = HostRuns.Run(workspace, TexturingCommandIds.SetFootstep, "{\"area\": {\"texture\": 0, \"tile\": 0}, \"sound\": \"custom3\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Unavailable, custom3.Outcome, custom3.Message);
            StringAssert.Contains(custom3.Message, "Tomb Engine");

            workspace.Level.Settings.GameVersion = TRVersion.Game.TR2;
            CommandRunResult tr2 = HostRuns.Run(workspace, TexturingCommandIds.SetFootstep, "{\"area\": {\"texture\": 0, \"tile\": 0}, \"sound\": \"mud\"}", asAgent: true);
            CommandRunResult tr2Bump = HostRuns.Run(workspace, TexturingCommandIds.SetBump, "{\"area\": {\"texture\": 0, \"tile\": 0}, \"level\": \"level1\"}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Unavailable, tr2.Outcome, tr2.Message);
            StringAssert.Contains(tr2.Message, "TR2");
            Assert.AreEqual(CommandRunOutcome.Unavailable, tr2Bump.Outcome, tr2Bump.Message);
            Assert.AreEqual(before, TextureMaps(workspace), "The refused runs changed no square.");
            Assert.AreSame(texture, workspace.Level.Settings.Textures[0], "The live texture object stays; the settings assign the new squares to it.");
            return 0;
        });
    }

    private static string TextureMaps(Workspace workspace)
    {
        LevelTexture texture = workspace.Level.Settings.Textures[0];
        var text = new System.Text.StringBuilder();

        for (int y = 0; y < texture.FootStepSoundHeight; y++)
        {
            for (int x = 0; x < texture.FootStepSoundWidth; x++)
                text.Append(texture.GetFootStepSound(x, y)).Append('/').Append(texture.GetBumpMapLevel(x, y)).Append(' ');
        }

        return text.ToString();
    }

    [TestMethod]
    public void AFaceThatIsNotDrawnIsMarkedInTheSectors_AndSkippedWhenAListIsTextured()
    {
        (SectorsResult read, CommandRunResult textured, CommandRunResult refused, bool changed) = WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            TextureArea before = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);

            // The step of a flat floor: the texture is stored, the face is gone.
            hall.Sectors[2, 2].SetFaceTexture(SectorFace.Wall_PositiveX_QA, before);
            hall.Sectors[2, 2].SetFaceTexture(SectorFace.Floor_Triangle2, before);

            return (
                HostRuns.Run(workspace, SectorCommandIds.Get, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 2, \"z1\": 2}, \"faces\": true}", asAgent: true).ReadValue<SectorsResult>()!,
                HostRuns.Run(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"wall_PositiveX_QA\"}, {\"x\": 2, \"z\": 2, \"face\": \"floor\"}, {\"x\": 2, \"z\": 2, \"face\": \"wall_PositiveX_Floor2\"}], \"texture\": {\"texture\": 0, \"tile\": 2}}", asAgent: true),
                HostRuns.Run(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"wall_PositiveX_Floor2\"}], \"texture\": {\"texture\": 0, \"tile\": 2}}", asAgent: true),
                before != hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor));
        });

        IReadOnlyList<FaceTexture> faces = read.Sectors.Single().Faces!;

        Assert.IsFalse(faces.Single(static face => face.Face == SectorFace.Wall_PositiveX_QA).Drawn);
        Assert.IsTrue(faces.Single(static face => face.Face == SectorFace.Floor).Drawn);
        Assert.IsFalse(faces.Single(static face => face.Face == SectorFace.Floor_Triangle2).Drawn, "A flat floor is one square, which the first face shows.");

        Assert.AreEqual(CommandRunOutcome.Completed, textured.Outcome, textured.Message);
        Assert.IsTrue(changed);

        TexturingResult answer = textured.ReadValue<TexturingResult>()!;

        Assert.AreEqual((1, 1), (answer.FacesMatched, answer.FacesChanged));
        CollectionAssert.AreEquivalent(new[] { SectorFace.Wall_PositiveX_QA, SectorFace.Wall_PositiveX_Floor2 }, answer.Skipped!.Select(static face => face.Face).ToArray());

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome, "Nothing is left to texture.");
        StringAssert.Contains(refused.Message, "Wall_PositiveX_Floor2");
    }

    [TestMethod]
    public void WhatSectorsGetAnswersForAFaceGivesItTheSameTextureAgain()
        => WithFixture(static workspace =>
        {
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;

            hall.Sectors[3, 3].Floor.XpZp += 3 * Level.FullClickHeight;
            hall.Sectors[3, 3].Ceiling.XnZp -= 2 * Level.FullClickHeight;
            hall.BuildGeometry();

            foreach ((int x, SectorFace[] kinds) in new[] { (2, new[] { SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling }), (3, [SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2]) })
            {
                string faces = string.Join(", ", kinds.Select(face => $"{{\"x\": {x}, \"z\": 3, \"face\": \"{face}\"}}"));

                foreach (string uvMode in new[] { "fit", "raw" })
                for (int variant = 0; variant < 8; variant++)
                {
                    string mirror = variant >= 4 ? "true" : "false";

                    Apply($"[{faces}]", $"\"area\": {{\"x0\": 8, \"y0\": 16, \"x1\": 40, \"y1\": 32}}, \"quarterTurns\": {variant % 4}, \"mirror\": {mirror}, \"doubleSided\": true", uvMode);

                    foreach (SectorFace kind in kinds)
                    {
                        TextureArea before = hall.Sectors[x, 3].GetFaceTexture(kind);
                        FaceTexture read = Run<SectorsResult>(workspace, SectorCommandIds.Get, $"{{\"room\": 0, \"area\": {{\"x0\": {x}, \"z0\": 3, \"x1\": {x}, \"z1\": 3}}, \"faces\": true}}")
                            .Sectors.Single().Faces!.Single(face => face.Face == kind);
                        string name = $"{x} {kind} {uvMode} {variant}: {read}";

                        Assert.IsNotNull(read.QuarterTurns, name);

                        if (uvMode == "fit")
                            Assert.AreEqual((variant % 4, variant >= 4, null), (read.QuarterTurns, read.Mirror, read.UvMode), name);

                        string face = $"[{{\"x\": {x}, \"z\": 3, \"face\": \"{kind}\"}}]";
                        TextureRect area = read.Area!;

                        Apply(face, "\"tile\": 3", "fit");
                        Assert.AreNotEqual(before, hall.Sectors[x, 3].GetFaceTexture(kind), name);

                        Apply(
                            face,
                            $"\"area\": {{\"x0\": {area.X0}, \"y0\": {area.Y0}, \"x1\": {area.X1}, \"y1\": {area.Y1}}}, \"quarterTurns\": {read.QuarterTurns}, \"mirror\": {(read.Mirror == true ? "true" : "false")}, \"doubleSided\": true",
                            read.UvMode is null ? "fit" : "raw");
                        Assert.AreEqual(before, hall.Sectors[x, 3].GetFaceTexture(kind), name);
                    }
                }
            }

            return 0;

            void Apply(string faces, string texture, string uvMode)
                => Run<TexturingResult>(workspace, TexturingCommandIds.ApplyFaces, $"{{\"room\": 0, \"faces\": {faces}, \"texture\": {{\"texture\": 0, {texture}}}, \"uvMode\": \"{uvMode}\"}}");
        });

    [TestMethod]
    public void ABlendModeThatTheEngineLacks_AndAStaleFingerprint_AreRefused()
    {
        (CommandRunResult blend, CommandRunResult stale) = WithFixture(static workspace => (
            HostRuns.Run(workspace, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"floor\"}], \"texture\": {\"texture\": 0, \"tile\": 0, \"blendMode\": \"wireframe\"}}", asAgent: true),
            HostRuns.Run(workspace, TexturingCommandIds.RemoveAnimatedSet, "{\"set\": 0, \"fingerprint\": \"0000000000000000\"}", asAgent: true)));

        Assert.AreNotEqual(CommandRunOutcome.Completed, blend.Outcome, "No engine has the blending mode Wireframe for a face.");
        Assert.AreEqual(CommandRunOutcome.Unavailable, stale.Outcome, stale.Message);
    }

    /// <summary>
    /// One run of each core of the group that completes on the fixture, with the selection of the user on the hall.
    /// </summary>
    /// <returns>The id of each core and the arguments of its run.</returns>
    internal static IEnumerable<(string Id, Func<Workspace, FixtureHandles, string?> Arguments)> AgentRuns()
    {
        yield return (TexturingCommandIds.Preview, static (_, _) => "{\"texture\": 0, \"tile\": 0}");
        yield return (TexturingCommandIds.Sheet, static (_, _) => "{\"texture\": 0}");
        yield return (TexturingCommandIds.Apply, static (_, _) => "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\", \"wall\"]}, \"texture\": {\"texture\": 0, \"tile\": 1}}");
        yield return (TexturingCommandIds.ApplyFaces, static (_, _) => "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"floor\"}], \"texture\": {\"texture\": 0, \"tile\": 2}}");
        yield return (TexturingCommandIds.Clear, static (_, _) => "{\"room\": 0, \"faces\": {\"surfaces\": [\"ceiling\"]}}");
        yield return (TexturingCommandIds.CopyRoom, static (_, _) => "{\"sourceRoom\": 0, \"targetRoom\": " + FixtureLevel.FlippedSlot + "}");
        yield return (TexturingCommandIds.Load, static (_, _) => "{\"paths\": [\"" + JsonText(s_loadableTexture.Value) + "\"]}");
        yield return (TexturingCommandIds.Remove, static (workspace, _) => "{\"texture\": 0, \"fingerprint\": \"" + Fingerprint(workspace) + "\"}");
        yield return (TexturingCommandIds.Replace, static (workspace, _) => TextureTileZeroOnTheFloors(workspace));
        yield return (TexturingCommandIds.AddAnimatedSet, static (_, _) => "{\"name\": \"Lava\", \"frames\": [{\"texture\": 0, \"tile\": 0}, {\"texture\": 0, \"tile\": 1}], \"fps\": 4}");
        yield return (TexturingCommandIds.EditAnimatedSet, static (workspace, _) => "{\"set\": 0, \"fingerprint\": \"" + Fingerprint(workspace) + "\", \"fps\": 12}");
        yield return (TexturingCommandIds.RemoveAnimatedSet, static (workspace, _) => "{\"set\": 0, \"fingerprint\": \"" + Fingerprint(workspace) + "\"}");
        yield return (TexturingCommandIds.GetTileMaps, static (_, _) => "{\"texture\": 0}");
        yield return (TexturingCommandIds.SetFootstep, static (_, _) => "{\"area\": {\"texture\": 0, \"tile\": 5}, \"sound\": \"grass\"}");
        yield return (TexturingCommandIds.SetBump, static (_, _) => "{\"area\": {\"texture\": 0, \"tile\": 0}, \"level\": \"level1\"}");
    }

    // Textures the floors of the hall with tile 0, so a replace of tile 0 has faces to move; answers the arguments of that replace.
    private static string TextureTileZeroOnTheFloors(Workspace workspace)
    {
        CommandRunResult run = HostRuns.Run(workspace, TexturingCommandIds.Apply, "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\"]}, \"texture\": {\"texture\": 0, \"tile\": 0}}", asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return "{\"from\": {\"texture\": 0, \"tile\": 0}, \"to\": {\"texture\": 0, \"tile\": 3}}";
    }

    private static string Fingerprint(Workspace workspace)
        => HostRuns.Run(workspace, LevelInfoCommandIds.ListTextures, null, asAgent: true).ReadValue<TextureListResult>()!.Fingerprint;

    private static string JsonText(string text)
        => text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    private static TextureRect ToRect(Rectangle2 rect)
        => new(rect.Start.X, rect.Start.Y, rect.End.X, rect.End.Y);

    // A small texture file for the load runs, in a folder of its own that goes when the test process ends.
    private static string CreateLoadableTexture()
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "te-texturing-" + Guid.NewGuid().ToString("N"))).FullName;
        string path = Path.Combine(folder, "loadable.png");
        ImageC image = ImageC.CreateNew(64, 64);

        image.SetPixel(1, 1, 255, 0, 0);
        image.SaveToFile(path);

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
            }
        };

        return path;
    }

    private static T Run<T>(Workspace workspace, string id, string argumentsJson)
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
