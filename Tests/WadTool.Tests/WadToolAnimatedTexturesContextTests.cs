using TestSupport;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The animated texture editor over an open wad: it edits the sets of its own wad, closes (its context is invalidated) once for each change of the content of that wad and when
/// another wad takes its role, and not for the source or for an unsaved mark alone; a disposed context hears nothing. The wad is marked unsaved after the editor only when the sets
/// changed and the wad is still open.
/// </summary>
[TestClass]
public sealed class WadToolAnimatedTexturesContextTests
{
    [TestMethod]
    public void TheEditorClosesForEachChangeOfItsWadAndWhenAnotherWadTakesItsRole_AndNotForTheSourceOrAMark()
    {
        using var scope = new ToolScope();

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.Source = WadFixture.CreateSource();

        WadSession destination = scope.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
        using var context = new WadToolAnimatedTexturesContext(destination, scope.Messenger, []);
        int invalidations = 0;

        context.OnContextInvalidated = () => invalidations++;

        Assert.AreSame(destination.Wad.AnimatedTextureSets, context.AnimatedTextureSets, "The editor edits the sets of its wad in place.");

        scope.Wads.NotifyChanged(WadArea.Source);
        scope.Wads.Source = WadFixture.CreateSource();
        scope.Wads.MarkUnsaved();

        Assert.AreEqual(0, invalidations, "The source and a mark alone leave the editor open.");

        scope.Wads.NotifyChanged(WadArea.Destination);

        Assert.AreEqual(1, invalidations, "A change of the content of the wad.");

        scope.Wads.Destination = WadFixture.Create();

        Assert.AreEqual(2, invalidations, "Another wad took the role.");
    }

    [TestMethod]
    public void ADisposedContextHearsNothing()
    {
        using var scope = new ToolScope();

        scope.Wads.Destination = WadFixture.Create();

        WadSession destination = scope.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
        var context = new WadToolAnimatedTexturesContext(destination, scope.Messenger, []);
        int invalidations = 0;

        context.OnContextInvalidated = () => invalidations++;
        context.Dispose();
        scope.Wads.NotifyChanged(WadArea.Destination);

        Assert.AreEqual(0, invalidations);
    }

    [TestMethod]
    public void AWadThatAnotherReplacedWhileTheEditorRanIsNotMarked_NorIsTheWadThatReplacedIt()
    {
        using var scope = new ToolScope();
        var wad = WadFixture.Create();

        scope.Wads.Destination = wad;

        WadSession destination = scope.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");

        bool marked = AnimatedTextureChanges.Run(destination, () =>
        {
            wad.AnimatedTextureSets[0].Fps += 1.0f;
            scope.Wads.Destination = WadFixture.Create();
            scope.Wads.MarkSaved();
        });

        Assert.IsFalse(marked, "The edited wad is no longer open.");
        Assert.IsFalse(scope.Wads.HasUnsavedChanges, "The new destination was not edited.");
    }
}
