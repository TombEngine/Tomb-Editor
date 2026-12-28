using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Threading.Tasks;
using TestSupport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The 3D files that an extension writes from the open wads and reads for them.
/// </summary>
[TestClass]
public sealed class WadModelsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_freeStatic = new(WadObjectKind.Static, 40);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    private readonly string _folder = Directory.CreateTempSubdirectory("wad-models-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task AStaticThatIsWrittenAndReadAgain_GoesIntoSlotsInOneStep()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        WadStatic old = wad.Statics[new WadStaticId(5)];
        string file = Path.Combine(_folder, "Static.obj");
        string before = WadTextDump.Dump(wad);
        IWadModels models = CreateModels(scope);

        ExportedModel exported = await models.ExportAsync(WadPlace.Destination, s_static, file);
        IWadMesh mesh = await models.ReadAsync(file);

        Assert.AreEqual(new ExportedModel(0), exported);
        Assert.AreEqual(old.Mesh.Polys.Count, mesh.PolygonCount);
        Assert.AreEqual(before, WadTextDump.Dump(wad), "Neither of the two changes the wad.");

        WadEditOutcome outcome = CreateEdits(scope).Run("Import", edit =>
        {
            edit.SetMesh(s_static, mesh);
            edit.SetMesh(s_freeStatic, mesh);
        });

        WadStatic replaced = wad.Statics[new WadStaticId(5)];
        WadStatic added = wad.Statics[new WadStaticId(40)];
        BoundingBox box = replaced.Mesh.CalculateBoundingBox(System.Numerics.Matrix4x4.Identity);

        Assert.AreEqual(WadEditOutcomeKind.Done, outcome.Kind);
        Assert.AreNotSame(replaced.Mesh, added.Mesh);
        Assert.AreEqual(old.Lights.Count, replaced.Lights.Count);
        Assert.AreEqual(box, replaced.CollisionBox);
        Assert.AreEqual(box, replaced.VisibilityBox);

        _ = WadHistory.Of(scope.Workspace.Destination!).History.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public async Task AMoveableIsWrittenWithItsAnimations_WhenTheFormatTakesThem()
    {
        using var scope = Open();
        string file = Path.Combine(_folder, "Moveable.gltf");

        ExportedModel exported = await CreateModels(scope).ExportAsync(WadPlace.Destination, s_moveable, file);

        Assert.IsTrue(exported.AnimationCount > 0);
        Assert.IsTrue(new FileInfo(file).Length > 0);
    }

    [TestMethod]
    public async Task WhatCannotBeReadOrWritten_FailsWithTheReason()
    {
        using var scope = Open();
        IWadModels models = CreateModels(scope);
        string broken = Path.Combine(_folder, "Broken.obj");
        string file = Path.Combine(_folder, "Static.obj");

        File.WriteAllText(broken, "nothing");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ReadAsync(broken));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ReadAsync(Path.Combine(_folder, "Static.txt")));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ReadAsync(broken, "No such preset"));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(WadPlace.Destination, s_freeStatic, file));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ExportAsync(WadPlace.Source, s_static, file));
        Assert.IsFalse(File.Exists(file));
    }

    [TestMethod]
    public async Task AMeshThatWasReadForAnotherEngine_IsRefused()
    {
        using var scope = Open();
        string file = Path.Combine(_folder, "Static.obj");
        IWadModels models = CreateModels(scope);

        await models.ExportAsync(WadPlace.Destination, s_static, file);

        IWadMesh mesh = await models.ReadAsync(file);

        scope.Wads.Destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        Assert.ThrowsException<InvalidOperationException>(() => CreateEdits(scope).Run("Import", edit => edit.SetMesh(s_static, mesh)));
        Assert.AreEqual(0, scope.Wads.Destination.Statics.Count);
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static WadModels CreateModels(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadModels>(scope.Services);

    private static WadEdits CreateEdits(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadEdits>(scope.Services, ExtensionServiceAccess.Describe("Importer"), new ExtensionNotices(new WadToolExtensionMessages(scope.Notifications)));
}
