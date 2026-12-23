using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Editors;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Services;

/// <summary>
/// The editor sessions that the launcher of the editors opens: an editor runs in a session of its own on the wad of its target, the session ends when the editor returns or throws,
/// an accepted editor reports the change of its wad once its session ended and a cancelled one reports nothing, and the undo stack of an editor speaks only on the messenger of its
/// session.
/// </summary>
[TestClass]
public sealed class EditorLauncherTests
{
    [TestMethod]
    public void AnAcceptedEditorReportsTheChangeOfItsWadOnce_AfterItsSessionEnded()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        var target = Target(scope);
        EditorSession? editor = null;
        var heard = new List<bool>();
        scope.Messenger.Register<List<bool>, WadChangedMessage>(heard, (list, _) => list.Add(editor!.IsClosed));
        int changes = scope.DestinationChanges;

        bool accepted = EditorLauncher.Edit(target, session =>
        {
            editor = session;
            Assert.AreSame(target, session.Target);
            CollectionAssert.AreEqual(new[] { session }, WadEditorSessions.Of(target.Session).Sessions.ToList());
            Assert.AreEqual(changes, scope.DestinationChanges, "Nothing is reported while the editor is open.");

            return true;
        });

        Assert.IsTrue(accepted);
        CollectionAssert.AreEqual(new[] { true }, heard, "The change is reported once, after the session ended.");
        Assert.AreEqual(changes + 1, scope.DestinationChanges);
        Assert.IsTrue(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(0, WadEditorSessions.Of(target.Session).Sessions.Count);
    }

    [TestMethod]
    public void ACancelledEditorReportsNothing_AndItsSessionEnds()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        scope.Wads.MarkSaved();
        var target = Target(scope);
        int changes = scope.DestinationChanges;
        EditorSession? editor = null;

        bool accepted = EditorLauncher.Edit(target, session =>
        {
            editor = session;

            return false;
        });

        Assert.IsFalse(accepted);
        Assert.IsTrue(editor!.IsClosed);
        Assert.AreEqual(changes, scope.DestinationChanges);
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(0, WadEditorSessions.Of(target.Session).Sessions.Count);
    }

    [TestMethod]
    public void AnEditorThatThrowsStillEndsItsSession_AndReportsNothing()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        var target = Target(scope);
        int changes = scope.DestinationChanges;
        EditorSession? editor = null;

        Assert.ThrowsException<InvalidOperationException>(() => EditorLauncher.Edit(target, session =>
        {
            editor = session;

            throw new InvalidOperationException("The editor failed.");
        }));

        Assert.IsTrue(editor!.IsClosed);
        Assert.AreEqual(changes, scope.DestinationChanges);
        Assert.AreEqual(0, WadEditorSessions.Of(target.Session).Sessions.Count);
    }

    [TestMethod]
    public void TheUndoStackOfAnEditorSpeaksOnlyOnTheMessengerOfItsSession_AndEndsWithIt()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        var first = scope.EditAnimations(new WadMoveableId(35));
        var second = scope.EditAnimations(new WadMoveableId(35));
        var heardByFirst = new List<UndoStackChangedMessage>();
        var heardBySecond = new List<UndoStackChangedMessage>();
        var heardByProgram = new List<UndoStackChangedMessage>();
        first.Messenger.Register<List<UndoStackChangedMessage>, UndoStackChangedMessage>(heardByFirst, static (list, message) => list.Add(message));
        second.Messenger.Register<List<UndoStackChangedMessage>, UndoStackChangedMessage>(heardBySecond, static (list, message) => list.Add(message));
        scope.Messenger.Register<List<UndoStackChangedMessage>, UndoStackChangedMessage>(heardByProgram, static (list, message) => list.Add(message));

        first.UndoManager.PushAnimationChanged(first, first.Animations[1]);

        CollectionAssert.AreEqual(new[] { new UndoStackChangedMessage(true, false) }, heardByFirst);
        Assert.AreEqual(0, heardBySecond.Count, "Another editor keeps its own undo stack.");
        Assert.AreEqual(0, heardByProgram.Count, "The main window hears nothing of the undo of an editor.");
        Assert.IsTrue(first.UndoManager.UndoPossible);
        Assert.IsFalse(second.UndoManager.UndoPossible);

        first.Session.Dispose();

        Assert.IsTrue(first.Session.IsClosed);
        Assert.IsFalse(second.Session.IsClosed);
        CollectionAssert.AreEqual(new[] { second.Session }, WadEditorSessions.Of(scope.Workspace.Destination!).Sessions.ToList());
    }

    private static WadObjectTarget Target(ToolScope scope)
        => new(scope.Workspace.Destination!, new WadMoveableId(35));
}
