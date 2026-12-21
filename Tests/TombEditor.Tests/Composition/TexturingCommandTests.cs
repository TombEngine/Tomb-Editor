using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Texturing;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Workbench.Commands;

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
        new(TexturingCommandIds.Apply, CommandKind.Action, "Texturing.Apply"),
        new(TexturingCommandIds.ApplyFaces, CommandKind.Action, "Texturing.ApplyFaces"),
        new(TexturingCommandIds.Clear, CommandKind.Action, "Texturing.Clear"),
        new(TexturingCommandIds.CopyRoom, CommandKind.Action, "Texturing.CopyRoom"),
        new(TexturingCommandIds.Load, CommandKind.Action, "Texturing.Load"),
        new(TexturingCommandIds.Remove, CommandKind.Action, "Texturing.Remove"),
        new(TexturingCommandIds.AddAnimatedSet, CommandKind.Action, "Texturing.AddAnimatedSet"),
        new(TexturingCommandIds.EditAnimatedSet, CommandKind.Action, "Texturing.EditAnimatedSet"),
        new(TexturingCommandIds.RemoveAnimatedSet, CommandKind.Action, "Texturing.RemoveAnimatedSet")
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
    public void TheGroupClaimsTheTexturesCommands_AndLeavesThePortalOpacityToTheLegacyContributor()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            string[] expected = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Textures).Select(static command => command.Name).Except(s_portalOpacityCommands)];

            var group = rig.Services.GetServices<ICommandGroup>().OfType<TexturingCommandContributor>().Single();
            var legacy = rig.Services.GetServices<ICommandContributor>().OfType<LegacyCommandContributor>().Single();
            string[] declaredByLegacy = [.. legacy.CreateCommands(rig.Host).Select(static descriptor => descriptor.Id)];

            Assert.IsTrue(expected.Length > 20, "The group holds the whole Textures section of the menu and the keys.");
            CollectionAssert.AreEquivalent(expected, group.ClaimedIds.ToArray());

            foreach (string id in expected)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id);
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, id + ": a legacy id stays Interactive.");
                Assert.AreEqual(CommandHandler.GetCommand(id).FriendlyName, descriptor.Title, id);
                CollectionAssert.DoesNotContain(declaredByLegacy, id);
            }

            foreach (string id in s_portalOpacityCommands)
            {
                CollectionAssert.Contains(declaredByLegacy, id);
                Assert.AreEqual(CommandType.Textures, CommandHandler.GetCommand(id).Type, id);
            }
        });
    }

    [TestMethod]
    public void ThePreviewAndTheSheetAttachOnePngEach_NamedInTheAnswer()
    {
        (CommandRunResult preview, CommandRunResult sheet, string fingerprint) = WithFixture(static editor => (
            HostRuns.Run(editor, TexturingCommandIds.Preview, "{\"texture\": 0, \"tile\": 5, \"size\": 128}", asAgent: true),
            HostRuns.Run(editor, TexturingCommandIds.Sheet, "{\"texture\": 0, \"cellSize\": 32}", asAgent: true),
            Fingerprint(editor)));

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
        string stored = WithFixture(editor =>
        {
            editor.Level.Settings.LevelFilePath = Path.Combine(folder, "level.prj2");

            CommandRunResult run = HostRuns.Run(editor, TexturingCommandIds.Load, "{\"paths\": [\"loadable.png\"]}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
            return editor.Level.Settings.Textures[^1].Path;
        });

        Assert.AreEqual(LevelSettings.VariableCreate(VariableType.LevelDirectory) + Path.DirectorySeparatorChar + "loadable.png", stored, "The level still finds the texture when its folder moves.");
    }

    [TestMethod]
    public void ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack()
    {
        WithFixture(static editor =>
        {
            Room hall = editor.Level.Rooms[FixtureLevel.HallSlot]!;
            TextureArea before = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);
            TextureArea ceiling = hall.Sectors[6, 6].GetFaceTexture(SectorFace.Ceiling);
            CommandRunResult run = HostRuns.Run(editor, TexturingCommandIds.Apply, "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\"]}, \"texture\": {\"texture\": 0, \"tile\": 1}}", asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            TexturingResult result = run.ReadValue<TexturingResult>()!;
            TextureArea after = hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor);

            Assert.IsTrue(result.FacesChanged > 0 && result.FacesChanged <= result.FacesMatched);
            Assert.AreEqual(new TextureRect(64.0f, 0.0f, 128.0f, 64.0f), ToRect(after.GetRect()), "The floor shows tile 1.");
            Assert.AreEqual(ceiling, hall.Sectors[6, 6].GetFaceTexture(SectorFace.Ceiling), "The rule took no ceiling.");

            editor.UndoManager.Undo();

            Assert.AreEqual(before, hall.Sectors[2, 2].GetFaceTexture(SectorFace.Floor), "One undo step takes the whole run back.");
            return 0;
        });
    }

    [TestMethod]
    public void ABlendModeThatTheEngineLacks_AndAStaleFingerprint_AreRefused()
    {
        (CommandRunResult blend, CommandRunResult stale) = WithFixture(static editor => (
            HostRuns.Run(editor, TexturingCommandIds.ApplyFaces, "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"floor\"}], \"texture\": {\"texture\": 0, \"tile\": 0, \"blendMode\": \"wireframe\"}}", asAgent: true),
            HostRuns.Run(editor, TexturingCommandIds.RemoveAnimatedSet, "{\"set\": 0, \"fingerprint\": \"0000000000000000\"}", asAgent: true)));

        Assert.AreNotEqual(CommandRunOutcome.Completed, blend.Outcome, "No engine has the blending mode Wireframe for a face.");
        Assert.AreEqual(CommandRunOutcome.Unavailable, stale.Outcome, stale.Message);
    }

    /// <summary>
    /// One run of each core of the group that completes on the fixture, with the selection of the user on the hall.
    /// </summary>
    /// <returns>The id of each core and the arguments of its run.</returns>
    internal static IEnumerable<(string Id, Func<Editor, FixtureHandles, string?> Arguments)> AgentRuns()
    {
        yield return (TexturingCommandIds.Preview, static (_, _) => "{\"texture\": 0, \"tile\": 0}");
        yield return (TexturingCommandIds.Sheet, static (_, _) => "{\"texture\": 0}");
        yield return (TexturingCommandIds.Apply, static (_, _) => "{\"room\": 0, \"faces\": {\"surfaces\": [\"floor\", \"wall\"]}, \"texture\": {\"texture\": 0, \"tile\": 1}}");
        yield return (TexturingCommandIds.ApplyFaces, static (_, _) => "{\"room\": 0, \"faces\": [{\"x\": 2, \"z\": 2, \"face\": \"floor\"}], \"texture\": {\"texture\": 0, \"tile\": 2}}");
        yield return (TexturingCommandIds.Clear, static (_, _) => "{\"room\": 0, \"faces\": {\"surfaces\": [\"ceiling\"]}}");
        yield return (TexturingCommandIds.CopyRoom, static (_, _) => "{\"sourceRoom\": 0, \"targetRoom\": " + FixtureLevel.FlippedSlot + "}");
        yield return (TexturingCommandIds.Load, static (_, _) => "{\"paths\": [\"" + JsonText(s_loadableTexture.Value) + "\"]}");
        yield return (TexturingCommandIds.Remove, static (editor, _) => "{\"texture\": 0, \"fingerprint\": \"" + Fingerprint(editor) + "\"}");
        yield return (TexturingCommandIds.AddAnimatedSet, static (_, _) => "{\"name\": \"Lava\", \"frames\": [{\"texture\": 0, \"tile\": 0}, {\"texture\": 0, \"tile\": 1}], \"fps\": 4}");
        yield return (TexturingCommandIds.EditAnimatedSet, static (editor, _) => "{\"set\": 0, \"fingerprint\": \"" + Fingerprint(editor) + "\", \"fps\": 12}");
        yield return (TexturingCommandIds.RemoveAnimatedSet, static (editor, _) => "{\"set\": 0, \"fingerprint\": \"" + Fingerprint(editor) + "\"}");
    }

    private static string Fingerprint(Editor editor)
        => HostRuns.Run(editor, LevelInfoCommandIds.ListTextures, null, asAgent: true).ReadValue<TextureListResult>()!.Fingerprint;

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

    private static T WithFixture<T>(Func<Editor, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) => value = body(editor));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
