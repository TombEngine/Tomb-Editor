using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Operations;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Main;

/// <summary>
/// The files and the copy of the main window over the services that do the work: a destination that is opened, made new or started with is marked as the window shows it, and a
/// copy asks every question before the destination changes and is then one step of its history.
/// </summary>
[TestClass]
public sealed class WadToolShellFileAndCopyTests
{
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

            CollectionAssert.AreEqual(new[] { true, false }, marks, "The replace marks the destination unsaved and the load marks it saved, as before the file service took them over.");
            Assert.AreEqual(path, scope.Destination.FileName);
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
    public void TheWadThatTheProgramStartsWithStaysUnsaved_AndANewWadIsSaved()
    {
        using var scope = new ToolScope();
        var files = scope.Services.GetRequiredService<WadFileService>();

        files.CreateUntitled(TRVersion.Game.TR4);

        Assert.AreEqual(TRVersion.Game.TR4, scope.Destination.GameVersion);
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges, "The title shows the wad as unsaved, and closing asks about it.");

        files.CreateNew(TRVersion.Game.TR2, discardUnsavedChanges: true);

        Assert.AreEqual(TRVersion.Game.TR2, scope.Destination.GameVersion);
        Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
    }

    [TestMethod]
    public void ACopyOntoAnOccupiedSlotAsksFirst_ACancelChangesNothing_AndAYesIsOneStepThatUndoTakesBack()
    {
        var dialogs = new TestWadToolDialogs();

        using var scope = new ToolScope(dialogs: dialogs);

        scope.Destination = WadFixture.Create();
        scope.Source = WadFixture.CreateSource();

        var moveable = new WadMoveableId(WadFixture.SourceMoveableId);
        IWadObjectId[] ids = [moveable];

        // The first copy takes a free slot without a question.
        CollectionAssert.AreEqual(ids, scope.Shell.CopyObjects(ids, otherSlot: false)!.ToArray());
        Assert.AreEqual(0, dialogs.Calls);

        var history = WadHistory.Of(scope.Workspace.Destination!).History;
        string afterFirstCopy = WadTextDump.Dump(scope.Destination);
        int changes = scope.DestinationChanges;
        int steps = history.UndoDescriptions.Count;

        dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Cancel);

        Assert.IsNull(scope.Shell.CopyObjects(ids, otherSlot: false));
        CollectionAssert.AreEqual(new[] { nameof(IWadObjectPrompts.AskReplaceOccupiedSlot) }, dialogs.Requests);
        Assert.AreEqual(afterFirstCopy, WadTextDump.Dump(scope.Destination));
        Assert.AreEqual(changes, scope.DestinationChanges, "A canceled copy announces no change.");
        Assert.AreEqual(steps, history.UndoDescriptions.Count, "A canceled copy records no step.");

        scope.Source.Moveables[moveable].Bones[0].Name = "ChangedInTheSource";
        dialogs.ReplaceAnswers.Enqueue(MessageBoxOutcome.Yes);

        CollectionAssert.AreEqual(ids, scope.Shell.CopyObjects(ids, otherSlot: false)!.ToArray());
        Assert.AreEqual("ChangedInTheSource", scope.Destination.Moveables[moveable].Bones[0].Name);
        Assert.AreEqual(steps + 1, history.UndoDescriptions.Count, "The replace is one step.");
        Assert.AreEqual("Info: Object successfully copied.", scope.Messages[^1]);

        Assert.AreEqual(UndoOutcome.Applied, WadHistory.UndoAsync(history, default).AsTask().GetAwaiter().GetResult().Outcome);
        Assert.AreEqual(afterFirstCopy, WadTextDump.Dump(scope.Destination));
    }
}
