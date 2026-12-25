using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using WadTool.Documents;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Operations;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Main;

/// <summary>
/// The files and the copy of the main window over the services that do the work: a destination that is opened, made new or started with is marked as the window shows it, and a
/// copy asks every question before the destination changes and is then one step of its history, or an error that changes nothing when the answers make it impossible.
/// </summary>
[TestClass]
public sealed class WadToolShellFileAndCopyTests
{
    [ClassInitialize]
    public static void LoadTexts(TestContext _)
        => AppLocalization.Instance.LoadLanguage("EN");

    [TestMethod]
    public void AnOpenedDestinationIsMarkedUnsavedByTheReplace_ThenSaved_AndTheMarksComeInThatOrder()
    {
        string path = Path.Combine(Path.GetTempPath(), "WadToolShellFile-" + Guid.NewGuid().ToString("N") + ".wad2");

        try
        {
            WadFiles.Write(WadFixture.Create(), path);

            using var scope = new ToolScope();
            var marks = new List<bool>();

            scope.Messenger.Register<List<bool>, UnsavedChangesMarkedMessage>(marks, static (log, message) => log.Add(message.HasUnsavedChanges));

            scope.Shell.Load(WadArea.Destination, path);

            CollectionAssert.AreEqual(new[] { true, false }, marks, "The replace marks the destination unsaved and the load then marks it saved.");
            Assert.AreEqual(path, scope.Wads.Destination.FileName);
            Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { path }, scope.Settings.RecentFiles.ToArray());
            Assert.AreEqual(0, scope.Messages.Count, string.Join("|", scope.Messages));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AConversionNamesWhatIsLostBeforeItSaves_AndCancelingChangesNothing()
    {
        var dialogs = new TestWadToolDialogs();
        using var scope = new ToolScope(dialogs: dialogs);
        var texture = WadFixture.GradientTexture(8, 8);
        var older = new Wad2 { GameVersion = TRVersion.Game.TR1, UserNotes = "Notes" };

        // The lion and the lioness share the slot of the lion, so only the last one arrives. The panther has no slot.
        foreach (uint id in new uint[] { 12, 13, 14, 60000 })
            older.Moveables.Add(new WadMoveableId(id), WadFixture.BareMoveable(id, texture));

        scope.Wads.Destination = older;
        WadDocumentState.Of(scope.Workspace.Destination!).MarkSaved();
        dialogs.ConversionAnswer = false;

        scope.Shell.ConvertToTombEngine();

        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.ConfirmConversionLosses) }, dialogs.Requests, "No file is asked for.");
        Assert.AreSame(older, scope.Wads.Destination);

        string question = dialogs.Told.Single();

        foreach (uint lost in new uint[] { 12, 14, 60000 })
            StringAssert.Contains(question, new WadMoveableId(lost).ToString(TRVersion.Game.TR1));

        Assert.IsFalse(question.Contains(new WadMoveableId(13).ToString(TRVersion.Game.TR1), StringComparison.Ordinal), question);
        StringAssert.Contains(question, "notes");

        dialogs.ConversionAnswer = true;
        dialogs.Requests.Clear();

        scope.Shell.ConvertToTombEngine();

        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.ConfirmConversionLosses), nameof(IWadFilePrompts.PickWadToSave) }, dialogs.Requests);
    }

    [TestMethod]
    public void AConversionThatLosesNothingAsksNoQuestion()
    {
        var dialogs = new TestWadToolDialogs();
        using var scope = new ToolScope(dialogs: dialogs);
        var older = new Wad2 { GameVersion = TRVersion.Game.TR1 };
        older.Moveables.Add(new WadMoveableId(13), WadFixture.BareMoveable(13, WadFixture.GradientTexture(8, 8)));
        scope.Wads.Destination = older;
        WadDocumentState.Of(scope.Workspace.Destination!).MarkSaved();

        scope.Shell.ConvertToTombEngine();

        CollectionAssert.AreEqual(new[] { nameof(IWadFilePrompts.PickWadToSave) }, dialogs.Requests);
    }

    [TestMethod]
    public void AConversionOfAWadWithUnsavedChangesAsksAboutThem_AndCancelKeepsTheWad()
    {
        var dialogs = new TestWadToolDialogs { SaveAnswer = MessageBoxOutcome.Cancel };
        using var scope = new ToolScope(dialogs: dialogs);
        var older = new Wad2 { GameVersion = TRVersion.Game.TR1 };
        older.Moveables.Add(new WadMoveableId(13), WadFixture.BareMoveable(13, WadFixture.GradientTexture(8, 8)));
        scope.Wads.Destination = older;
        WadDocumentState.Of(scope.Workspace.Destination!).MarkUnsaved();

        scope.Shell.ConvertToTombEngine();

        CollectionAssert.AreEqual(new[] { nameof(IWadFilePrompts.AskToSaveChanges) }, dialogs.Requests, "No file is asked for.");
        Assert.AreSame(older, scope.Wads.Destination);

        dialogs.SaveAnswer = MessageBoxOutcome.No;
        dialogs.Requests.Clear();

        scope.Shell.ConvertToTombEngine();

        CollectionAssert.AreEqual(new[] { nameof(IWadFilePrompts.AskToSaveChanges), nameof(IWadFilePrompts.PickWadToSave) }, dialogs.Requests);
    }

    [TestMethod]
    public void TheWadThatTheProgramStartsWithStaysUnsaved_AndANewWadIsSaved()
    {
        using var scope = new ToolScope();
        var files = scope.Services.GetRequiredService<WadFileService>();

        files.CreateUntitled(TRVersion.Game.TR4);

        Assert.AreEqual(TRVersion.Game.TR4, scope.Wads.Destination.GameVersion);
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges, "The title shows the wad as unsaved, and closing asks about it.");

        files.CreateNew(TRVersion.Game.TR2, discardUnsavedChanges: true);

        Assert.AreEqual(TRVersion.Game.TR2, scope.Wads.Destination.GameVersion);
        Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
    }

    [TestMethod]
    public void TheFirstSaveOfAnUntitledWadReadsItBack_AndASaveAsToAnotherFileListsThatFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), "WadToolShellSave-" + Guid.NewGuid().ToString("N"));
        string first = Path.Combine(folder, "first.wad2");
        string second = Path.Combine(folder, "second.wad2");

        Directory.CreateDirectory(folder);

        try
        {
            var dialogs = new TestWadToolDialogs { SavePath = first };

            using var scope = new ToolScope(dialogs: dialogs);

            scope.Services.GetRequiredService<WadFileService>().CreateUntitled(TRVersion.Game.TR4);

            var untitled = scope.Wads.Destination;

            scope.Shell.Save(saveAs: false);

            Assert.AreNotSame(untitled, scope.Wads.Destination, "A wad without a file is read back from the file it was saved to.");
            Assert.AreEqual(first, scope.Wads.Destination.FileName);
            Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
            CollectionAssert.AreEqual(new[] { first }, scope.Settings.RecentFiles.ToArray());

            var saved = scope.Wads.Destination;

            dialogs.SavePath = second;
            scope.Shell.Save(saveAs: true);

            Assert.AreSame(saved, scope.Wads.Destination, "A wad with a file is not read back.");
            Assert.AreEqual(second, scope.Wads.Destination.FileName);
            Assert.IsTrue(File.Exists(second));
            CollectionAssert.AreEquivalent(new[] { first, second }, scope.Settings.RecentFiles.ToArray());
            Assert.AreEqual(0, scope.Messages.Count, string.Join("|", scope.Messages));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASaveAsksBeforeItReplacesAWadThatSomethingElseWrote(bool saveAs)
    {
        using var folder = new WadFolder();
        string path = folder.WithWad("wad.wad2");
        var dialogs = new TestWadToolDialogs { SavePath = path };
        using var scope = new ToolScope(dialogs: dialogs);

        scope.Shell.Load(WadArea.Destination, path);
        scope.Wads.Destination.UserNotes = "Mine";
        WriteByAnother(path);

        WadDocumentState.Of(scope.Workspace.Destination!).MarkUnsaved();
        scope.Shell.Save(saveAs);

        CollectionAssert.AreEqual(new[] { path }, dialogs.Told);
        Assert.AreEqual("Theirs", Wad2Loader.LoadFromFile(path, withSounds: false).UserNotes, "A no keeps the file.");
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
        Assert.AreEqual(0, scope.Messages.Count, string.Join("|", scope.Messages));

        dialogs.ReplaceChangedFileAnswer = true;
        scope.Shell.Save(saveAs);

        Assert.AreEqual("Mine", Wad2Loader.LoadFromFile(path, withSounds: false).UserNotes);
        Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);

        dialogs.Told.Clear();
        scope.Shell.Save(saveAs);

        Assert.AreEqual(0, dialogs.Told.Count, "The file is the one that was just saved.");
    }

    [TestMethod]
    public void ASaveAsksNothingForAFileThatIsAsItWas_ForAnotherFile_AndForAFileThatIsGone()
    {
        using var folder = new WadFolder();
        string path = folder.WithWad("wad.wad2");
        string other = folder.WithWad("other.wad2");
        var dialogs = new TestWadToolDialogs { SavePath = other };
        using var scope = new ToolScope(dialogs: dialogs);

        scope.Shell.Load(WadArea.Destination, path);
        scope.Shell.Save(saveAs: false);
        scope.Shell.Save(saveAs: false);

        // The first save of a wad without a file reads it back.
        dialogs.SavePath = Path.Combine(folder.Path, "new.wad2");
        scope.Services.GetRequiredService<WadFileService>().CreateNew(TRVersion.Game.TR4, discardUnsavedChanges: true);
        scope.Shell.Save(saveAs: false);
        scope.Shell.Save(saveAs: false);

        scope.Shell.Load(WadArea.Destination, path);
        File.Delete(path);
        scope.Shell.Save(saveAs: false);
        Assert.IsTrue(File.Exists(path));

        // The file dialog asks about another file that exists.
        WriteByAnother(path);
        dialogs.SavePath = other;
        scope.Shell.Save(saveAs: true);

        Assert.AreEqual(other, scope.Wads.Destination.FileName);
        CollectionAssert.DoesNotContain(dialogs.Requests, nameof(IWadFilePrompts.ConfirmReplaceChangedFile));
        Assert.AreEqual(0, scope.Messages.Count, string.Join("|", scope.Messages));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASaveThatFails_IsToldInOneBoxThatStays_AndTheWadStaysOpen(bool isFromSaveQuestion)
    {
        using var folder = new WadFolder();
        string path = folder.WithWad("wad.wad2");
        var dialogs = new TestWadToolDialogs { SaveAnswer = MessageBoxOutcome.Yes };
        using var scope = new ToolScope(dialogs: dialogs);

        scope.Shell.Load(WadArea.Destination, path);
        WadDocumentState.Of(scope.Workspace.Destination!).MarkUnsaved();

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (isFromSaveQuestion)
                Assert.IsFalse(scope.Shell.CanDiscardChanges());
            else
                scope.Shell.Save(saveAs: false);
        }

        string told = dialogs.Told.Single();

        StringAssert.StartsWith(told, path + ": ");
        Assert.IsFalse(told.Contains("   at ", StringComparison.Ordinal), "The stack goes to the log.");
        Assert.AreEqual(1, dialogs.Requests.Count(static request => request == nameof(IWadFilePrompts.ShowSaveError)));
        Assert.AreEqual(0, scope.Messages.Count, "No popup tells it a second time: " + string.Join("|", scope.Messages));
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
    }

    [TestMethod]
    public void ChangeSlotWithNothingSelected_SaysSo_AndAsksNothing()
    {
        var dialogs = new TestWadToolDialogs();

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Wads.Destination = WadFixture.Create();
        scope.Workspace.MainSelection = null;

        scope.Shell.ChangeSlot();

        Assert.AreEqual(0, dialogs.Calls, "No slot is asked for.");
        Assert.AreEqual("Error: You must have an object selected", scope.Messages[^1]);
    }

    [TestMethod]
    public void AYesToSaveChangesWhoseSaveDidNotHappen_KeepsTheWad()
    {
        var dialogs = new TestWadToolDialogs { SaveAnswer = MessageBoxOutcome.Yes, SavePath = null };

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.Destination.FileName = string.Empty;

        Assert.IsFalse(scope.Shell.CanDiscardChanges(), "The canceled file prompt of the save keeps the untitled wad.");
        CollectionAssert.Contains(dialogs.Requests, nameof(IWadFilePrompts.AskToSaveChanges));

        dialogs.SaveAnswer = MessageBoxOutcome.No;

        Assert.IsTrue(scope.Shell.CanDiscardChanges(), "A no lets the wad go.");
    }

    [TestMethod]
    public void ACopyOntoAnOccupiedSlotAsksFirst_ACancelChangesNothing_AndAYesIsOneStepThatUndoTakesBack()
    {
        var dialogs = new TestWadToolDialogs();

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.Source = WadFixture.CreateSource();

        var moveable = new WadMoveableId(WadFixture.SourceMoveableId);
        IWadObjectId[] ids = [moveable];

        // The first copy takes a free slot without a question.
        CollectionAssert.AreEqual(ids, scope.Shell.CopyObjects(ids, otherSlot: false)!.ToArray());
        Assert.AreEqual(0, dialogs.Calls);

        var history = WadHistory.Of(scope.Workspace.Destination!).History;
        string afterFirstCopy = WadTextDump.Dump(scope.Wads.Destination);
        int changes = scope.DestinationChanges;
        int steps = history.UndoDescriptions.Count;

        dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Cancel);

        Assert.IsNull(scope.Shell.CopyObjects(ids, otherSlot: false));
        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.AskReplaceOccupiedSlot) }, dialogs.Requests);
        Assert.AreEqual(afterFirstCopy, WadTextDump.Dump(scope.Wads.Destination));
        Assert.AreEqual(changes, scope.DestinationChanges, "A canceled copy announces no change.");
        Assert.AreEqual(steps, history.UndoDescriptions.Count, "A canceled copy records no step.");

        scope.Wads.Source.Moveables[moveable].Bones[0].Name = "ChangedInTheSource";
        dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);

        CollectionAssert.AreEqual(ids, scope.Shell.CopyObjects(ids, otherSlot: false)!.ToArray());
        Assert.AreEqual("ChangedInTheSource", scope.Wads.Destination.Moveables[moveable].Bones[0].Name);
        Assert.AreEqual(steps + 1, history.UndoDescriptions.Count, "The replace is one step.");
        Assert.AreEqual("Info: Object successfully copied.", scope.Messages[^1]);

        Assert.AreEqual(UndoOutcome.Applied, WadHistory.UndoAsync(history, default).AsTask().GetAwaiter().GetResult().Outcome);
        Assert.AreEqual(afterFirstCopy, WadTextDump.Dump(scope.Wads.Destination));
    }

    [TestMethod]
    public void AnObjectWhoseSlotAnEarlierObjectOfTheCopyTook_AsksForAnotherSlot_SoBothAreCopied()
    {
        var dialogs = new TestWadToolDialogs();

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.Source = WadFixture.CreateSource();

        var occupied = new WadMoveableId(WadFixture.MoveableIds[1]);
        var free = new WadMoveableId(WadFixture.SourceMoveableId);
        var other = new WadMoveableId(WadFixture.SourceMoveableId + 2);

        scope.Wads.Source.Moveables.Add(occupied, WadFixture.BareMoveable(occupied.TypeId, WadFixture.GradientTexture(16, 16)));

        // The first object goes to the free slot of the second; the slot window of the second hides that slot, and gives it once more, as it does when it offers nothing.
        dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.No);
        dialogs.SlotAnswers.Enqueue(free);
        dialogs.SlotAnswers.Enqueue(free);
        dialogs.SlotAnswers.Enqueue(other);

        var steps = WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count;
        var copied = scope.Shell.CopyObjects([occupied, free], otherSlot: false);

        CollectionAssert.AreEqual(new IWadObjectId[] { free, other }, copied!.ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                nameof(IWadObjectPrompts.AskReplaceOccupiedSlot),
                nameof(IWadObjectPrompts.PickSlot),
                nameof(IWadObjectPrompts.PickSlot),
                nameof(IWadObjectPrompts.TellSlotUnavailable),
                nameof(IWadObjectPrompts.PickSlot)
            },
            dialogs.Requests,
            "A slot that the copy took already cannot be replaced, so the second object goes to the slot window without the question, and is told why the window opens again.");
        CollectionAssert.AreEqual(new[] { free.TypeId }, dialogs.HiddenSlots[1].ToArray());
        StringAssert.Contains(dialogs.Told[0], "is taken by another object of this copy");
        Assert.AreEqual("Body", scope.Wads.Destination.Moveables[occupied].Bones[0].Name, "The occupied slot keeps its object.");
        Assert.AreEqual("Only", scope.Wads.Destination.Moveables[free].Bones[0].Name);
        Assert.AreEqual("Body", scope.Wads.Destination.Moveables[other].Bones[0].Name);
        Assert.AreEqual(steps + 1, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count, "The copy is one step.");
        Assert.AreEqual("Info: Objects successfully copied.", scope.Messages[^1]);
    }

    [TestMethod]
    public void ASlotAnswerThatTheObjectCannotTake_IsReportedAsAnError_AndTheWadIsUnchanged()
    {
        var dialogs = new TestWadToolDialogs();

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Wads.Destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        scope.Wads.Source = WadFixture.CreateSource();

        var moveable = new WadMoveableId(WadFixture.SourceMoveableId);
        var compatible = TrCatalog.GetMoveableTombEngineSlots(scope.Wads.Source.GameVersion, moveable.TypeId);

        Assert.AreNotEqual(0, compatible.Count, "The moveable of the source has a slot in the newer engine.");

        // A slot typed into the slot window, which the window gives back even when it is not one that the object can take.
        var incompatible = new WadMoveableId(Enumerable.Range(0, 1000).Select(static slot => (uint)slot).First(slot => !compatible.Contains(slot)));

        dialogs.SlotAnswers.Enqueue(incompatible);

        string before = WadTextDump.Dump(scope.Wads.Destination);
        int steps = WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count;
        int changes = scope.DestinationChanges;

        Assert.IsNull(scope.Shell.CopyObjects([moveable], otherSlot: true));
        Assert.AreEqual(1, scope.Messages.Count, string.Join("|", scope.Messages));
        StringAssert.StartsWith(scope.Messages[0], "Error: Nothing was copied. The slot " + incompatible.ToString(TRVersion.Game.TombEngine) + " is not compatible");
        Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination));
        Assert.AreEqual(steps, WadHistory.Of(scope.Workspace.Destination!).History.UndoDescriptions.Count, "A copy that was not possible records no step.");
        Assert.AreEqual(changes, scope.DestinationChanges, "A copy that was not possible announces no change.");
    }

    [TestMethod]
    public void AnObjectWhoseCompatibleSlotsAnEarlierObjectOfTheCopyTookAll_IsToldAbout_AndLeftOut()
    {
        var dialogs = new TestWadToolDialogs();
        var source = new Wad2 { GameVersion = TRVersion.Game.TR1 };
        var destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        // Two moveables of the older game that have the same single slot in the newer engine.
        var first = new WadMoveableId(12);
        var second = new WadMoveableId(13);
        var slots = TrCatalog.GetMoveableTombEngineSlots(source.GameVersion, first.TypeId);

        Assert.AreEqual(1, slots.Count);
        CollectionAssert.AreEqual(slots.ToArray(), TrCatalog.GetMoveableTombEngineSlots(source.GameVersion, second.TypeId).ToArray());

        source.Moveables.Add(first, WadFixture.BareMoveable(first.TypeId, WadFixture.GradientTexture(16, 16)));
        source.Moveables.Add(second, WadFixture.BareMoveable(second.TypeId, WadFixture.GradientTexture(16, 16)));

        var requests = CopyQuestions.AskSlots(source, destination, [first, second], alwaysChooseId: false, dialogs);

        Assert.IsNotNull(requests);
        Assert.AreEqual(1, requests.Count, "The second object is left out.");
        Assert.AreEqual(first, requests[0].From);
        Assert.AreEqual(new WadMoveableId(slots[0]), requests[0].To);
        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.TellSlotUnavailable) }, dialogs.Requests, "No empty slot window opens.");
        StringAssert.Contains(dialogs.Told[0], second.ToString(source.GameVersion));
    }

    [TestMethod]
    public void AnObjectWithoutACounterpart_AsksForItsSlot_AndNamesTheObject()
    {
        var dialogs = new TestWadToolDialogs();
        var destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        Wad2 source = SourceWithAnObjectWithoutACounterpart(out WadMoveableId wolf, out WadMoveableId magnums);

        var chosen = new WadMoveableId(1200);

        dialogs.SlotAnswers.Enqueue(chosen);

        var requests = CopyQuestions.AskSlots(source, destination, [wolf, magnums], alwaysChooseId: false, dialogs);

        Assert.IsNotNull(requests);
        Assert.AreEqual(new CopyRequest(magnums, chosen), requests[1]);
        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.TellSlotUnavailable), nameof(IWadObjectPrompts.PickSlot) }, dialogs.Requests, "Only the second object is asked for.");
        StringAssert.StartsWith(dialogs.Told[0], magnums.ToString(source.GameVersion) + " has no counterpart");

        // Without an answer nothing is copied, and an object that goes to a slot of the user anyway is not explained.
        Assert.IsNull(CopyQuestions.AskSlots(source, destination, [wolf, magnums], alwaysChooseId: false, dialogs));

        dialogs.Requests.Clear();
        dialogs.SlotAnswers.Enqueue(chosen);

        Assert.IsNotNull(CopyQuestions.AskSlots(source, destination, [magnums], alwaysChooseId: true, dialogs));
        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.PickSlot) }, dialogs.Requests);
    }

    [TestMethod]
    public void AnObjectWithoutACounterpart_IsRefusedWithoutASlot_AndCopiedIntoTheSlotOfTheCaller()
    {
        var destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        Wad2 source = SourceWithAnObjectWithoutACounterpart(out WadMoveableId wolf, out WadMoveableId magnums);

        CopyPlan Plan(Wad2 to, WadMoveableId? slot)
            => WadObjectCopy.Plan(source, to, [new CopyRequest(wolf, null), new CopyRequest(magnums, slot)], replace: false, useReferenceLara: false, string.Empty);

        var refused = Assert.ThrowsException<ArgumentException>(() => Plan(destination, null));

        StringAssert.StartsWith(refused.Message, magnums.ToString(source.GameVersion) + " has no counterpart");
        Assert.AreEqual(new WadMoveableId(1200), Plan(destination, new WadMoveableId(1200)).Items[1].To);
        Assert.AreEqual(magnums, Plan(new Wad2 { GameVersion = TRVersion.Game.TR1 }, null).Items[1].To, "Between wads of the older games the object keeps its slot.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR3)]
    public void AMoveableOfTombEngine_GoesToTheSlotThatTheOlderGameHasForIt(TRVersion.Game game)
    {
        var dialogs = new TestWadToolDialogs();
        var source = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var destination = new Wad2 { GameVersion = game };
        string[] names = ["LARA", "FLARE_ANIM", "SMALLMEDI_ITEM", "FLAME_EMITTER"];
        IWadObjectId[] ids = [.. names.Select(FindSlotOfTombEngine)];

        foreach (WadMoveableId id in ids)
            source.Add(id, WadFixture.BareMoveable(id.TypeId, WadFixture.GradientTexture(16, 16)));

        var requests = CopyQuestions.AskSlots(source, destination, ids, alwaysChooseId: false, dialogs);

        Assert.IsNotNull(requests);
        Assert.AreEqual(0, dialogs.Requests.Count, string.Join(" | ", dialogs.Told));

        CopyPlan plan = WadObjectCopy.Plan(source, destination, [.. ids.Select(static id => new CopyRequest(id, null))], replace: false, useReferenceLara: false, string.Empty);

        CollectionAssert.AreEqual(requests.Select(static request => request.To).ToArray(), plan.Items.Select(static item => item.To).ToArray(), "The command chooses the slots of the window.");
        Assert.IsNull(plan.ReferenceWad, "The reference wad belongs to the way to TombEngine.");

        foreach (var (id, item) in ids.Zip(plan.Items))
            CollectionAssert.Contains(TrCatalog.GetMoveableTombEngineSlots(game, ((WadMoveableId)item.To).TypeId).ToArray(), ((WadMoveableId)id).TypeId);
    }

    [TestMethod]
    public void AMoveableThatOnlyTombEngineHas_AsksForItsSlotInTheOlderGame()
    {
        var dialogs = new TestWadToolDialogs();
        var source = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var destination = new Wad2 { GameVersion = TRVersion.Game.TR4 };
        var id = FindSlotOfTombEngine("SNOWMOBILE");
        var chosen = new WadMoveableId(35);

        source.Add(id, WadFixture.BareMoveable(id.TypeId, WadFixture.GradientTexture(16, 16)));
        dialogs.SlotAnswers.Enqueue(chosen);

        var requests = CopyQuestions.AskSlots(source, destination, [id], alwaysChooseId: false, dialogs);

        Assert.AreEqual(new CopyRequest(id, chosen), requests?.Single());
        Assert.AreEqual(id.ToString(source.GameVersion) + " has no counterpart in TR4. Choose the slot that it goes to, or cancel to copy nothing.", dialogs.Told.Single());
        Assert.AreEqual(chosen, WadObjectCopy.Plan(source, destination, requests!, replace: false, useReferenceLara: false, string.Empty).Items[0].To);
    }

    [TestMethod]
    public void AMoveableOfTombEngine_CanStillGoToAnySlotOfTheOlderGame()
    {
        var dialogs = new TestWadToolDialogs();
        var source = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var destination = new Wad2 { GameVersion = TRVersion.Game.TR4 };
        var id = FindSlotOfTombEngine("FLAME_EMITTER");
        var chosen = new WadMoveableId(35);

        source.Add(id, WadFixture.BareMoveable(id.TypeId, WadFixture.GradientTexture(16, 16)));
        dialogs.SlotAnswers.Enqueue(chosen);

        var requests = CopyQuestions.AskSlots(source, destination, [id], alwaysChooseId: true, dialogs);

        Assert.AreEqual(chosen, WadObjectCopy.Plan(source, destination, requests!, replace: false, useReferenceLara: false, string.Empty).Items.Single().To);
    }

    [TestMethod]
    public void ACopyOutOfTombEngine_KeepsTheSoundsAndTheFeet_AndLeavesTheSourceAsItIs()
    {
        var source = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var destination = new Wad2 { GameVersion = TRVersion.Game.TR3 };

        source.Add(WadMoveableId.Lara, WithCommands(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 875 }, new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter2 = 33 }));
        CopyLara(source, destination, useReferenceLara: false);

        Assert.AreEqual("PlaySound 38 0, FlipEffect 32 " + (int)WadFootstepFlipeffectCondition.RightFoot, DescribeCommands(destination));
        Assert.AreEqual("PlaySound 875 0, FlipEffect 33 0", DescribeCommands(source));
    }

    [TestMethod]
    public void LaraOfAnOlderGame_GetsTheSoundsAndTheFeetOfTombEngine_AndKeepsHerMeshes()
    {
        var source = new Wad2 { GameVersion = TRVersion.Game.TR3 };
        var destination = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var condition = (short)WadFootstepFlipeffectCondition.RightFoot;

        source.Add(WadMoveableId.Lara, WithCommands(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 38 }, new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter2 = 32, Parameter3 = condition }));
        CopyLara(source, destination, useReferenceLara: false);

        Assert.AreEqual("PlaySound 875 0, FlipEffect 33 0", DescribeCommands(destination));
        Assert.AreEqual("PlaySound 38 0, FlipEffect 32 " + condition, DescribeCommands(source));
        CollectionAssert.AreEqual(CornersOf(source), CornersOf(destination));

        static Vector3[] CornersOf(Wad2 wad)
            => [.. wad.Moveables[WadMoveableId.Lara].Meshes.SelectMany(static mesh => mesh.VertexPositions)];
    }

    private static void CopyLara(Wad2 source, Wad2 destination, bool useReferenceLara)
    {
        CopyPlan plan = WadObjectCopy.Plan(source, destination, [new CopyRequest(WadMoveableId.Lara, null)], replace: false, useReferenceLara, string.Empty);
        WadObjectCopy.Copy(source, destination, plan, useReferenceLara);
    }

    private static WadMoveable WithCommands(params WadAnimCommand[] commands)
    {
        WadMoveable moveable = WadFixture.BareMoveable(WadMoveableId.Lara.TypeId, WadFixture.GradientTexture(16, 16));
        WadAnimation animation = WadFixture.Animation("Walk", 1, 0, 2, moveable.Bones.Count, 0, 0);

        animation.AnimCommands.Clear();
        animation.AnimCommands.AddRange(commands);
        moveable.Animations.Clear();
        moveable.Animations.Add(animation);

        return moveable;
    }

    private static string DescribeCommands(Wad2 wad)
        => string.Join(", ", wad.Moveables[WadMoveableId.Lara].Animations[0].AnimCommands.Select(static command => $"{command.Type} {command.Parameter2} {command.Parameter3}"));

    private static WadMoveableId FindSlotOfTombEngine(string name)
        => new(TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, name, out _) ?? throw new ArgumentException("TombEngine has no " + name + "."));

    // A wolf, which the newer engine has too, and the animations of the magnums, which it does not have.
    private static Wad2 SourceWithAnObjectWithoutACounterpart(out WadMoveableId wolf, out WadMoveableId magnums)
    {
        var source = new Wad2 { GameVersion = TRVersion.Game.TR1 };

        wolf = new WadMoveableId(7);
        magnums = new WadMoveableId(3);

        foreach (var id in new[] { wolf, magnums })
            source.Moveables.Add(id, WadFixture.BareMoveable(id.TypeId, WadFixture.GradientTexture(16, 16)));

        Assert.AreEqual(1, TrCatalog.GetMoveableTombEngineSlots(source.GameVersion, wolf.TypeId).Count);
        Assert.AreEqual(0, TrCatalog.GetMoveableTombEngineSlots(source.GameVersion, magnums.TypeId).Count);

        return source;
    }

    private static void WriteByAnother(string path)
    {
        var wad = Wad2Loader.LoadFromFile(path, withSounds: false);

        wad.UserNotes = "Theirs";
        Wad2Writer.SaveToFile(wad, path);

        // Two writes within one tick of the clock of the file system are still two writes.
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddSeconds(2.0));
    }

    private sealed class WadFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("WadToolShellFiles").FullName;

        public string WithWad(string name)
        {
            string path = System.IO.Path.Combine(Path, name);

            WadFiles.Write(WadFixture.Create(), path);

            return path;
        }

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }
}
