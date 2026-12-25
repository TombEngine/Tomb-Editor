using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using TestSupport;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>
/// The commands of WadTool: every command is registered once with the kind that says what it needs, the availability follows the wads and the selection, the interactive
/// commands ask through the dialogs of the program, and the host is what the views run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolCommandTests
{
    // The id, the kind, the key of the title and whether a key can run it, of each command. A change of a kind is deliberate: it changes what an agent may run.
    private static readonly (string Id, CommandKind Kind, string TitleKey, bool HasKeyScope)[] s_commands =
    [
        (WadToolCommandIds.FileNew, CommandKind.Interactive, "FileNew", true),
        (WadToolCommandIds.FileOpenDestination, CommandKind.Interactive, "FileOpenDestination", true),
        (WadToolCommandIds.FileOpenSource, CommandKind.Interactive, "FileOpenSource", true),
        (WadToolCommandIds.FileSave, CommandKind.Interactive, "FileSave", true),
        (WadToolCommandIds.FileSaveAs, CommandKind.Interactive, "FileSaveAs", true),
        (WadToolCommandIds.FileClearRecent, CommandKind.Action, "FileClearRecent", true),
        (WadToolCommandIds.FileExit, CommandKind.Interactive, "FileExit", true),
        (WadToolCommandIds.ReferenceLoad, CommandKind.Interactive, "ReferenceLoad", true),
        (WadToolCommandIds.ReferenceUnload, CommandKind.Action, "ReferenceUnload", true),
        (WadToolCommandIds.ObjectNewMoveable, CommandKind.Interactive, "ObjectNewMoveable", true),
        (WadToolCommandIds.ObjectNewStatic, CommandKind.Interactive, "ObjectNewStatic", true),
        (WadToolCommandIds.ObjectNewSpriteSequence, CommandKind.Interactive, "ObjectNewSpriteSequence", true),
        (WadToolCommandIds.ObjectEdit, CommandKind.Interactive, "ObjectEdit", true),
        (WadToolCommandIds.ObjectEditSkeleton, CommandKind.Interactive, "ObjectEditSkeleton", true),
        (WadToolCommandIds.ObjectEditProperties, CommandKind.Interactive, "ObjectEditProperties", true),
        (WadToolCommandIds.ObjectExportModel, CommandKind.Interactive, "ObjectExportModel", true),
        (WadToolCommandIds.ObjectResizeModel, CommandKind.Interactive, "ObjectResizeModel", true),
        (WadToolCommandIds.ObjectChangeSlot, CommandKind.Interactive, "ObjectChangeSlot", true),
        (WadToolCommandIds.ObjectDelete, CommandKind.Interactive, "ObjectDelete", true),
        (WadToolCommandIds.ObjectCopyFromSource, CommandKind.Interactive, "ObjectCopyFromSource", true),
        (WadToolCommandIds.ObjectCopyFromSourceToSlot, CommandKind.Interactive, "ObjectCopyFromSourceToSlot", true),
        (WadToolCommandIds.ObjectRemove, CommandKind.Action, "ObjectRemove", false),
        (WadToolCommandIds.ObjectAssignId, CommandKind.Action, "ObjectAssignId", false),
        (WadToolCommandIds.LightingToVertexColors, CommandKind.Action, "LightingToVertexColors", false),
        (WadToolCommandIds.LightingToNormals, CommandKind.Action, "LightingToNormals", false),
        (WadToolCommandIds.UvToTiled, CommandKind.Action, "UvToTiled", false),
        (WadToolCommandIds.UvToUvMapped, CommandKind.Action, "UvToUvMapped", false),
        (WadToolCommandIds.TexturesConsolidate, CommandKind.Action, "TexturesConsolidate", false),
        (WadToolCommandIds.WadInfo, CommandKind.Query, "WadInfo", false),
        (WadToolCommandIds.ObjectsList, CommandKind.Query, "ObjectsList", false),
        (WadToolCommandIds.ObjectGet, CommandKind.Query, "ObjectGet", false),
        (WadToolCommandIds.TexturesList, CommandKind.Query, "TexturesList", false),
        (WadToolCommandIds.AnimationsList, CommandKind.Query, "AnimationsList", false),
        (WadToolCommandIds.AnimationGet, CommandKind.Query, "AnimationGet", false),
        (WadToolCommandIds.SpritesList, CommandKind.Query, "SpritesList", false),
        (WadToolCommandIds.WadValidate, CommandKind.Query, "WadValidate", false),
        (WadToolCommandIds.SpriteAdd, CommandKind.Action, "SpriteAdd", false),
        (WadToolCommandIds.SpriteReplace, CommandKind.Action, "SpriteReplace", false),
        (WadToolCommandIds.SpriteRemove, CommandKind.Action, "SpriteRemove", false),
        (WadToolCommandIds.SpriteAlign, CommandKind.Action, "SpriteAlign", false),
        (WadToolCommandIds.WadNew, CommandKind.Action, "WadNew", false),
        (WadToolCommandIds.WadOpen, CommandKind.Action, "WadOpen", false),
        (WadToolCommandIds.WadSave, CommandKind.Action, "WadSave", false),
        (WadToolCommandIds.ObjectCreate, CommandKind.Action, "ObjectCreate", false),
        (WadToolCommandIds.ObjectCopy, CommandKind.Action, "ObjectCopy", false),
        (WadToolCommandIds.ObjectSetLuaProperties, CommandKind.Action, "ObjectSetLuaProperties", false),
        (WadToolCommandIds.StaticImport, CommandKind.Action, "StaticImport", false),
        (WadToolCommandIds.StaticSetProperties, CommandKind.Action, "StaticSetProperties", false),
        (WadToolCommandIds.MeshImport, CommandKind.Action, "MeshImport", false),
        (WadToolCommandIds.MeshExport, CommandKind.Action, "MeshExport", false),
        (WadToolCommandIds.ModelExport, CommandKind.Action, "ModelExport", false),
        (WadToolCommandIds.ModelResize, CommandKind.Action, "ModelResize", false),
        (WadToolCommandIds.TextureReplace, CommandKind.Action, "TextureReplace", false),
        (WadToolCommandIds.TextureExport, CommandKind.Action, "TextureExport", false),
        (WadToolCommandIds.AnimationAdd, CommandKind.Action, "AnimationAdd", false),
        (WadToolCommandIds.AnimationDelete, CommandKind.Action, "AnimationDelete", false),
        (WadToolCommandIds.AnimationSetProperties, CommandKind.Action, "AnimationSetProperties", false),
        (WadToolCommandIds.AnimationSetStateChanges, CommandKind.Action, "AnimationSetStateChanges", false),
        (WadToolCommandIds.AnimationSetCommands, CommandKind.Action, "AnimationSetCommands", false),
        (WadToolCommandIds.AnimationFileList, CommandKind.Query, "AnimationFileList", false),
        (WadToolCommandIds.AnimationImport, CommandKind.Action, "AnimationImport", false),
        (WadToolCommandIds.AnimationImportBatch, CommandKind.Action, "AnimationImportBatch", false),
        (WadToolCommandIds.AnimationExport, CommandKind.Action, "AnimationExport", false),
        (WadToolCommandIds.AnimationGetFrames, CommandKind.Query, "AnimationGetFrames", false),
        (WadToolCommandIds.AnimationSetFrames, CommandKind.Action, "AnimationSetFrames", false),
        (WadToolCommandIds.AnimationInsertFrames, CommandKind.Action, "AnimationInsertFrames", false),
        (WadToolCommandIds.AnimationDeleteFrames, CommandKind.Action, "AnimationDeleteFrames", false),
        (WadToolCommandIds.AnimationInterpolateFrames, CommandKind.Action, "AnimationInterpolateFrames", false),
        (WadToolCommandIds.AnimationResample, CommandKind.Action, "AnimationResample", false),
        (WadToolCommandIds.AnimationMirror, CommandKind.Action, "AnimationMirror", false),
        (WadToolCommandIds.AnimationReverse, CommandKind.Action, "AnimationReverse", false),
        (WadToolCommandIds.AnimationSplit, CommandKind.Action, "AnimationSplit", false),
        (WadToolCommandIds.AnimationFix, CommandKind.Action, "AnimationFix", false),
        (WadToolCommandIds.AnimationSetBoundingBoxes, CommandKind.Action, "AnimationSetBoundingBoxes", false),
        (WadToolCommandIds.SkeletonSetBones, CommandKind.Action, "SkeletonSetBones", false),
        (WadToolCommandIds.SkeletonAddBone, CommandKind.Action, "SkeletonAddBone", false),
        (WadToolCommandIds.SkeletonRemoveBone, CommandKind.Action, "SkeletonRemoveBone", false),
        (WadToolCommandIds.SkeletonMoveBone, CommandKind.Action, "SkeletonMoveBone", false),
        (WadToolCommandIds.StaticSetLights, CommandKind.Action, "StaticSetLights", false),
        (WadToolCommandIds.MeshGetFaces, CommandKind.Query, "MeshGetFaces", false),
        (WadToolCommandIds.MeshGetVertices, CommandKind.Query, "MeshGetVertices", false),
        (WadToolCommandIds.MeshSetFaces, CommandKind.Action, "MeshSetFaces", false),
        (WadToolCommandIds.MeshSetVertices, CommandKind.Action, "MeshSetVertices", false),
        (WadToolCommandIds.MeshSetProperties, CommandKind.Action, "MeshSetProperties", false),
        (WadToolCommandIds.WadConvertToTombEngine, CommandKind.Action, "WadConvertToTombEngine", false),
        (WadToolCommandIds.AnimatedSetsList, CommandKind.Query, "AnimatedSetsList", false),
        (WadToolCommandIds.AnimatedSetsAdd, CommandKind.Action, "AnimatedSetsAdd", false),
        (WadToolCommandIds.AnimatedSetsEdit, CommandKind.Action, "AnimatedSetsEdit", false),
        (WadToolCommandIds.AnimatedSetsRemove, CommandKind.Action, "AnimatedSetsRemove", false),
        (WadToolCommandIds.ReferenceSounds, CommandKind.Query, "ReferenceSounds", false),
        (WadToolCommandIds.ReferenceOpen, CommandKind.Action, "ReferenceOpen", false),
        (WadToolCommandIds.ToolsAnimatedTextures, CommandKind.Interactive, "ToolsAnimatedTextures", true),
        (WadToolCommandIds.ToolsMeshEditor, CommandKind.Interactive, "ToolsMeshEditor", true),
        (WadToolCommandIds.ToolsItemProperties, CommandKind.Interactive, "ToolsItemProperties", true),
        (WadToolCommandIds.ToolsConvertToTombEngine, CommandKind.Interactive, "ToolsConvertToTombEngine", true),
        (WadToolCommandIds.ToolsOptions, CommandKind.Interactive, "ToolsOptions", true),
        (WadToolCommandIds.HelpAbout, CommandKind.Interactive, "HelpAbout", true),
        ("edit.undo", CommandKind.Action, "EditUndo", true),
        ("edit.redo", CommandKind.Action, "EditRedo", true)
    ];

    [TestMethod]
    public void TheHostHasEveryCommandOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            string[] ids = [.. host.Host.Catalog.Descriptors.Select(descriptor => descriptor.Id)];

            CollectionAssert.AreEquivalent(s_commands.Select(command => command.Id).ToArray(), ids);
            Assert.AreEqual(ids.Length, ids.Distinct(StringComparer.Ordinal).Count(), "No id is registered twice.");
            Assert.AreSame(host.Host, host.Provider.GetRequiredService<CommandHost>(), "There is one host.");
        });
    }

    [TestMethod]
    public void EveryCommandHasTheKindOfTheTable_AndALocalizedTitleAndCategory()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var text = host.Provider.GetRequiredService<ILocalizationService>();

            foreach (var (id, kind, titleKey, _) in s_commands)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(kind, descriptor.Kind, id);

                Assert.IsTrue(text.TryGet("~WadToolCommands." + titleKey, out string? title), id + " has no title text.");
                Assert.AreEqual(title, descriptor.Title, id);

                Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Category), id + " has no category.");
                Assert.IsFalse(descriptor.Category!.StartsWith("Category", StringComparison.Ordinal), id + " has the key of its category and not the text.");

                if (kind is not CommandKind.Interactive)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Description), id + " is for agents and has no description.");
            }
        });
    }

    [TestMethod]
    public void EveryTextOfTheCommandFileIsUsed_AndEveryUsedTextIsThere()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var text = host.Provider.GetRequiredService<ILocalizationService>();

            // The texts that no descriptor names: the reasons of the availability, the titles that the undo commands build, the header of the Edit menu, and the texts of the undo history
            // (the steps, the barriers and the refusals, which the history tests read through the history), and the refusals of the agent bridge.
            string[] textsOfOtherParts =
            [
                "NoDestinationWad", "NothingToSave", "NoReferenceLevel", "NoMoveableSelected", "NoDestinationModelSelected", "NoDestinationSelection",
                "EditUndoNext", "EditRedoNext", "UndoAgentRun", "MenuEdit",
                "StepCreateObject", "StepChangeSlot", "StepCopyObjects", "StepConvertLighting", "StepConvertTextureMapping", "StepConsolidateTextures", "StepRemoveObjects",
                "StepSetLuaProperties", "StepSetStaticProperties", "StepImportStatic", "StepImportMesh", "StepReplaceTexture",
                "StepAddAnimation", "StepDeleteAnimation", "StepSetAnimationProperties", "StepImportAnimation", "StepResizeModel", "StepImportAnimations",
                "StepSetKeyFrames", "StepInsertKeyFrames", "StepDeleteKeyFrames", "StepInterpolateKeyFrames", "StepResampleAnimation",
                "StepMirrorAnimation", "StepReverseAnimation", "StepSplitAnimation", "StepFixAnimations", "StepSetBoundingBoxes",
                "StepSetStateChanges", "StepSetAnimCommands", "StepAddSprites", "StepReplaceSprite", "StepRemoveSprites", "StepAlignSprites",
                "StepSetBones", "StepAddBone", "StepRemoveBone", "StepMoveBone", "StepSetStaticLights", "StepSetFaces", "StepSetVertices", "StepSetMeshProperties",
                "StepAddAnimatedSet", "StepEditAnimatedSet", "StepRemoveAnimatedSets", "StepEditAnimatedTextures",
                "BarrierEditObject", "BarrierEditSkeleton", "BarrierEditProperties", "BarrierEditMeshes",
                "UndoRefusedSlot", "RedoRefusedSlot", "UndoRefusedMesh", "RedoRefusedMesh", "UndoRefusedAnimatedTextures", "RedoRefusedAnimatedTextures",
                "AgentBusy", "AgentClosed"
            ];

            foreach (string key in textsOfOtherParts)
                Assert.IsTrue(text.TryGet("~WadToolCommands." + key, out _), key);

            var used = new HashSet<string>(textsOfOtherParts, StringComparer.Ordinal);

            foreach (var (id, _, titleKey, _) in s_commands)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                used.Add(titleKey);

                if (!string.IsNullOrWhiteSpace(descriptor.Description))
                    used.Add(titleKey + "Description");
            }

            var file = Path.Combine(AppContext.BaseDirectory, "Resources", "Localization", "EN", "WadToolCommands.json");
            var keys = JsonNode.Parse(File.ReadAllText(file))?.AsObject().Select(static pair => pair.Key).ToArray() ?? [];
            var categories = host.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Category).ToHashSet(StringComparer.Ordinal);

            foreach (string key in keys.Where(static key => key.StartsWith("Category", StringComparison.Ordinal)))
            {
                Assert.IsTrue(text.TryGet("~WadToolCommands." + key, out string? value), key);
                Assert.IsTrue(categories.Contains(value), key + " is not the category of any command.");
                used.Add(key);
            }

            CollectionAssert.AreEquivalent(used.ToArray(), keys, "The file has a text that no command uses, or a command uses a text that the file lacks.");
        });
    }

    [TestMethod]
    public void TheKeyBindingsAreDeclaredForEveryCommandThatAKeyCanRun()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var contributors = host.Provider.GetServices<IKeyBindingContributor>().ToArray();
            var bindings = contributors.SelectMany(contributor => contributor.CreateKeyBindings(Nickelony.Toolkit.KeyBindings.PrimaryModifierProfile.Windows)).Select(binding => binding.CommandId).ToArray();

            CollectionAssert.AreEquivalent(s_commands.Where(command => command.HasKeyScope).Select(command => command.Id).ToArray(), bindings);
            Assert.IsTrue(contributors.Any(static contributor => contributor is WadTool.Commands.WadToolCommandContributor), "The contributor of the commands and the one of the undo are both there.");
            Assert.IsTrue(contributors.Any(static contributor => contributor is WadTool.Commands.WadToolUndoContributor));
        });
    }

    [TestMethod]
    public void TheCommandsThatNeedAWadOrASelectionAreUnavailableUntilTheyHaveOne_AndTheStateNoticeReachesTheCommand()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.FileSave), "Nothing is open.");
            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.FileSaveAs));
            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.ToolsMeshEditor));
            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.ReferenceUnload));
            Assert.IsNotNull(Reason(host, WadToolCommandIds.LightingToNormals));
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.FileNew));
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.HelpAbout));

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.ToolsMeshEditor));
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.FileSave), "A wad that has no file can be saved.");
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.ObjectDelete), "Delete stays available and does nothing without a selection, as the button did.");
            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.ObjectEditSkeleton));

            host.SelectInTree(WadArea.Destination, [new WadMoveableId(35)]);
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.ObjectDelete));
            Assert.IsNull(Reason(host, WadToolCommandIds.LightingToNormals), "The menu reads this availability; the run itself needs the ids, so the host does not run it without."); 
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.ObjectEditSkeleton));

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.ObjectEditSkeleton), "Only a moveable has a skeleton.");
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.ObjectCopyFromSource), "Copy stays available and tells what is missing.");
        });
    }

    [TestMethod]
    public void TheSaveCommandsFollowTheUnsavedState_AsTheMainWindowDoes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            wad.FileName = @"C:\Wads\file.wad2";
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.FileSave), "A wad with a file and no changes has nothing to save.");
            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.FileSaveAs), "Save As waits for the first change.");

            host.Wads.MarkUnsaved();

            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.FileSave));
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.FileSaveAs));

            host.Wads.MarkSaved();

            Assert.IsFalse(host.Host.CanRun(WadToolCommandIds.FileSave));
            Assert.IsTrue(host.Host.CanRun(WadToolCommandIds.FileSaveAs), "Save As stays available while a destination exists.");
        });
    }

    [TestMethod]
    public void TheInteractiveCommandsAskThroughTheDialogsOfTheProgram()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.HelpAbout).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ToolsOptions).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.FileExit).Outcome);
            CollectionAssert.AreEqual(new[] { "ShowAbout", "ShowOptions", "RequestClose" }, host.Dialogs.Requests.ToArray());
        });
    }

    [TestMethod]
    public void NewWadAsksAboutUnsavedChanges_AndCancelKeepsTheWad()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();

            host.Wads.Destination = wad;
            host.Wads.MarkUnsaved();
            host.Dialogs.SaveAnswer = MessageBoxOutcome.Cancel;

            var result = Run(host, WadToolCommandIds.FileNew);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            CollectionAssert.AreEqual(new[] { "AskToSaveChanges" }, host.Dialogs.Requests.ToArray(), "The user was asked, and cancelled.");
            Assert.AreSame(wad, host.Wads.Destination, "The open wad stays.");
        });
    }

    [TestMethod]
    public void DeleteAsksForAConfirmation_RemovesTheSelectedObjects_AndClearsTheSelectedObject()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.SelectInTree(WadArea.Destination, [new WadMoveableId(37), new WadStaticId(5)]);
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(37) };

            host.Dialogs.DeleteAnswer = false;
            Run(host, WadToolCommandIds.ObjectDelete);

            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(37)), "The user said no.");

            host.Dialogs.DeleteAnswer = true;
            Run(host, WadToolCommandIds.ObjectDelete);

            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(37)));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));
            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)), "Only the selected objects go.");
            Assert.IsNull(host.Workspace.MainSelection, "A deleted object does not stay the selected object.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
            Assert.AreEqual(2, host.Dialogs.Requests.Count(request => request == "ConfirmDeleteObjects"));
            CollectionAssert.AreEqual(new[] { 2, 2 }, host.Dialogs.DeletedCounts, "The question names the number of objects.");
        });
    }

    [TestMethod]
    public void OpeningAWadWithAPathLoadsItAndRecordsItAsRecent_AndClearRecentEmptiesTheList()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "wadtool-open-test-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(folder, "opened.wad2");

            Directory.CreateDirectory(folder);

            try
            {
                Wad2Writer.SaveToFile(WadFixture.Create(), file);

                using var host = new WadToolTestHost();

                var result = Run(host, WadToolCommandIds.FileOpenDestination, new OpenWadArguments(file));
                var summary = result.ReadValue<WadSummary>();

                Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
                Assert.IsTrue(summary?.Loaded);
                Assert.AreEqual(file, host.Wads.Destination.FileName);
                CollectionAssert.AreEqual(new[] { file }, host.Session.RecentFiles.ToArray());
                Assert.AreEqual(0, host.Dialogs.Calls, "No unsaved changes and a path: the user was not asked.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.FileClearRecent).Outcome);
                Assert.AreEqual(0, host.Session.RecentFiles.Count);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    // The reason that a command cannot run now with no arguments, or null when it can; the menus read it for the commands that need ids.
    private static string? Reason(WadToolTestHost host, string id)
        => host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor) ? descriptor.GetUnavailableReason() : "unknown";

    [TestMethod]
    public void TheFilePickersGoThroughTheDialogsOfTheProgram()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "wadtool-pick-test-" + Guid.NewGuid().ToString("N"));
            string source = Path.Combine(folder, "source.wad2");
            string saved = Path.Combine(folder, "saved.wad2");

            Directory.CreateDirectory(folder);

            try
            {
                Wad2Writer.SaveToFile(WadFixture.CreateSource(), source);

                using var host = new WadToolTestHost();

                // Open without a path asks the dialogs for one: a cancel opens nothing, an answer opens the wad.
                Run(host, WadToolCommandIds.FileOpenSource);

                Assert.IsNull(host.Workspace.Source);

                host.Dialogs.OpenPath = source;
                Run(host, WadToolCommandIds.FileOpenSource);

                Assert.AreEqual(source, host.Wads.Source?.FileName);

                // Save as asks for the file: a cancel writes nothing, an answer writes the wad.
                host.Wads.Destination = WadFixture.Create();
                host.Wads.MarkUnsaved();
                Run(host, WadToolCommandIds.FileSaveAs);

                Assert.IsFalse(File.Exists(saved));
                Assert.IsTrue(host.Wads.HasUnsavedChanges);

                host.Dialogs.SavePath = saved;
                Run(host, WadToolCommandIds.FileSaveAs);

                Assert.IsTrue(File.Exists(saved));
                Assert.IsFalse(host.Wads.HasUnsavedChanges);
                CollectionAssert.AreEqual(new[] { "PickWadToOpen", "PickWadToOpen", "PickWadToSave", "PickWadToSave" }, host.Dialogs.Requests.ToArray());
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    internal static CommandRunResult Run(WadToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    internal static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();

    internal static CommandRunResult RunJson(WadToolTestHost host, string id, string json)
        => host.Host.RunAsync(new CommandRunRequest(id, JsonDocument.Parse(json).RootElement)).GetAwaiter().GetResult();
}
