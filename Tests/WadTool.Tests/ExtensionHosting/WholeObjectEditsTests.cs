using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TestSupport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadChange = WadTool.Extensions.WadChange;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The operations of the main window on whole objects, within the edits of an extension.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class WholeObjectEditsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);
    private static readonly WadStaticId s_staticId = new(5);
    private static readonly WadMoveableId s_moveableId = new(WadFixture.RichMoveableId);

    private readonly string _folder = Directory.CreateTempSubdirectory("wad-whole-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public void EachOperationIsAsByHand_AndOneStep()
    {
        (string Name, WadChange[] Changes, Action<ToolScope> ByHand)[] operations =
        [
            ("new", [new CreateObject(new(WadObjectKind.Moveable, 40)), new CreateObject(new(WadObjectKind.Static, 40)), new CreateObject(new(WadObjectKind.SpriteSequence, 40))], static scope =>
            {
                scope.Content.CreateObject(new WadMoveableId(40));
                scope.Content.CreateObject(new WadStaticId(40));
                scope.Content.CreateObject(new WadSpriteSequenceId(40));
            }),
            ("resize", [new ResizeObject(s_moveable, new Vector3(2, 1.5f, 2)) { FromOriginal = true, ResizesMovement = true }, new ResizeObject(s_static, new Vector3(0.5f)) { FromOriginal = true }], static scope =>
            {
                var service = new WadModelService(scope.Content);
                service.Resize(s_moveableId, new Vector3(2, 1.5f, 2), movement: true);
                service.Resize(s_staticId, new Vector3(0.5f), movement: false);
            }),
            ("pages", [new SetTextureMapping(s_moveable, TextureMapping.Pages), new SetTextureMapping(s_static, TextureMapping.Pages)], static scope => scope.Shell.ConvertUvMapping([s_moveableId, s_staticId], uvMapped: true)),
            ("tiles", [new SetTextureMapping(s_moveable, TextureMapping.Tiles)], static scope => scope.Shell.ConvertUvMapping([s_moveableId], uvMapped: false)),
            ("pack", [new PackTextures([s_moveable, s_static])], static scope => scope.Shell.ConsolidateTextures([s_moveableId, s_staticId]))
        ];

        foreach ((string name, WadChange[] changes, Action<ToolScope> work) in operations)
        {
            using ToolScope scope = Open();
            string before = WadTextDump.Dump(scope.Wads.Destination);

            WadEditOutcome outcome = scope.CreateEdits("Builder").Apply(name, changes);

            using ToolScope byHand = Open();
            work(byHand);

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, name + ": " + outcome.Reason);
            Assert.AreEqual(WadTextDump.Dump(byHand.Wads.Destination), WadTextDump.Dump(scope.Wads.Destination), name);
            CollectionAssert.AreEqual(WadBytes.Save(byHand.Wads.Destination), WadBytes.Save(scope.Wads.Destination), name);
            Assert.AreEqual("Builder: " + name, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Single());
            UndoRedo.AssertExact(scope, before);
        }
    }

    [TestMethod]
    public async Task ASizeIsRead_AndGoesBackToTheOriginal()
    {
        using ToolScope scope = Open();
        var wads = ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());
        IWadEdits edits = scope.CreateEdits("Builder");
        Wad2 wad = scope.Wads.Destination;
        List<Vector3> places = [.. wad.Statics[s_staticId].Mesh.VertexPositions];

        _ = edits.Apply("Grow", new ResizeObject(s_static, new Vector3(2)));
        _ = edits.Apply("Grow", new ResizeObject(s_static, new Vector3(3, 1, 1)));

        Assert.AreEqual(new Vector3(6, 2, 2), (await wads.ReadAsync(WadPlace.Destination))!.Objects.Single(static item => item.Slot == s_static).Scale);
        Assert.AreEqual(OutcomeKind.Unchanged, edits.Apply("Same", new ResizeObject(s_static, Vector3.One)).Kind);
        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Back", new ResizeObject(s_static, Vector3.One) { FromOriginal = true }).Kind);
        CollectionAssert.AreEqual(places, wad.Statics[s_staticId].Mesh.VertexPositions);

        // The turned bones of the moveable stretch, which the window tells too.
        StringAssert.Contains(edits.Apply("Stretch", new ResizeObject(s_moveable, new Vector3(2, 1, 1))).Warnings.Single(), "Turned parts");
    }

    [TestMethod]
    public void TheMappingAndThePacking_AfterThemselves_ChangeNothing()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Builder");
        WadChange[] mapping = [new SetTextureMapping(s_moveable, TextureMapping.Pages), new SetTextureMapping(new(WadObjectKind.SpriteSequence, WadFixture.SpriteSequenceId), TextureMapping.Pages)];

        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Map", mapping).Kind);
        Assert.AreEqual(OutcomeKind.Unchanged, edits.Apply("Map", mapping).Kind);
        Assert.AreEqual(OutcomeKind.Unchanged, edits.Apply("Pack", new PackTextures([])).Kind);
        Assert.AreEqual(1, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count);
    }

    // The files of other programs, and meshes that an extension makes, name the whole picture up to its far edge.
    [TestMethod]
    public void FacesThatNameTheWholePicture_BecomeTiles()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Builder");
        WadMesh mesh = scope.Wads.Destination.Statics[s_staticId].Mesh;

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            WadPolygon polygon = mesh.Polys[i];

            polygon.Texture.ParentArea = new Rectangle2(Vector2.Zero, polygon.Texture.Texture.Image.Size);
            mesh.Polys[i] = polygon;
        }

        string before = WadTextDump.Dump(scope.Wads.Destination);

        Assert.AreEqual(OutcomeKind.Unchanged, edits.Apply("Pages", new SetTextureMapping(s_static, TextureMapping.Pages)).Kind);
        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Tiles", new SetTextureMapping(s_static, TextureMapping.Tiles)).Kind);
        Assert.IsTrue(mesh.Polys.All(static polygon => polygon.Texture.ParentArea == Rectangle2.Zero));
        UndoRedo.AssertExact(scope, before);
        Assert.AreEqual(OutcomeKind.Unchanged, edits.Apply("Tiles", new SetTextureMapping(s_static, TextureMapping.Tiles)).Kind);
    }

    [TestMethod]
    public void AWrongOperation_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        string before = WadTextDump.Dump(scope.Wads.Destination);
        var free = new WadSlot(WadObjectKind.Static, 40);

        (WadChange Change, string Reason)[] wrong =
        [
            (new CreateObject(s_static), "is occupied after the edit."),
            (new ResizeObject(free, Vector3.One), "has no object in the slot"),
            (new ResizeObject(s_static, new Vector3(1, 0, 1)), ""),
            (new ResizeObject(s_static, new Vector3(float.NaN)), ""),
            (new ResizeObject(s_static, new Vector3(5000)), ""),
            (new ResizeObject(new(WadObjectKind.SpriteSequence, WadFixture.SpriteSequenceId), new Vector3(2)), "Only moveables and statics"),
            (new SetTextureMapping(free, TextureMapping.Pages), "has no object in the slot"),
            (new PackTextures([s_static, free]), "has no object in the slot"),
            (new PackTextures([s_static, s_static]), "Two changes do the same")
        ];

        foreach ((WadChange change, string reason) in wrong)
        {
            WadEditOutcome outcome = scope.CreateEdits("Careless").Apply("Wrong", new SetTextureMapping(s_moveable, TextureMapping.Pages), new DeleteObject(new WadSlot(WadObjectKind.Static, 6)), change);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 2), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), change + ": " + outcome.Reason);
            StringAssert.Contains(outcome.Reason, reason);
            Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination), change.ToString());
        }
    }

    [TestMethod]
    public async Task AWadIsConvertedToTombEngine_AsByHand_AndItsLossesAreTold()
    {
        using ToolScope scope = Open();
        IWadFiles files = CreateFiles(scope);
        Wad2 older = scope.Wads.Destination;
        string file = Path.Combine(_folder, "Newer.wad2");
        WadConversionLosses expected = WadEngineConversion.FindLosses(older);
        string before = WadTextDump.Dump(older);

        WadFileOutcome refused = await files.ConvertToTombEngineAsync(file);

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, "A wad for TombEngine cannot hold all of this wad."), (refused.Kind, refused.Refusal, refused.Reason));
        CollectionAssert.AreEqual(expected.WithoutSlot.Select(static id => ((WadMoveableId)id).TypeId).ToArray(), refused.Losses!.WithoutSlot.Select(static slot => slot.Number).ToArray());
        Assert.AreEqual((1, true), (refused.Losses.AnimatedTextures, refused.Losses.Notes));
        Assert.AreSame(older, scope.Wads.Destination);
        Assert.IsFalse(File.Exists(file));

        WadFileOutcome outcome = await files.ConvertToTombEngineAsync(file, acceptsLosses: true);
        Wad2 converted = WadEngineConversion.ToTombEngine(older, scope.Services.GetRequiredService<TombEngineReferenceWad>().Path);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsNotNull(outcome.Losses);
        Assert.AreEqual((TRVersion.Game.TombEngine, file), (scope.Wads.Destination.GameVersion, scope.Wads.Destination.FileName));
        CollectionAssert.AreEqual(WadBytes.Save(converted, scope.Wads.Destination.Timestamp), File.ReadAllBytes(file));
        Assert.AreEqual(before, WadTextDump.Dump(older));
        Assert.AreEqual("The wad is one for TombEngine already.", (await files.ConvertToTombEngineAsync(file)).Reason);
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.ConvertToTombEngineAsync(Path.Combine(_folder, "Newer.wad")));
    }

    [TestMethod]
    public async Task AConversionThatCannotBeSaved_KeepsTheOlderWad()
    {
        using ToolScope scope = Open();
        IWadFiles files = CreateFiles(scope);
        Wad2 older = scope.Wads.Destination;
        long revision = ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices()).GetRevision(WadPlace.Destination);

        WadFileOutcome outcome = await files.ConvertToTombEngineAsync(Path.Combine(_folder, "missing", "Newer.wad2"), acceptsLosses: true);

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Failed), (outcome.Kind, outcome.Refusal), outcome.Reason);
        Assert.AreSame(older, scope.Wads.Destination);
        Assert.AreEqual(RefusalKind.Changed, (await files.ConvertToTombEngineAsync(Path.Combine(_folder, "Newer.wad2"), true, revision + 1)).Refusal);
    }

    [TestMethod]
    [DataRow("Old.wad2")]
    [DataRow("OLD.WAD2")]
    [DataRow("Other/../Old.wad2")]
    public async Task AConversionOntoTheFileOfTheOlderWad_IsRefusedWithoutAQuestion(string spelling)
    {
        await AssertNotReplaced(Path.Combine(_folder, "Old.wad2"), Path.Combine(_folder, spelling));
    }

    [TestMethod]
    public async Task AConversionThroughALinkToTheFolderOfTheOlderWad_IsRefused()
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, "Wads")).FullName;

        FolderLink.Create(Path.Combine(_folder, "Link"), folder);
        await AssertNotReplaced(Path.Combine(folder, "Old.wad2"), Path.Combine(_folder, "Link", "Old.wad2"));
    }

    [TestMethod]
    public async Task AConversionOntoTheFileToWhichTheUserHasJustSavedTheOlderWad_IsRefused()
    {
        string file = Path.Combine(_folder, "New.wad2");
        var dialogs = new TestWadToolDialogs { SaveAnswer = MessageBoxOutcome.Yes, SavePath = file };
        using var scope = new ToolScope(dialogs: dialogs) { Wads = { Destination = WadFixture.Create() } };

        _ = scope.CreateEdits("Builder").Apply("Tidy", new DeleteObject(s_static));

        WadFileOutcome outcome = await CreateFiles(scope).ConvertToTombEngineAsync(file, acceptsLosses: true);

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible), (outcome.Kind, outcome.Refusal), outcome.Reason);
        Assert.AreEqual((TRVersion.Game.TR4, file), (scope.Wads.Destination.GameVersion, scope.Wads.Destination.FileName));
        Assert.AreEqual(TRVersion.Game.TR4, WadBytes.Load(File.ReadAllBytes(file)).GameVersion);
    }

    private static async Task AssertNotReplaced(string file, string target)
    {
        // The dialogs of this scope fail when one of them is shown.
        using ToolScope scope = Open();
        IWadFiles files = CreateFiles(scope);

        Assert.AreEqual(OutcomeKind.Done, (await files.SaveAsync(file)).Kind);
        _ = scope.CreateEdits("Builder").Apply("Tidy", new DeleteObject(s_static));

        Wad2 older = scope.Wads.Destination;
        byte[] before = File.ReadAllBytes(file);
        WadFileOutcome outcome = await files.ConvertToTombEngineAsync(target, acceptsLosses: true);

        Assert.AreEqual(new WadFileOutcome(OutcomeKind.Refused) { Refusal = RefusalKind.NotPossible, Reason = "This is the file of the older wad, which stays as it is. Give the new wad another name." }, outcome);
        Assert.AreSame(older, scope.Wads.Destination);
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
        Assert.AreEqual(1, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
    }

    private static ToolScope Open()
    {
        var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        scope.Wads.MarkSaved();

        return scope;
    }

    private static WadFilesByPath CreateFiles(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadFilesByPath>(
            scope.Services, scope.Shell, ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices()), scope.CreateFileRuns(), new ExtensionRuns());
}
