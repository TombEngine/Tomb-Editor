using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Selection;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Documents;

/// <summary>
/// The document state of an open wad: it lives with the session of the wad, a change marks the wad unsaved and is announced with the mark, and every mark is announced, so the history
/// of the wad hears a change that no step holds and the views hear a save under another file name.
/// </summary>
[TestClass]
public sealed class WadDocumentStateTests
{
    [TestMethod]
    public void AChangeMarksTheWadUnsaved_AndIsAnnouncedBeforeTheMark_WithTheStateCommittedForBoth()
    {
        using ServiceProvider services = CoreServices.Create();
        WadSession session = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        var state = WadDocumentState.Of(session);
        var heard = new List<string>();
        var messenger = services.GetRequiredService<IMessenger>();

        messenger.Register<List<string>, WadChangedMessage>(heard, (log, message) => log.Add("changed " + state.HasUnsavedChanges + " " + (message.Session == session)));
        messenger.Register<List<string>, UnsavedChangesMarkedMessage>(heard, (log, message) => log.Add("marked " + message.HasUnsavedChanges + " " + state.HasUnsavedChanges));

        state.NotifyChanged();

        Assert.IsTrue(state.HasUnsavedChanges);
        CollectionAssert.AreEqual(new[] { "changed True True", "marked True True" }, heard);
    }

    [TestMethod]
    public void EveryMarkIsAnnounced_AlsoWhenTheMarkHadThatValue()
    {
        using ServiceProvider services = CoreServices.Create();
        WadSession session = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        var state = WadDocumentState.Of(session);
        List<UnsavedChangesMarkedMessage> marks = CoreServices.Record<UnsavedChangesMarkedMessage>(services);

        state.MarkUnsaved();
        state.MarkUnsaved();
        state.MarkSaved();
        state.MarkSaved();

        Assert.IsFalse(state.HasUnsavedChanges);
        CollectionAssert.AreEqual(
            new[] { new UnsavedChangesMarkedMessage(session, true), new UnsavedChangesMarkedMessage(session, true), new UnsavedChangesMarkedMessage(session, false), new UnsavedChangesMarkedMessage(session, false) },
            marks,
            "A second mark records a second change that no undo step holds; a second save can give the wad another file name.");
    }

    [TestMethod]
    public void AWadThatReplacesAnUnsavedOneStartsWithoutUnsavedChanges_AndTheOtherRoleKeepsItsState()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession source = workspace.Open(WadArea.Source, new Wad2());

        WadDocumentState.Of(workspace.Open(WadArea.Destination, new Wad2())).NotifyChanged();
        WadDocumentState.Of(source).MarkUnsaved();

        WadSession replacement = workspace.Open(WadArea.Destination, new Wad2());

        Assert.IsFalse(WadDocumentState.Of(replacement).HasUnsavedChanges);
        Assert.IsTrue(WadDocumentState.Of(source).HasUnsavedChanges);
    }

    [TestMethod]
    public void TheFileNameIsTheOneOfTheWad_AndNoneForAWadWithoutAFile()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession untitled = workspace.Open(WadArea.Destination, new Wad2 { FileName = string.Empty });
        WadSession loaded = workspace.Open(WadArea.Source, new Wad2 { FileName = "loaded.wad2" });

        Assert.IsNull(WadDocumentState.Of(untitled).FileName);
        Assert.AreEqual("loaded.wad2", WadDocumentState.Of(loaded).FileName);

        loaded.Wad.FileName = "saved.wad2";

        Assert.AreEqual("saved.wad2", WadDocumentState.Of(loaded).FileName, "A save under another name is read from the wad.");
    }

    [TestMethod]
    public void AWadNeedsASave_WhenItHasUnsavedChangesOrNoFile()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var untitled = WadDocumentState.Of(workspace.Open(WadArea.Destination, new Wad2 { FileName = string.Empty }));
        var loaded = WadDocumentState.Of(workspace.Open(WadArea.Source, new Wad2 { FileName = "loaded.wad2" }));

        Assert.IsTrue(untitled.NeedsSave, "A wad without a file needs a save even without changes.");
        Assert.IsFalse(loaded.NeedsSave);

        loaded.MarkUnsaved();
        Assert.IsTrue(loaded.NeedsSave);

        loaded.MarkSaved();
        Assert.IsFalse(loaded.NeedsSave);
    }

    [TestMethod]
    public void TheStateOfAWadExistsOnlyInTheSessionOfAWad()
    {
        using ServiceProvider services = CoreServices.Create();
        using IServiceScope plain = services.CreateScope();

        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredService<WadDocumentState>());
        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredService<WadTreeSelection>());
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<WadDocumentState>(), "The root of the container holds no wad.");
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<WadTreeSelection>(), "The root of the container holds no wad.");
    }

    [TestMethod]
    public void TheStateOfAnEndedSessionCannotBeReached()
    {
        using ServiceProvider services = CoreServices.Create();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession old = workspace.Open(WadArea.Destination, new Wad2());

        workspace.Open(WadArea.Destination, new Wad2());

        Assert.ThrowsException<ObjectDisposedException>(() => WadDocumentState.Of(old));
    }
}
