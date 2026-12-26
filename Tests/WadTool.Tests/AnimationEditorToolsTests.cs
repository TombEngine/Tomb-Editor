using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Dialogs.Wpf;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests;

/// <summary>
/// The tool windows of the animation editor (anim commands, state changes) belong to its editor session (<see cref="EditorToolWindows"/>): closing the editor closes the ones
/// that it showed, and ending its session closes them too, while the tool windows of another editor stay open.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AnimationEditorToolsTests
{
    [TestMethod]
    public void ClosingTheEditorClosesItsOpenToolWindows()
    {
        StaUiThread.Run(() =>
        {
            var views = new List<ToolView>();
            using var host = CreateHost(views);
            EditorSession session = host.OpenEditor(new WadMoveableId(35));
            var editor = CreateEditor(host, session);
            var toolWindows = EditorToolWindows.Of(session);
            var animCommands = Uninitialized<AnimCommandsEditorWindowViewModel>();
            var stateChanges = Uninitialized<StateChangesEditorWindowViewModel>();

            try
            {
                toolWindows.Show(animCommands, owner: null);
                toolWindows.Show(stateChanges, owner: null);

                Assert.AreSame(animCommands, toolWindows.Find<AnimCommandsEditorWindowViewModel>());
                Assert.AreSame(stateChanges, toolWindows.Find<StateChangesEditorWindowViewModel>());
                Assert.AreEqual(2, views.Count);

                // The editor of the test was never shown, so it has no timer, and its result is not accepted, so it saves nothing.
                editor.OnClosed();

                Assert.AreEqual(1, views[0].ClosedCount);
                Assert.AreEqual(1, views[1].ClosedCount);
                Assert.IsFalse(session.IsClosed, "The launcher ends the session once the window returned, not the editor.");
            }
            finally
            {
                session.Dispose();
            }
        });
    }

    [TestMethod]
    public void ClosingTheEditorWithNoToolWindowsOpenChangesNothing()
    {
        StaUiThread.Run(() =>
        {
            var views = new List<ToolView>();
            using var host = CreateHost(views);
            EditorSession session = host.OpenEditor(new WadMoveableId(35));
            var editor = CreateEditor(host, session);

            try
            {
                editor.OnClosed();

                Assert.AreEqual(0, views.Count, "No tool window was shown.");
                Assert.IsNull(EditorToolWindows.Of(session).Find<AnimCommandsEditorWindowViewModel>());
                Assert.IsNull(EditorToolWindows.Of(session).Find<StateChangesEditorWindowViewModel>());
                Assert.IsFalse(session.IsClosed);
            }
            finally
            {
                session.Dispose();
            }
        });
    }

    [TestMethod]
    public void EndingAnEditorSessionClosesItsToolWindows_AndLeavesThoseOfAnotherEditorOpen()
    {
        StaUiThread.Run(() =>
        {
            var views = new List<ToolView>();
            using var host = CreateHost(views);
            EditorSession first = host.OpenEditor(new WadMoveableId(35));
            EditorSession second = host.OpenEditor(new WadMoveableId(37));
            var secondAnimCommands = Uninitialized<AnimCommandsEditorWindowViewModel>();
            var secondStateChanges = Uninitialized<StateChangesEditorWindowViewModel>();

            // Each editor owns its tool windows, as the program shows them. Without an owner the dialog service takes an open window, so the windows of the second editor would belong to one of
            // the first and close with it.
            Window firstOwner = ShowOwner();
            Window secondOwner = ShowOwner();

            try
            {
                Assert.AreNotSame(EditorToolWindows.Of(first), EditorToolWindows.Of(second), "Each editor session has tool windows of its own.");

                EditorToolWindows.Of(first).Show(Uninitialized<AnimCommandsEditorWindowViewModel>(), firstOwner);
                EditorToolWindows.Of(first).Show(Uninitialized<StateChangesEditorWindowViewModel>(), firstOwner);
                EditorToolWindows.Of(second).Show(secondAnimCommands, secondOwner);
                EditorToolWindows.Of(second).Show(secondStateChanges, secondOwner);

                Assert.AreEqual(4, views.Count);

                first.Dispose();

                Assert.AreEqual(1, views[0].ClosedCount, "The anim commands window of the ended editor closed.");
                Assert.AreEqual(1, views[1].ClosedCount, "The state changes window of the ended editor closed.");
                Assert.AreEqual(0, views[2].ClosedCount, "The windows of another editor stay open.");
                Assert.AreEqual(0, views[3].ClosedCount, "The windows of another editor stay open.");
                Assert.AreSame(secondAnimCommands, EditorToolWindows.Of(second).Find<AnimCommandsEditorWindowViewModel>());
                Assert.AreSame(secondStateChanges, EditorToolWindows.Of(second).Find<StateChangesEditorWindowViewModel>());

                second.Dispose();

                Assert.AreEqual(1, views[2].ClosedCount);
                Assert.AreEqual(1, views[3].ClosedCount);
            }
            finally
            {
                first.Dispose();
                second.Dispose();
                firstOwner.Close();
                secondOwner.Close();
            }
        });
    }

    // The window of an editor, off the screen: a window owns another only once it was shown.
    private static Window ShowOwner()
    {
        var owner = new Window { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };

        owner.Show();

        return owner;
    }

    // The composition of the program with a destination wad, over a dialog host whose tool windows are test views, each recorded as it is made.
    private static WadToolTestHost CreateHost(List<ToolView> views)
    {
        var host = new WadToolTestHost(registerDialogs: catalog =>
        {
            _ = catalog.Locator.Register<AnimCommandsEditorWindowViewModel>(() => Record(views), framed: false);
            _ = catalog.Locator.Register<StateChangesEditorWindowViewModel>(() => Record(views), framed: false);
        });

        host.Wads.Destination = WadFixture.Create();

        return host;
    }

    private static ToolView Record(List<ToolView> views)
    {
        var view = new ToolView();

        views.Add(view);

        return view;
    }

    // The animation editor of the moveable that the session targets, made as the launcher makes it; its window is never shown.
    private static AnimationEditorWindowViewModel CreateEditor(WadToolTestHost host, EditorSession session)
        => new(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Provider.GetRequiredService<IMessenger>());

    // The view models of the tool windows resolve an animation editor in their constructors, which these tests do not need: the windows are test views.
    private static T Uninitialized<T>()
        where T : class
        => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private sealed class ToolView : DialogView
    {
        public ToolView()
        {
            Width = 120.0;
            Closed += (_, _) => ClosedCount++;
        }

        public int ClosedCount { get; private set; }
    }
}
