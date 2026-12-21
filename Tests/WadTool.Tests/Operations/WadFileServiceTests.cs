using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using WadTool.Documents;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Operations;

/// <summary>
/// How the file operations put a wad into a role: a destination that replaces another is announced and then marked unsaved, as a change of the destination is, so Save As follows it,
/// and the loader that read it from its file clears the mark after; a source is never marked.
/// </summary>
[TestClass]
public sealed class WadFileServiceTests
{
    [TestMethod]
    public void ADestinationThatReplacesAnotherIsAnnouncedThenMarkedUnsaved_AndTheLoaderClearsTheMark()
    {
        using var scope = new ToolScope();
        var files = scope.Services.GetRequiredService<WadFileService>();
        var heard = new List<string>();

        scope.Messenger.Register<List<string>, WadSessionChangedMessage>(heard, static (log, message) => log.Add("session " + message.Area));
        scope.Messenger.Register<List<string>, UnsavedChangesMarkedMessage>(heard, static (log, message) => log.Add("marked " + message.HasUnsavedChanges));

        var destination = files.Replace(WadArea.Destination, WadFixture.Create()) ?? throw new AssertFailedException("A wad was put into the role.");

        Assert.IsTrue(WadDocumentState.Of(destination).HasUnsavedChanges, "A replaced destination is unsaved until the code that loaded it clears the mark.");

        WadDocumentState.Of(destination).MarkSaved();
        files.Replace(WadArea.Source, WadFixture.CreateSource());

        CollectionAssert.AreEqual(new[] { "session Destination", "marked True", "marked False", "session Source" }, heard, "A source is not marked.");
        Assert.IsFalse(WadDocumentState.Of(destination).HasUnsavedChanges);
    }
}
