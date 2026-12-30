using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TestSupport;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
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
    private static readonly WadSlot s_otherStatic = new(WadObjectKind.Static, 6);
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

        Assert.AreEqual((0, null, 0), (exported.AnimationCount, exported.Note, exported.Remarks.Count));
        Assert.AreEqual(old.Mesh.Polys.Count, mesh.PolygonCount);
        Assert.AreEqual(before, WadTextDump.Dump(wad), "Neither of the two changes the wad.");

        BoundingBox oldBox = wad.Statics[new WadStaticId(6)].CollisionBox;

        WadEditOutcome outcome = scope.CreateEdits("Importer").Apply(
            "Import", new SetStatic(s_static) { Mesh = mesh }, new SetStatic(s_freeStatic) { Mesh = mesh, KeepBoxes = true }, new SetStatic(s_otherStatic) { Mesh = mesh, KeepBoxes = true });

        WadStatic replaced = wad.Statics[new WadStaticId(5)];
        WadStatic added = wad.Statics[new WadStaticId(40)];
        BoundingBox box = replaced.Mesh.CalculateBoundingBox(System.Numerics.Matrix4x4.Identity);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreNotSame(replaced.Mesh, added.Mesh);
        Assert.AreEqual(old.Lights.Count, replaced.Lights.Count);
        Assert.AreEqual(box, replaced.CollisionBox);
        Assert.AreEqual(box, replaced.VisibilityBox);
        Assert.AreEqual(box, added.CollisionBox, "A new static has no box to keep.");
        Assert.AreEqual(oldBox, wad.Statics[new WadStaticId(6)].CollisionBox);
        Assert.AreEqual(mesh.PolygonCount, wad.Statics[new WadStaticId(6)].Mesh.Polys.Count);

        _ = WadHistory.Of(scope.Workspace.Destination!).History.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public async Task AMeshThatIsReadAsDataAndPutBack_ChangesNothing_AndAChangeOfItIsOneStep()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);
        IWadModels models = CreateModels(scope);
        WadModel model = (await WadModelReader.ReadAsync(wad.Statics[new WadStaticId(5)], "Static", CancellationToken.None))!;
        ExtensionMesh data = model.Parts[0].Mesh;

        IReadOnlyList<IWadMesh> meshes = await models.CreateAsync([data, data with { Faces = [.. data.Faces.Select(static face => face with { Shine = 40 })] }]);
        WadEditOutcome same = scope.CreateEdits("Painter").Apply("Same", new SetStatic(s_static) { Mesh = meshes[0], KeepBoxes = true });

        Assert.AreEqual(OutcomeKind.Unchanged, same.Kind, same.Reason);
        Assert.AreEqual(before, WadTextDump.Dump(wad));
        Assert.AreEqual(data.Faces[1].Texture!.Corner2, meshes[1].Read().Faces[1].Texture!.Corner2);

        WadEditOutcome outcome = scope.CreateEdits("Painter").Apply("Shine", new SetStatic(s_static) { Mesh = meshes[1], KeepBoxes = true });

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsTrue(wad.Statics[new WadStaticId(5)].Mesh.Polys.All(static polygon => polygon.ShineStrength == 40));
        Assert.AreSame(wad.Statics[new WadStaticId(5)].Mesh.Polys[0].Texture.Texture, wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Bones[0].Mesh.Polys[0].Texture.Texture, "The wad has the picture already.");

        _ = WadHistory.Of(scope.Workspace.Destination!).History.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.CreateAsync([data with { Corners = [] }]));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => models.CreateAsync([data], new CancellationToken(canceled: true)));
        scope.Wads.Destination = null;
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.CreateAsync([data]));
    }

    [TestMethod]
    public async Task OneMeshIsWritten_AsTheStaticThatHasIt()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        IWadModels models = CreateModels(scope);
        ExtensionMesh data = (await WadModelReader.ReadAsync(wad.Statics[new WadStaticId(5)], "Static", CancellationToken.None))!.Parts[0].Mesh;
        IWadMesh mesh = (await models.CreateAsync([data]))[0];
        string bySlot = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Slot")).FullName, "Mesh.obj");
        string byMesh = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder, "Mesh")).FullName, "Mesh.obj");
        string before = WadTextDump.Dump(wad);

        ExportedModel slot = await models.ExportAsync(WadPlace.Destination, s_static, bySlot);

        // Nothing of a wad is needed.
        scope.Wads.Destination = null;

        ExportedModel exported = await models.ExportAsync(mesh, byMesh);

        Assert.AreEqual(slot.AnimationCount, exported.AnimationCount);
        CollectionAssert.AreEqual(ReadFolder(bySlot), ReadFolder(byMesh));
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(new OtherMesh(), byMesh));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(mesh, Path.Combine(_folder, "Mesh.txt")));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(mesh, byMesh, new ModelFileOptions { Preset = "No such preset" }));

        string[] ReadFolder(string file)
            => [.. Directory.GetFiles(Path.GetDirectoryName(file)!).Order().Select(static path => Path.GetFileName(path) + " " + Convert.ToHexString(File.ReadAllBytes(path)))];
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
    [DataRow(true, ".gltf")]
    [DataRow(true, ".fbx")]
    [DataRow(true, ".dae")]
    [DataRow(true, ".obj")]
    [DataRow(true, ".mqo")]
    [DataRow(true, ".x3d")]
    [DataRow(false, ".obj")]
    [DataRow(false, ".mqo")]
    [DataRow(false, ".dae")]
    [DataRow(false, ".x3d")]
    [DataRow(false, ".gltf")]
    public async Task AnExportNamesEveryFileThatItWrote(bool isMoveable, string extension)
    {
        using var scope = Open();
        string file = Path.Combine(_folder, "My model" + extension);

        ExportedModel exported = await CreateModels(scope).ExportAsync(WadPlace.Destination, isMoveable ? s_moveable : s_static, file);

        Assert.AreEqual(file, exported.Files[0]);
        Assert.IsTrue(exported.Files[^1].EndsWith(".png", StringComparison.Ordinal), "The pictures come last.");
        CollectionAssert.AreEquivalent(Directory.GetFiles(_folder), exported.Files.ToArray());
        Assert.AreEqual(isMoveable, exported.Remarks.Count > 0);
    }

    [TestMethod]
    public async Task ThePresetsTellWhatTheyDo()
    {
        using var scope = Open();
        IWadModels models = CreateModels(scope);

        scope.Configuration.GeometryIO_LastUsedGeometryImportPresetName = models.ImportPresets[2];
        scope.Configuration.GeometryIO_LastUsedGeometryExportPresetName = "One of the user";

        ModelPresets presets = await models.ReadPresetsAsync();

        CollectionAssert.AreEqual(models.ImportPresets.ToArray(), presets.Import.Select(static preset => preset.Name).ToArray());
        CollectionAssert.AreEqual(models.ExportPresets.ToArray(), presets.Export.Select(static preset => preset.Name).ToArray());
        CollectionAssert.AreEqual(models.AnimationPresets.ToArray(), presets.Animations.Select(static preset => preset.Name).ToArray());
        Assert.AreEqual(models.ImportPresets[2], presets.Import.Single(static preset => preset.IsLastUsed).Name);
        Assert.IsFalse(presets.Export.Any(static preset => preset.IsLastUsed));

        // A file has the positions that the preset says, and they come back.
        WadMesh mesh = scope.Wads.Destination.Statics[new WadStaticId(5)].Mesh;
        float height = mesh.VertexPositions.Max(static position => position.Y) - mesh.VertexPositions.Min(static position => position.Y);

        foreach (ModelPreset preset in presets.Export)
        {
            string file = Path.Combine(_folder, "Static.obj");

            await models.ExportAsync(WadPlace.Destination, s_static, file, new ModelFileOptions { Preset = preset.Name });

            float[] heights =
            [
                .. File.ReadLines(file).Where(static line => line.StartsWith("v ", StringComparison.Ordinal))
                    .Select(static line => float.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[2], System.Globalization.CultureInfo.InvariantCulture))
            ];

            Assert.IsFalse(preset.SwapsXY || preset.SwapsYZ);
            Assert.AreEqual(height, (heights.Max() - heights.Min()) * preset.Scale, 0.1f, preset.Name);
        }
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
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ReadAsync(broken, new ModelFileOptions { Preset = "No such preset" }));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(WadPlace.Destination, s_freeStatic, file));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ExportAsync(WadPlace.Source, s_static, file));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => models.ExportAsync(WadPlace.Destination, s_static, file, cancellationToken: new CancellationToken(canceled: true)));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => models.ReadAsync(broken, cancellationToken: new CancellationToken(canceled: true)));
        Assert.IsFalse(File.Exists(file));
    }

    [TestMethod]
    [DataRow(".obj")]
    [DataRow(".mqo")]
    [DataRow(".gltf")]
    public async Task AMeshWhoseFileCannotBeWritten_FailsWithTheReason(string extension)
    {
        using var scope = Open();
        IWadModels models = CreateModels(scope);
        string source = Path.Combine(_folder, "Source.obj");
        string file = Path.Combine(_folder, "None", "Mesh" + extension);

        await models.ExportAsync(WadPlace.Destination, s_static, source);

        IWadMesh mesh = await models.ReadAsync(source);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ExportAsync(mesh, file));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ExportAsync(WadPlace.Destination, s_static, file));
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

        WadEditOutcome outcome = scope.CreateEdits("Importer").Apply("Import", new SetStatic(s_static) { Mesh = mesh });

        Assert.AreEqual((RefusalKind.NotPossible, "The mesh was read for a wad of another engine. Read it again."), (outcome.Refusal, outcome.Reason));
        Assert.AreEqual(0, scope.Wads.Destination.Statics.Count);
    }

    private sealed class OtherMesh : IWadMesh
    {
        public string Name => "Other";

        public int PolygonCount => 0;

        public ExtensionMesh Read()
            => throw new NotSupportedException();
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static WadModels CreateModels(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
}
