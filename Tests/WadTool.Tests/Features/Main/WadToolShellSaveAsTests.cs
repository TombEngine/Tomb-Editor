using CommunityToolkit.Mvvm.Messaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using TestSupport;
using WadTool.Documents;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Main;

/// <summary>
/// The availability of Save As, which becomes available with the first change of the destination and stays while a destination is open: a surface that reads it while the change is
/// announced reads the new answer, whichever recipient of the message runs first.
/// </summary>
[TestClass]
public sealed class WadToolShellSaveAsTests
{
    [TestMethod]
    public void ARecipientOfTheMarkReadsSaveAsAvailable_AndItStaysAfterTheSave()
    {
        using var scope = new ToolScope();

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.Destination.FileName = "loaded.wad2";
        scope.Wads.MarkSaved();

        // The shell starts following now, so the clean wad with a file has not been changed yet.
        var shell = scope.Shell;
        var answers = new List<bool>();

        Assert.IsFalse(shell.CanSaveAs);

        scope.Messenger.Register<List<bool>, UnsavedChangesMarkedMessage>(answers, (log, _) => log.Add(shell.CanSaveAs));

        scope.Wads.MarkUnsaved();
        scope.Wads.MarkSaved();

        CollectionAssert.AreEqual(new[] { true, true }, answers);
        Assert.IsTrue(shell.CanSaveAs);

        scope.Workspace.Close(WadArea.Destination);

        Assert.IsFalse(shell.CanSaveAs, "No destination, no Save As.");
    }
}
