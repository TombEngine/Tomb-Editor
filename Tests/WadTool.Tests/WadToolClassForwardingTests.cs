using CommunityToolkit.Mvvm.Messaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using TestSupport;
using WadTool.Documents;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The members of the tool object that forward to the workspace and the document state of each wad, for the interactive operations and the editors that still use it: a destination
/// that the tool object replaces is announced and then marked unsaved, as a change of the destination was, and the editors that follow the hub hear one change of the destination for
/// each change of its content or of the wad in the role, and none for the source.
/// </summary>
[TestClass]
public sealed class WadToolClassForwardingTests
{
    [TestMethod]
    public void ADestinationThatTheToolObjectReplacesIsAnnouncedThenMarkedUnsaved_AndTheLoaderClearsTheMark()
    {
        using var scope = new ToolScope();
        var heard = new List<string>();

        scope.Messenger.Register<List<string>, WadSessionChangedMessage>(heard, static (log, message) => log.Add("session " + message.Area));
        scope.Messenger.Register<List<string>, UnsavedChangesMarkedMessage>(heard, static (log, message) => log.Add("marked " + message.HasUnsavedChanges));

        scope.Destination = WadFixture.Create();

        Assert.IsTrue(scope.Tool.HasUnsavedChanges, "A replaced destination is unsaved until the code that loaded it clears the mark.");

        scope.Tool.ToggleUnsavedChanges(false);
        scope.Source = WadFixture.CreateSource();

        CollectionAssert.AreEqual(new[] { "session Destination", "marked True", "marked False", "session Source" }, heard, "A source is not marked.");
        Assert.IsFalse(scope.Tool.HasUnsavedChanges);
    }

    [TestMethod]
    public void TheEditorsHearOneChangeOfTheDestinationForEachChangeOfItsWadOrOfTheWadInItsRole_AndNoneForTheSource()
    {
        using var scope = new ToolScope();
        int destinationEvents = 0;

        scope.Tool.EditorEventRaised += editorEvent =>
        {
            if (editorEvent is WadToolClass.DestinationWadChangedEvent)
                destinationEvents++;
        };

        scope.Destination = WadFixture.Create();
        scope.Source = WadFixture.CreateSource();
        scope.Tool.WadChanged(WadArea.Source);

        Assert.AreEqual(1, destinationEvents, "The replace of the destination.");

        scope.Tool.WadChanged(WadArea.Destination);
        scope.Tool.ToggleUnsavedChanges();

        Assert.AreEqual(2, destinationEvents, "A change of the content; a mark alone is no change.");
        Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Source!).HasUnsavedChanges, "A change of the source marks the source, which nothing saves.");
    }
}
