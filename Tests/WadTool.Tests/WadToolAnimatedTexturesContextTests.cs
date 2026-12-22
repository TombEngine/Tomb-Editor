using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services;
using WadTool.Controls;
using WadTool.Operations;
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

    [TestMethod]
    [DataRow(0)]
    [DataRow(19)]
    public void TheEditorOpensForAWadWhoseNumberNamesNoEngine_AndOffersFrames(int number)
    {
        Wad2 wad = Reopened(number);

        Assert.AreEqual((TRVersion.Game)number, wad.GameVersion);

        StaUiThread.Run(() =>
        {
            IServiceProvider? previous = ServiceLocator.Current;
            using var host = new WadToolTestHost();

            try
            {
                ServiceLocator.Configure(host.Provider);
                host.Wads.Destination = wad;

                WadSession destination = host.Workspace.Destination ?? throw new AssertFailedException("The destination was opened.");
                using var context = new WadToolAnimatedTexturesContext(destination, host.Provider.GetRequiredService<IMessenger>(), []);
                var window = new AnimatedTexturesWindowViewModel(context, new WpfAnimatedTextureMapView(wad, new Configuration()));

                CollectionAssert.AreEqual(new[] { AnimatedTextureAnimationType.Frames }, window.AnimationTypes.ToArray());
                window.OnWindowClosed();
            }
            finally
            {
                // Configure takes no null, and a later test must not find the disposed container.
                typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, previous);
            }
        });
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(19)]
    public void ACommandGivesASetOfAWadWhoseNumberNamesNoEngineFramesOnly(int number)
    {
        Wad2 wad = Reopened(number);
        AnimatedTextureSet set = wad.AnimatedTextureSets[0];

        Assert.AreEqual(AnimatedTextureAnimationType.Frames, WadAnimatedTextureEdits.With(set, ChangeTo(AnimatedTextureAnimationType.Frames), wad.GameVersion).AnimationType);
        StringAssert.Contains(Assert.ThrowsException<ArgumentException>(() => WadAnimatedTextureEdits.With(set, ChangeTo(AnimatedTextureAnimationType.Video), wad.GameVersion)).Message, "it plays Frames.");
    }

    // The fixture wad as a file with another number gives it.
    private static Wad2 Reopened(int number)
    {
        Wad2 wad = WadFixture.Create();
        using var saved = new MemoryStream();

        wad.GameVersion = (TRVersion.Game)number;
        Wad2Writer.SaveToStream(wad, saved);
        saved.Position = 0;

        return Wad2Loader.LoadFromStream(saved, "newer.wad2");
    }

    private static AnimatedSetChange ChangeTo(AnimatedTextureAnimationType type)
        => new(null, type, null, null, null, null, null);
}
