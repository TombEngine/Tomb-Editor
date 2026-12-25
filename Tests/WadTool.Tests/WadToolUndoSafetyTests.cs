#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;
using WadTool.Editors;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests;

/// <summary>
/// What keeps the undo of the destination wad from losing or corrupting data: the unsaved mark over changes that no step records, the record of a change that failed halfway, the
/// estimate of the memory of a step, the refusal of a step over a change that nothing recorded, the questions that come before a step begins, and the end of the history at the save of a
/// new wad.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolUndoSafetyTests
{
    // Every command that is not a query, by what it does to the history, with the reason. Recorded: a step of its own. Barrier: an editor that may change the wad, which ends the history when it did.
    // Ends: another wad becomes the destination. Nothing: the wad is not changed (the state that it changes is not part of the history). History: the undo and the redo themselves.
    private static readonly Dictionary<string, (string Kind, string Reason)> s_classes = new()
    {
        [WadToolCommandIds.FileNew] = ("Ends", "a new wad replaces the destination"),
        [WadToolCommandIds.FileOpenDestination] = ("Ends", "another wad replaces the destination"),
        [WadToolCommandIds.FileOpenSource] = ("Nothing", "loads the source wad, which has no history"),
        [WadToolCommandIds.FileSave] = ("Ends", "the first save of a new or imported wad reloads it; a save of a wad with a file marks the saved point"),
        [WadToolCommandIds.FileSaveAs] = ("Ends", "the first save of a new or imported wad reloads it; a save of a wad with a file marks the saved point"),
        [WadToolCommandIds.FileClearRecent] = ("Nothing", "changes the settings, not the wad"),
        [WadToolCommandIds.FileExit] = ("Nothing", "closes the program"),
        [WadToolCommandIds.ReferenceLoad] = ("Nothing", "the reference level is not part of the wad"),
        [WadToolCommandIds.ReferenceUnload] = ("Nothing", "the reference level is not part of the wad"),
        [WadToolCommandIds.ObjectNewMoveable] = ("Recorded", "adds an object"),
        [WadToolCommandIds.ObjectNewStatic] = ("Recorded", "adds an object"),
        [WadToolCommandIds.ObjectNewSpriteSequence] = ("Recorded", "adds an object"),
        [WadToolCommandIds.ObjectEdit] = ("Barrier", "the editors of the animations, statics and sprite sequences commit into the wad"),
        [WadToolCommandIds.ObjectEditSkeleton] = ("Barrier", "the skeleton editor commits into the wad"),
        [WadToolCommandIds.ObjectEditProperties] = ("Barrier", "the properties are written into the objects"),
        [WadToolCommandIds.ObjectChangeSlot] = ("Recorded", "moves an object to another slot"),
        [WadToolCommandIds.ObjectDelete] = ("Recorded", "removes objects"),
        [WadToolCommandIds.ObjectCopyFromSource] = ("Recorded", "adds or replaces objects"),
        [WadToolCommandIds.ObjectCopyFromSourceToSlot] = ("Recorded", "adds or replaces objects"),
        [WadToolCommandIds.ObjectRemove] = ("Recorded", "removes objects"),
        [WadToolCommandIds.ObjectAssignId] = ("Recorded", "moves an object to another slot"),
        [WadToolCommandIds.LightingToVertexColors] = ("Recorded", "changes the lighting of meshes in place"),
        [WadToolCommandIds.LightingToNormals] = ("Recorded", "changes the lighting of meshes in place"),
        [WadToolCommandIds.UvToTiled] = ("Recorded", "changes the polygons of meshes in place"),
        [WadToolCommandIds.UvToUvMapped] = ("Recorded", "changes the polygons of meshes in place"),
        [WadToolCommandIds.TexturesConsolidate] = ("Recorded", "changes the polygons of meshes in place"),
        [WadToolCommandIds.WadNew] = ("Ends", "a new wad replaces the destination"),
        [WadToolCommandIds.WadOpen] = ("Ends", "another wad replaces the destination; a wad opened as the source has no history"),
        [WadToolCommandIds.WadSave] = ("Ends", "the first save of a new or imported wad reloads it; a save of a wad with a file marks the saved point"),
        [WadToolCommandIds.ObjectCreate] = ("Recorded", "adds an object"),
        [WadToolCommandIds.ObjectCopy] = ("Recorded", "adds or replaces objects"),
        [WadToolCommandIds.ObjectSetLuaProperties] = ("Recorded", "replaces an object with a copy that has other Lua properties"),
        [WadToolCommandIds.StaticImport] = ("Recorded", "adds an object"),
        [WadToolCommandIds.StaticSetProperties] = ("Recorded", "replaces a static with a copy that has other properties"),
        [WadToolCommandIds.MeshImport] = ("Recorded", "replaces an object with a copy that has another mesh"),
        [WadToolCommandIds.ObjectExportModel] = ("Nothing", "writes a file and leaves the wad as it is"),
        [WadToolCommandIds.ObjectResizeModel] = ("Recorded", "replaces an object with a copy of another size"),
        [WadToolCommandIds.ModelResize] = ("Recorded", "replaces an object with a copy of another size"),
        [WadToolCommandIds.ModelExport] = ("Nothing", "writes a file and leaves the wad as it is"),
        [WadToolCommandIds.MeshExport] = ("Nothing", "writes a file and leaves the wad as it is"),
        [WadToolCommandIds.TextureReplace] = ("Recorded", "changes the polygons of meshes in place"),
        [WadToolCommandIds.TextureExport] = ("Nothing", "writes a file and leaves the wad as it is"),
        [WadToolCommandIds.AnimationAdd] = ("Recorded", "replaces a moveable with a copy that has one more animation"),
        [WadToolCommandIds.AnimationDelete] = ("Recorded", "replaces a moveable with a copy that has one animation less"),
        [WadToolCommandIds.AnimationSetProperties] = ("Recorded", "replaces a moveable with a copy whose animation has other parameters"),
        [WadToolCommandIds.AnimationImport] = ("Recorded", "replaces a moveable with a copy that has an animation of a file added or in place of one"),
        [WadToolCommandIds.AnimationSetStateChanges] = ("Recorded", "replaces a moveable with a copy whose animation has other state changes"),
        [WadToolCommandIds.AnimationSetCommands] = ("Recorded", "replaces a moveable with a copy whose animation has other commands"),
        [WadToolCommandIds.AnimationSetFrames] = ("Recorded", "replaces a moveable with a copy whose key frames have other values"),
        [WadToolCommandIds.AnimationInsertFrames] = ("Recorded", "replaces a moveable with a copy whose animation has more key frames"),
        [WadToolCommandIds.AnimationDeleteFrames] = ("Recorded", "replaces a moveable with a copy whose animation has fewer key frames"),
        [WadToolCommandIds.AnimationInterpolateFrames] = ("Recorded", "replaces a moveable with a copy whose animation has blended key frames"),
        [WadToolCommandIds.AnimationResample] = ("Recorded", "replaces a moveable with a copy whose animation has more key frames"),
        [WadToolCommandIds.AnimationMirror] = ("Recorded", "replaces a moveable with a copy whose key frames are mirrored"),
        [WadToolCommandIds.AnimationReverse] = ("Recorded", "replaces a moveable with a copy whose key frames are turned around"),
        [WadToolCommandIds.AnimationSplit] = ("Recorded", "replaces a moveable with a copy whose animation is two"),
        [WadToolCommandIds.AnimationFix] = ("Recorded", "replaces a moveable with a copy whose animations have repaired links and ranges"),
        [WadToolCommandIds.AnimationSetBoundingBoxes] = ("Recorded", "replaces a moveable with a copy whose key frames have other boxes"),
        [WadToolCommandIds.AnimationImportBatch] = ("Recorded", "replaces a moveable with a copy that has animations of files in place of its own"),
        [WadToolCommandIds.AnimationExport] = ("Nothing", "writes files and leaves the wad as it is"),
        [WadToolCommandIds.SpriteAdd] = ("Recorded", "replaces a sprite sequence with a copy that has sprites of image files added"),
        [WadToolCommandIds.SpriteReplace] = ("Recorded", "replaces a sprite sequence with a copy that has the image of a file in place of a sprite"),
        [WadToolCommandIds.SpriteRemove] = ("Recorded", "replaces a sprite sequence with a copy that has sprites less"),
        [WadToolCommandIds.SpriteAlign] = ("Recorded", "replaces a sprite sequence with a copy whose sprites have another alignment"),
        [WadToolCommandIds.SkeletonSetBones] = ("Recorded", "replaces a moveable with a copy whose bones have other values"),
        [WadToolCommandIds.SkeletonAddBone] = ("Recorded", "replaces a moveable with a copy that has one more bone"),
        [WadToolCommandIds.SkeletonRemoveBone] = ("Recorded", "replaces a moveable with a copy that has one bone less"),
        [WadToolCommandIds.SkeletonMoveBone] = ("Recorded", "replaces a moveable with a copy whose bones have another order"),
        [WadToolCommandIds.StaticSetLights] = ("Recorded", "replaces a static with a copy that has other lights and shades"),
        [WadToolCommandIds.MeshSetFaces] = ("Recorded", "replaces an object with a copy whose mesh has other faces"),
        [WadToolCommandIds.MeshSetVertices] = ("Recorded", "replaces an object with a copy whose mesh has other vertex data"),
        [WadToolCommandIds.MeshSetProperties] = ("Recorded", "replaces an object with a copy whose mesh has other properties"),
        [WadToolCommandIds.WadConvertToTombEngine] = ("Ends", "the converted wad replaces the destination"),
        [WadToolCommandIds.AnimatedSetsAdd] = ("Recorded", "adds an animated texture set"),
        [WadToolCommandIds.AnimatedSetsEdit] = ("Recorded", "replaces an animated texture set"),
        [WadToolCommandIds.AnimatedSetsRemove] = ("Recorded", "removes animated texture sets"),
        [WadToolCommandIds.ReferenceOpen] = ("Nothing", "the reference level is not part of the wad"),
        [WadToolCommandIds.ToolsAnimatedTextures] = ("Recorded", "changes the animated texture sets"),
        [WadToolCommandIds.ToolsMeshEditor] = ("Barrier", "the mesh editor commits into the meshes of the wad"),
        [WadToolCommandIds.ToolsItemProperties] = ("Barrier", "the properties are written into the objects"),
        [WadToolCommandIds.ToolsConvertToTombEngine] = ("Ends", "saves the converted wad and opens it as the destination"),
        [WadToolCommandIds.ToolsOptions] = ("Nothing", "changes the settings, not the wad"),
        [WadToolCommandIds.HelpAbout] = ("Nothing", "shows a window"),
        ["edit.undo"] = ("History", "is the undo"),
        ["edit.redo"] = ("History", "is the redo")
    };

    [TestMethod]
    public void EveryCommandThatIsNotAQueryIsClassifiedByWhatItDoesToTheHistory()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            string[] commands = [.. host.Host.Catalog.Descriptors.Where(static descriptor => descriptor.Kind is not CommandKind.Query).Select(static descriptor => descriptor.Id)];
            string[] unclassified = [.. commands.Where(static id => !s_classes.ContainsKey(id))];
            string[] unknown = [.. s_classes.Keys.Where(id => !commands.Contains(id))];

            Assert.AreEqual(string.Empty, string.Join(", ", unclassified), "A command that is not a query needs a class and a reason.");
            Assert.AreEqual(string.Empty, string.Join(", ", unknown), "The table names a command that does not exist.");
            Assert.IsTrue(s_classes.Values.All(static entry => entry.Reason.Length > 0));
        });
    }

    [TestMethod]
    public void TheNotesKeepTheUnsavedMarkOverAnUndoToTheSavedPoint_AlsoWhenTheWadWasDirtyBefore()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            // A step makes the history dirty; the notes are edited after it, in the tree.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Assert.IsTrue(host.History.IsDirty);

            var notes = (TextBox)((FrameworkElement)window.FindName("treeDestWad")).FindName("tbNotes");

            notes.Text = "notes of the user";

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.IsTrue(host.Wads.HasUnsavedChanges, "The undo went back to the saved point of the objects, but the notes are not saved.");
            Assert.IsTrue(host.History.IsDirty);
            Assert.AreEqual("notes of the user", host.Wads.Destination.UserNotes);
        });
    }

    [TestMethod]
    public void TheGameVersionKeepsTheUnsavedMarkOverAnUndoToTheSavedPoint()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            var combo = (ComboBox)((FrameworkElement)window.FindName("treeDestWad")).FindName("comboGameVersion");
            var current = host.Wads.Destination.GameVersion;

            combo.SelectedItem = combo.Items.Cast<object>().First(item => (TRVersion.Game)item != current);

            Assert.AreNotEqual(current, host.Wads.Destination.GameVersion, "The combo set the game version of the wad.");

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.IsTrue(host.Wads.HasUnsavedChanges, "The game version is not part of any step, and it is not saved.");
        });
    }

    [TestMethod]
    public void AnUnrecordedChangeWhileTheHistoryIsDirtyKeepsTheMarkOverAnUndoAndARedo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            // What a change of the notes or the game version does.
            host.Wads.MarkUnsaved();

            WadToolCommandTests.Run(host, "edit.undo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            WadToolCommandTests.Run(host, "edit.redo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
            Assert.IsTrue(host.History.IsDirty);
        });
    }

    [TestMethod]
    public void AChangeThatFailsHalfwayIsRecordedAsAStep_AndTheOriginalExceptionIsTheOneThatComesOut()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            string before = WadTextDump.Dump(wad);
            var failure = new InvalidOperationException("boom");

            var thrown = Assert.ThrowsException<InvalidOperationException>(() => host.WadHistory.RunRecorded<int>("StepRemoveObjects", () =>
            {
                wad.Remove(new WadStaticId(5));
                host.Wads.NotifyChanged(WadArea.Destination);

                throw failure;
            }));

            Assert.AreSame(failure, thrown);
            Assert.AreEqual(1, host.History.UndoDescriptions.Count, "What changed before the failure can be taken back.");
            Assert.IsFalse(wad.Statics.ContainsKey(new WadStaticId(5)));

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreEqual(before, WadTextDump.Dump(wad));

            // A failure before anything changed records nothing.
            host.WadHistory.History.Clear();

            Assert.ThrowsException<InvalidOperationException>(() => host.WadHistory.RunRecorded<int>("StepRemoveObjects", static () => throw new InvalidOperationException("early")));
            Assert.IsFalse(host.History.CanUndo);
        });
    }

    [TestMethod]
    public void TheEstimateCountsWhatOnlyTheStepKeepsAlive_AndNotTheInstancesThatTheWadHolds()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;

            // An object that is added: the wad holds it, so the step costs only its own overhead.
            using (var change = host.WadHistory.Begin("StepCreateObject"))
            {
                wad.Add(new WadStaticId(77), wad.Statics[new WadStaticId(5)]);

                Assert.AreEqual(WadChangeSize.EntryOverhead, change.CreateEntry()?.EstimatedBytes);
            }

            wad.Remove(new WadStaticId(77));

            // An object that is removed while another object still uses its textures: the object counts, the images do not.
            var removed = wad.Statics[new WadStaticId(6)];

            using (var change = host.WadHistory.Begin("StepRemoveObjects"))
            {
                wad.Remove(new WadStaticId(6));

                Assert.AreEqual(WadChangeSize.EntryOverhead + WadObjectSize.Estimate(removed), change.CreateEntry()?.EstimatedBytes);
            }

            wad.Statics[new WadStaticId(6)] = removed;

            // An object that moves to another slot as the same instance costs nothing but the overhead.
            var moving = wad.Statics[new WadStaticId(5)];

            using (var change = host.WadHistory.Begin("StepChangeSlot"))
            {
                wad.Statics.Remove(new WadStaticId(5));
                wad.Statics[new WadStaticId(55)] = moving;

                Assert.AreEqual(WadChangeSize.EntryOverhead, change.CreateEntry()?.EstimatedBytes);
            }

            wad.Statics.Remove(new WadStaticId(55));
            wad.Statics[new WadStaticId(5)] = moving;

            // Everything removed: the images that nothing else holds count, each once.
            var textures = new HashSet<Texture>(ReferenceEqualityComparer.Instance);
            long objects = 0;

            foreach (var wadObject in wad.Moveables.Values.Cast<IWadObject>().Concat(wad.Statics.Values).Concat(wad.SpriteSequences.Values))
            {
                objects += WadObjectSize.Estimate(wadObject);

                IEnumerable<WadMesh> meshes = wadObject switch
                {
                    WadMoveable moveable => moveable.Meshes.Concat(moveable.Skin is null ? [] : [moveable.Skin]),
                    WadStatic wadStatic => [wadStatic.Mesh],
                    _ => []
                };

                foreach (var poly in meshes.SelectMany(static mesh => mesh.Polys))
                    textures.Add(poly.Texture.Texture);

                // The images of the sprites are kept alive by a removed sprite sequence as well.
                if (wadObject is WadSpriteSequence sequence)
                {
                    foreach (var sprite in sequence.Sprites)
                        textures.Add(sprite.Texture);
                }
            }

            // The animated sets stay in the wad, and with them the images of their frames.
            textures.ExceptWith(wad.AnimatedTextureSets.SelectMany(static set => set.Frames).Select(static frame => frame.Texture));

            long images = textures.Sum(static texture => (long)texture.Image.DataSize);

            Assert.IsTrue(images > 0);

            using (var change = host.WadHistory.Begin("StepRemoveObjects"))
            {
                var all = wad.Moveables.Keys.Cast<IWadObjectId>().Concat(wad.Statics.Keys.Cast<IWadObjectId>()).Concat(wad.SpriteSequences.Keys.Cast<IWadObjectId>()).ToList();

                foreach (var id in all)
                    wad.Remove(id);

                Assert.AreEqual(WadChangeSize.EntryOverhead + objects + images, change.CreateEntry()?.EstimatedBytes);
            }
        });
    }

    [TestMethod]
    public void ALightingConversionCopiesNoPolygons_AndATextureConversionCopiesThemOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var ids = wad.Moveables.Keys.Cast<IWadObjectId>().Concat(wad.Statics.Keys.Cast<IWadObjectId>()).ToList();
            var meshes = WadObjectOperations.GatherObjectMeshes(wad, ids, out _);

            host.Wads.Destination = wad;

            // The lighting: a state is the type only.
            int converted;
            long lightingBytes;

            using (var change = host.WadHistory.Begin("StepConvertLighting", meshes, WadMeshParts.Lighting))
            {
                converted = WadObjectOperations.ConvertLighting(wad, ids, WadMeshLightingType.Normals);
                lightingBytes = change.CreateEntry()?.EstimatedBytes ?? -1;
            }

            Assert.IsTrue(converted > 0);
            Assert.AreEqual(WadChangeSize.EntryOverhead + converted * WadChangeSize.MeshStateBytes, lightingBytes, "A lighting conversion holds one number per mesh and no polygon.");

            // The mapping: a state holds the polygons before and after, as two arrays; the images are still used, so none is counted.
            var polygonsBefore = meshes.ToDictionary(static mesh => mesh, static mesh => mesh.Polys.ToArray());
            long textureBytes;

            using (var change = host.WadHistory.Begin("StepConvertTextureMapping", meshes, WadMeshParts.Polygons))
            {
                WadObjectOperations.ConvertUvMapping(wad, ids, uvMapped: true);
                textureBytes = change.CreateEntry()?.EstimatedBytes ?? -1;
            }

            var changed = meshes.Where(mesh => !mesh.Polys.SequenceEqual(polygonsBefore[mesh])).ToList();
            long polygons = changed.Sum(mesh => 2L * mesh.Polys.Count);

            Assert.IsTrue(changed.Count > 0);
            Assert.AreEqual(WadChangeSize.EntryOverhead + changed.Count * WadChangeSize.MeshStateBytes + polygons * WadObjectSize.PolygonBytes, textureBytes);
        });
    }

    [TestMethod]
    public void TheConsolidationCountsTheImagesThatOnlyTheStepStillReferences()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var ids = wad.Moveables.Keys.Cast<IWadObjectId>().Concat(wad.Statics.Keys.Cast<IWadObjectId>()).ToList();
            var meshes = WadObjectOperations.GatherObjectMeshes(wad, ids, out _);
            var imagesBefore = new HashSet<Texture>(meshes.SelectMany(static mesh => mesh.Polys).Select(static poly => poly.Texture.Texture), ReferenceEqualityComparer.Instance);

            // An animated set of the wad would hold the old page as well.
            wad.AnimatedTextureSets.Clear();
            host.Wads.Destination = wad;

            var polygonsBefore = meshes.ToDictionary(static mesh => mesh, static mesh => mesh.Polys.ToArray());

            using var change = host.WadHistory.Begin("StepConsolidateTextures", meshes, WadMeshParts.Polygons);

            Assert.IsTrue(WadObjectOperations.ConsolidateTextures(wad, ids, out _));

            // The wad as a whole: a skin that nothing consolidated may still hold an old page, and that page is not the step's.
            var wadMeshes = wad.Moveables.Values.SelectMany(static moveable => moveable.Meshes.Concat(moveable.Skin is null ? [] : [moveable.Skin])).Concat(wad.Statics.Values.Select(static wadStatic => wadStatic.Mesh));
            var imagesAfter = new HashSet<Texture>(wadMeshes.SelectMany(static mesh => mesh.Polys).Select(static poly => poly.Texture.Texture), ReferenceEqualityComparer.Instance);
            long gone = imagesBefore.Where(texture => !imagesAfter.Contains(texture)).Sum(static texture => (long)texture.Image.DataSize);

            var changed = meshes.Where(mesh => !mesh.Polys.SequenceEqual(polygonsBefore[mesh])).ToList();

            Assert.IsTrue(gone > 0, "The consolidation replaced the old pages.");

            long bytes = change.CreateEntry()?.EstimatedBytes ?? -1;
            long polygons = changed.Sum(mesh => 2L * mesh.Polys.Count);
            long kept = bytes - WadChangeSize.EntryOverhead - changed.Count * WadChangeSize.MeshStateBytes - polygons * WadObjectSize.PolygonBytes;

            Assert.AreEqual(gone, kept, "The images that the polygons before the step reference and the wad no longer does are kept alive by the step, each once.");
        });
    }

    [TestMethod]
    public void ATextureConversionOfMeshesThatTwoObjectsShareIsOneStepForTheMesh_AndUndoesAndRedoesExactly()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            // The two statics hold one mesh instance.
            wad.Statics[new WadStaticId(6)].Mesh = wad.Statics[new WadStaticId(5)].Mesh;

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var shared = wad.Statics[new WadStaticId(5)].Mesh;
            var arguments = new ObjectIdsArguments([new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 6)]);
            string before = WadTextDump.Dump(wad);

            Assert.AreEqual(CommandRunOutcome.Completed, WadToolCommandTests.Run(host, WadToolCommandIds.LightingToVertexColors, arguments).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, WadToolCommandTests.Run(host, WadToolCommandIds.UvToUvMapped, arguments).Outcome);

            string after = WadTextDump.Dump(wad);

            Assert.AreNotEqual(before, after);

            WadToolCommandTests.Run(host, "edit.undo");
            WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreEqual(before, WadTextDump.Dump(wad));
            Assert.AreSame(shared, wad.Statics[new WadStaticId(5)].Mesh);
            Assert.AreSame(shared, wad.Statics[new WadStaticId(6)].Mesh, "The two objects still share the mesh after the undo.");

            WadToolCommandTests.Run(host, "edit.redo");
            WadToolCommandTests.Run(host, "edit.redo");

            Assert.AreEqual(after, WadTextDump.Dump(wad));
            Assert.AreSame(wad.Statics[new WadStaticId(5)].Mesh, wad.Statics[new WadStaticId(6)].Mesh);
        });
    }

    [TestMethod]
    public void AStepRefusesToUndoOverAChangeThatNothingRecorded_AndTheWadStaysAsThatChangeLeftIt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;

            // A removal, then something puts another object into the slot without a step or a barrier.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            var newcomer = new WadStatic(new WadStaticId(5)) { Mesh = new WadMesh() };

            wad.Statics[new WadStaticId(5)] = newcomer;

            var result = host.History.UndoAsync().AsTask().GetAwaiter().GetResult();

            Assert.AreEqual(UndoOutcome.Refused, result.Outcome);
            StringAssert.Contains(result.Message, "slot", StringComparison.OrdinalIgnoreCase);
            Assert.AreSame(newcomer, wad.Statics[new WadStaticId(5)], "The object that came after the step was not overwritten.");
            Assert.IsFalse(host.History.CanUndo, "A refusal that cannot be undone later drops the step.");
        });
    }

    [TestMethod]
    public void AStepRefusesToUndoOverAMeshThatWasChangedAfterIt_AndToRedoOverOneChangedAfterTheUndo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var mesh = wad.Statics[new WadStaticId(5)].Mesh;

            host.Wads.Destination = wad;

            WadToolCommandTests.Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 5)]));
            Assert.AreEqual(WadMeshLightingType.Normals, mesh.LightingType);

            // An editor that missed its barrier set the lighting back.
            mesh.LightingType = WadMeshLightingType.VertexColors;

            var undone = host.History.UndoAsync().AsTask().GetAwaiter().GetResult();

            Assert.AreEqual(UndoOutcome.Refused, undone.Outcome);

            // Redo: an undo that worked, then a change of the mesh.
            WadToolCommandTests.Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 5)]));
            Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

            mesh.LightingType = WadMeshLightingType.Normals;

            var redone = host.History.RedoAsync().AsTask().GetAwaiter().GetResult();

            Assert.AreEqual(UndoOutcome.Refused, redone.Outcome);
        });
    }

    [TestMethod]
    public void TheDebugMeshEditorEndsTheHistoryLikeTheOneOfTheToolsMenu()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var shell = host.Provider.GetRequiredService<WadToolShell>();

            host.Wads.Destination = WadFixture.Create();
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            host.Editors.OnShowMeshEditor = static () => { };
            shell.ShowDebugMeshEditor();

            Assert.IsTrue(host.History.CanUndo, "An editor that changed nothing leaves the history.");

            host.Editors.OnShowMeshEditor = () => host.Wads.NotifyChanged(WadArea.Destination);
            shell.ShowDebugMeshEditor();

            Assert.IsFalse(host.History.CanUndo);

            var result = host.History.UndoAsync().AsTask().GetAwaiter().GetResult();

            Assert.AreEqual(UndoOutcome.NothingToApply, result.Outcome);
            StringAssert.Contains(result.Message, "Edit meshes");
        });
    }

    [TestMethod]
    public void ACanceledDialogRecordsNothing_AndAnAnsweredOneIsOneStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            // Create: the slot dialog is canceled.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectNewMoveable);

            Assert.IsFalse(host.History.CanUndo);
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
            Assert.AreEqual(1, host.Dialogs.Calls);

            // Create: answered.
            host.Dialogs.SlotAnswers.Enqueue(new WadMoveableId(100));
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectNewMoveable);

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(100)));
            Assert.AreEqual(1, host.History.UndoDescriptions.Count);

            WadToolCommandTests.Run(host, "edit.undo");
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(100)));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            // Change slot: canceled, then answered.
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(39) };
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectChangeSlot);

            Assert.IsFalse(host.History.CanUndo, "The slot dialog was canceled.");

            string before = WadTextDump.Dump(wad);

            host.Dialogs.SlotAnswers.Enqueue(new WadMoveableId(200));
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectChangeSlot);

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(200)));
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(39)));

            WadToolCommandTests.Run(host, "edit.undo");
            Assert.AreEqual(before, WadTextDump.Dump(wad));
        });
    }

    [TestMethod]
    public void ACopyOntoAnOccupiedSlotRecordsNothingWhenTheQuestionIsCanceled_AndOneStepThatBringsTheOldObjectBackWhenItIsReplaced()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var source = WadFixture.CreateSource();

            // The source has an object in a slot that the destination holds too.
            source.Add(new WadMoveableId(37), wad.Moveables[new WadMoveableId(37)]);
            host.Wads.Destination = wad;
            host.Wads.Source = source;
            host.Wads.MarkSaved();
            host.SelectInTree(WadArea.Source, [new WadMoveableId(37)]);

            var original = wad.Moveables[new WadMoveableId(37)];
            string before = WadTextDump.Dump(wad);

            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.IsFalse(host.History.CanUndo, "The question was canceled.");
            Assert.AreEqual(before, WadTextDump.Dump(wad));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.AreNotSame(original, wad.Moveables[new WadMoveableId(37)]);
            Assert.AreEqual(1, host.History.UndoDescriptions.Count);

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreSame(original, wad.Moveables[new WadMoveableId(37)], "The replaced object comes back as the same instance.");
            Assert.AreEqual(before, WadTextDump.Dump(wad));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void TheFirstSaveOfANewWadReloadsItAndEndsTheHistory()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "wadtool-save-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(folder);

            try
            {
                using var host = new WadToolTestHost();
                var wad = WadFixture.Create();

                wad.FileName = null;
                host.Wads.Destination = wad;
                WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

                Assert.IsTrue(host.History.CanUndo);

                string path = Path.Combine(folder, "new.wad2");

                host.Dialogs.SavePath = path;

                var run = WadToolCommandTests.Run(host, WadToolCommandIds.FileSave);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
                Assert.AreEqual(path, host.Wads.Destination.FileName);
                Assert.IsFalse(host.Wads.HasUnsavedChanges);
                Assert.IsFalse(host.History.CanUndo, "The save loaded the wad again: it is a new wad, and the old steps belong to the old one.");
                Assert.IsFalse(host.History.CanRedo);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void TheAnimatedTextureEditorMarksTheWadUnsavedOnlyWhenItChangedTheSets()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var destination = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");

            Assert.IsFalse(AnimatedTextureChanges.Run(destination, static () => { }));
            Assert.IsFalse(host.Wads.HasUnsavedChanges, "An editor that closed with the same sets leaves the mark alone.");

            // The editor changes the speed of a set in place, as the dialog does.
            Assert.IsTrue(AnimatedTextureChanges.Run(destination, () => wad.AnimatedTextureSets[0].Fps += 1.0f));
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
            Assert.IsTrue(host.History.IsDirty);
        });
    }

    [TestMethod]
    public void AChangeInTheAnimatedTextureEditorIsOneStep_AndTheStepsBeforeItStay()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var destination = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
            string saved = WadTextDump.Dump(wad);

            // An older step that changed the sets as well.
            WadToolCommandTests.Run(host, WadToolCommandIds.AnimatedSetsEdit, new EditAnimatedSetArguments(0, Name: "Lava", Fps: 4));

            string before = WadTextDump.Dump(wad);

            AnimatedTextureChanges.Run(destination, () =>
            {
                wad.AnimatedTextureSets[0].Fps += 1.0f;
                wad.AnimatedTextureSets.Add(wad.AnimatedTextureSets[0].Clone());
            });

            string after = WadTextDump.Dump(wad);

            Assert.AreNotEqual(before, after);

            for (int round = 0; round < 2; round++)
            {
                WadToolCommandTests.Run(host, "edit.undo");
                Assert.AreEqual(before, WadTextDump.Dump(wad));
                Assert.IsTrue(host.Wads.HasUnsavedChanges);

                // The editor closes without a change: the step can still be done again.
                AnimatedTextureChanges.Run(destination, static () => { });
                Assert.IsTrue(host.History.CanRedo);

                WadToolCommandTests.Run(host, "edit.undo");
                Assert.AreEqual(saved, WadTextDump.Dump(wad));
                Assert.IsFalse(host.Wads.HasUnsavedChanges, "Nothing differs from the saved wad.");

                WadToolCommandTests.Run(host, "edit.redo");
                WadToolCommandTests.Run(host, "edit.redo");
                Assert.AreEqual(after, WadTextDump.Dump(wad));
                Assert.IsTrue(host.Wads.HasUnsavedChanges);
            }
        });
    }

    [TestMethod]
    public void AnAnimatedTextureEditorThatACancelledMeshEditorOpened_LeavesItsStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;

            var destination = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
            string before = WadTextDump.Dump(wad);

            host.Wads.MarkSaved();
            host.WadHistory.RunUnrecorded("BarrierEditMeshes", () => AnimatedTextureChanges.Run(destination, () => wad.AnimatedTextureSets[0].Fps += 1.0f));
            WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreEqual(before, WadTextDump.Dump(wad));
        });
    }

    [TestMethod]
    public void TheMeshEditorEndsTheHistoryOnlyForARealEdit_NotForTheEventOfASelectionThatClearsItsUndo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var shell = host.Provider.GetRequiredService<WadToolShell>();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            void Edit(params UndoStackEvent[] events)
            {
                host.Editors.OnShowMeshEditor = () =>
                {
                    var destination = host.Workspace.Destination!;
                    using var session = WadEditorSessions.Of(destination).Open(new WadTarget(destination));
                    var editor = new MeshEditorWindowViewModel(session, host.Provider.GetRequiredService<IMessenger>(), host.Session.Configuration);

                    foreach (var undoEvent in events)
                    {
                        editor.OnUndoStackChanged(new UndoStackChangedMessage(undoEvent.Undo, undoEvent.Redo));
                    }

                    editor.OkCommand.Execute(null);
                    editor.OnClosed();
                };

                shell.ShowDebugMeshEditor();
            }

            // Selecting another mesh forgets the undo of the editor and raises the event with nothing possible.
            Edit(new UndoStackEvent(false, false));

            Assert.IsTrue(host.History.CanUndo, "The editor edited nothing: the history stays.");

            // An edit that can be undone is a real one.
            Edit(new UndoStackEvent(true, false));

            Assert.IsFalse(host.History.CanUndo);
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    private readonly record struct UndoStackEvent(bool Undo, bool Redo);

    [TestMethod]
    public void TheCloseBoxOfThePropertiesDialogIsACancel_AndTheValuesThatWereWrittenLiveGoBack()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var moveable = wad.Moveables[new WadMoveableId(35)];

            host.Wads.Destination = wad;

            var destination = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
            var dialog = new LuaPropertiesWindowViewModel(destination, new WadMoveableId(35), host.Provider.GetRequiredService<ILocalizationService>());
            int before = moveable.LuaProperties.Count;

            // The grid writes into the object as the user edits.
            moveable.LuaProperties.SetValue("written_live", "1");

            Assert.AreEqual(before + 1, moveable.LuaProperties.Count);
            Assert.IsTrue(dialog.CanClose());
            Assert.AreEqual(before, moveable.LuaProperties.Count, "The window was closed with its close box: the values are back.");
            Assert.AreEqual(false, dialog.DialogResult);
        });
    }

    [TestMethod]
    public void ARefusedUndoMarksTheWadUnsavedAndTellsTheUser_SoTheSavedPointCannotBeReachedOverTheChangeThatStays()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            _ = host.Provider.GetRequiredService<UndoRefusalReporter>();
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            // Two steps; the slot of the second one is then changed by something that recorded nothing.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 6)]));
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            wad.Statics[new WadStaticId(5)] = new WadStatic(new WadStaticId(5)) { Mesh = new WadMesh() };

            var refused = WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreEqual(CommandRunOutcome.Completed, refused.Outcome, "The Toolkit answers a refusal as data.");
            Assert.AreEqual(1, host.Messages.Informations.Count, "The user is told why nothing happened.");
            StringAssert.Contains(host.Messages.Informations[0], "cannot be undone");

            // The older step goes back to the saved point of the file, and the mark stays: the object that the refused step left in the wad is not in the file.
            WadToolCommandTests.Run(host, "edit.undo");

            Assert.IsTrue(wad.Statics.ContainsKey(new WadStaticId(6)));
            Assert.IsTrue(host.Wads.HasUnsavedChanges, "The wad differs from the file by the change of the refused step.");
        });
    }

    [TestMethod]
    public void ACommitThatThrowsMarksTheWadUnsaved_AndTheExceptionIsTheOneThatComesOut()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            // An animation that is null makes the estimate of the removed object fail in the commit.
            wad.Moveables[new WadMoveableId(39)].Animations.Add(null!);
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            Assert.IsFalse(host.History.IsDirty);

            Assert.ThrowsException<NullReferenceException>(() => host.WadHistory.RunRecorded("StepRemoveObjects", () =>
            {
                wad.Remove(new WadMoveableId(39));
                host.Wads.NotifyChanged(WadArea.Destination);

                return 0;
            }));

            Assert.IsFalse(host.History.CanUndo, "No step was recorded.");
            Assert.IsTrue(host.History.IsDirty);
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void AChangeCannotBeginWhileAnotherIsRecorded_AndTheCounterIsBalancedAfterwards()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();

            Assert.IsFalse(host.WadHistory.IsRecording);

            using (var outer = host.WadHistory.Begin("StepRemoveObjects"))
            {
                Assert.IsTrue(host.WadHistory.IsRecording);
                Assert.ThrowsException<InvalidOperationException>(() => host.WadHistory.Begin("StepRemoveObjects"));
                Assert.IsTrue(host.WadHistory.IsRecording, "The refused change did not end the first.");

                outer.Commit();
            }

            Assert.IsFalse(host.WadHistory.IsRecording);

            using var next = host.WadHistory.Begin("StepRemoveObjects");

            Assert.IsTrue(host.WadHistory.IsRecording);
        });
    }

    [TestMethod]
    public void EveryQuestionOfACopyIsAskedBeforeTheWadChanges_AndACancelAtAnyOfThemChangesNothing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var source = WadFixture.CreateSource();

            // The source holds two objects whose slots the destination holds too.
            source.Add(new WadMoveableId(37), wad.Moveables[new WadMoveableId(37)]);
            source.Add(new WadMoveableId(39), wad.Moveables[new WadMoveableId(39)]);
            host.Wads.Destination = wad;
            host.Wads.Source = source;
            host.Wads.MarkSaved();
            host.SelectInTree(WadArea.Source, [new WadMoveableId(37), new WadMoveableId(39)]);

            string before = WadTextDump.Dump(wad);
            var recordingAtQuestions = new List<bool>();
            var dumpsAtQuestions = new List<string>();

            host.Dialogs.OnAsked = _ =>
            {
                recordingAtQuestions.Add(host.WadHistory.IsRecording);
                dumpsAtQuestions.Add(WadTextDump.Dump(wad));
            };

            void AssertNothingChanged(string why)
            {
                Assert.IsFalse(host.History.CanUndo, why);
                Assert.IsFalse(host.Wads.HasUnsavedChanges, why);
                Assert.AreEqual(before, WadTextDump.Dump(wad), why);
            }

            // The first question is canceled.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);
            AssertNothingChanged("The first question was canceled.");

            // The first one is answered with a replacement, the second one is canceled: the first replacement is not made.
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Cancel);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);
            AssertNothingChanged("The second question was canceled after the first replacement was answered.");

            // The slot dialog after a "No" is canceled.
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.No);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);
            AssertNothingChanged("The slot dialog was canceled.");

            // The slot dialog of the copy to a chosen slot is canceled.
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSourceToSlot);
            AssertNothingChanged("The slot dialog of the copy to a slot was canceled.");

            Assert.IsTrue(dumpsAtQuestions.Count >= 5);
            Assert.IsTrue(recordingAtQuestions.All(static recording => !recording), "No question was asked while a step was recording.");
            Assert.IsTrue(dumpsAtQuestions.All(dump => dump == before), "No question was asked after the wad changed.");

            // All answered: both replacements, in one step.
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);
            host.Dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.AreEqual(1, host.History.UndoDescriptions.Count);

            WadToolCommandTests.Run(host, "edit.undo");
            Assert.AreEqual(before, WadTextDump.Dump(wad));
        });
    }

    [TestMethod]
    public void TheCharacterQuestionIsAskedBeforeTheStepWhenTheReferenceWadIsMissing_AndTheCopyCompletes()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();
            using var host = new WadToolTestHost(referenceWad: new TombEngineReferenceWad(Path.Combine(folder.Path, "missing.wad2")));

            var (wad, before) = ArrangeCharacterCopy(host);
            var recordingAtQuestions = new List<bool>();

            host.Dialogs.OnAsked = request => recordingAtQuestions.Add(host.WadHistory.IsRecording);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.AreEqual(1, host.Dialogs.Requests.Count(static request => request == nameof(IWadObjectPrompts.WarnReferenceWadMissing)));
            Assert.AreEqual(0, host.Dialogs.Requests.Count(static request => request == nameof(IWadObjectPrompts.AskReplaceIncompatibleLara)));
            Assert.IsTrue(recordingAtQuestions.All(static recording => !recording), "It was asked before the step began.");
            Assert.AreEqual(before + 1, wad.Moveables.Count, "The copy completed.");
            Assert.AreEqual(1, host.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void TheCharacterObjectOfTheReferenceWadReplacesTheCopiedOneWhenTheUserAgrees()
    {
        StaUiThread.Run(() =>
        {
            using var folder = new TempFolder();

            // The reference wad has a character object with the animations of the rich fixture moveable; the legacy one has fewer.
            var reference = WadFixture.Create();

            reference.Add(new WadMoveableId(0), reference.Moveables[new WadMoveableId(WadFixture.RichMoveableId)]);
            Wad2Writer.SaveToFile(reference, Path.Combine(folder.Path, "reference.wad2"));

            using var host = new WadToolTestHost(referenceWad: new TombEngineReferenceWad(Path.Combine(folder.Path, "reference.wad2")));

            var (wad, before) = ArrangeCharacterCopy(host);
            var recordingAtQuestions = new List<bool>();
            var legacyAnimations = host.Wads.Source.Moveables[new WadMoveableId(0)].Animations.Count;

            host.Dialogs.LaraAnswer = true;
            host.Dialogs.OnAsked = request => recordingAtQuestions.Add(host.WadHistory.IsRecording);
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.AreEqual(1, host.Dialogs.Requests.Count(static request => request == nameof(IWadObjectPrompts.AskReplaceIncompatibleLara)));
            Assert.IsTrue(recordingAtQuestions.All(static recording => !recording), "It was asked before the step began.");
            Assert.AreEqual(before + 1, wad.Moveables.Count, "The copy completed.");

            var copied = wad.Moveables.Values.Single(moveable => moveable.Id.TypeId == 0);

            Assert.AreEqual(reference.Moveables[new WadMoveableId(0)].Animations.Count, copied.Animations.Count, "The object of the reference wad was copied.");
            Assert.AreNotEqual(legacyAnimations, copied.Animations.Count);
            Assert.AreEqual(1, host.History.UndoDescriptions.Count);
        });
    }

    // A legacy character object (slot 0 of the source) is copied into a wad of the newer engine; returns the wad and its count of moveables.
    private static (Wad2 Wad, int Count) ArrangeCharacterCopy(WadToolTestHost host)
    {
        var wad = WadFixture.Create();
        var source = WadFixture.CreateSource();

        source.Add(new WadMoveableId(0), source.Moveables[new WadMoveableId(WadFixture.SourceMoveableId)]);
        wad.GameVersion = TRVersion.Game.TombEngine;
        host.Wads.Destination = wad;
        host.Wads.Source = source;
        host.Wads.MarkSaved();
        host.SelectInTree(WadArea.Source, [new WadMoveableId(0)]);

        return (wad, wad.Moveables.Count);
    }

    private sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-ref-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }

    [TestMethod]
    public void ACopyToAChosenSlotIsOneStep_AndUndoTakesItBack()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.Source = WadFixture.CreateSource();
            host.Wads.MarkSaved();
            host.SelectInTree(WadArea.Source, [new WadMoveableId(41)]);

            string before = WadTextDump.Dump(wad);

            host.Dialogs.SlotAnswers.Enqueue(new WadMoveableId(150));
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectCopyFromSourceToSlot);

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(150)));
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(41)));
            Assert.AreEqual(1, host.History.UndoDescriptions.Count);

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.AreEqual(before, WadTextDump.Dump(wad));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            WadToolCommandTests.Run(host, "edit.redo");

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(150)));
        });
    }

    [TestMethod]
    public void ACommandThatFailsHalfwayThroughTheHostLeavesAStepThatTakesTheHalfBack()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            // The second object cannot be converted: its first polygon has no texture.
            var broken = wad.Statics[new WadStaticId(6)].Mesh;
            var poly = broken.Polys[0];

            poly.Texture.Texture = null!;
            broken.Polys[0] = poly;

            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var first = wad.Statics[new WadStaticId(5)].Mesh;
            var polygonsBefore = first.Polys.ToArray();

            var run = WadToolCommandTests.Run(host, WadToolCommandIds.UvToUvMapped, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 6)]));

            Assert.AreEqual(CommandRunOutcome.Failed, run.Outcome);
            Assert.IsFalse(first.Polys.SequenceEqual(polygonsBefore), "The first object was converted before the failure.");
            Assert.IsTrue(host.History.CanUndo, "What changed before the failure is a step.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            WadToolCommandTests.Run(host, "edit.undo");

            Assert.IsTrue(first.Polys.SequenceEqual(polygonsBefore));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }
}
