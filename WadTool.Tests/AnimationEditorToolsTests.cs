using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Dialogs.Wpf;
using System;
using System.Runtime.CompilerServices;
using System.Windows;
using TestSupport;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.StateChangesEditor;

namespace WadTool.Tests;

[TestClass]
[DoNotParallelize]
public class AnimationEditorToolsTests
{
    [TestMethod]
    public void ClosingTheEditorClosesItsOpenToolWindows()
    {
        StaUiThread.Run(() =>
        {
            var animCommandsView = new ToolView();
            var stateChangesView = new ToolView();
            var animCommands = Uninitialized<AnimCommandsEditorWindowViewModel>();
            var stateChanges = Uninitialized<StateChangesEditorWindowViewModel>();
            var host = CreateHost(animCommandsView, stateChangesView);
            var previousProvider = ServiceLocator.Current;

            ServiceLocator.Configure(new ServiceCollection().AddSingleton(host).BuildServiceProvider());

            try
            {
                host.ShowTool(animCommands);
                host.ShowTool(stateChanges);

                Assert.AreSame(animCommands, host.FindTool<AnimCommandsEditorWindowViewModel>());
                Assert.AreSame(stateChanges, host.FindTool<StateChangesEditorWindowViewModel>());

                // The editor of the test was never opened, so it has no timer, and its result is not accepted, so it saves nothing.
                Uninitialized<AnimationEditorWindowViewModel>().OnClosed();

                Assert.AreEqual(1, animCommandsView.ClosedCount);
                Assert.AreEqual(1, stateChangesView.ClosedCount);
            }
            finally
            {
                ServiceLocator.Configure(previousProvider ?? new ServiceCollection().BuildServiceProvider());
                _ = host.CloseTool(animCommands);
                _ = host.CloseTool(stateChanges);
            }
        });
    }

    [TestMethod]
    public void ClosingTheEditorWithNoToolWindowsOpenChangesNothing()
    {
        StaUiThread.Run(() =>
        {
            var host = CreateHost(new ToolView(), new ToolView());
            var previousProvider = ServiceLocator.Current;

            ServiceLocator.Configure(new ServiceCollection().AddSingleton(host).BuildServiceProvider());

            try
            {
                Uninitialized<AnimationEditorWindowViewModel>().OnClosed();

                Assert.IsNull(host.FindTool<AnimCommandsEditorWindowViewModel>());
                Assert.IsNull(host.FindTool<StateChangesEditorWindowViewModel>());
            }
            finally
            {
                ServiceLocator.Configure(previousProvider ?? new ServiceCollection().BuildServiceProvider());
            }
        });
    }

    private static DialogHost CreateHost(ToolView animCommandsView, ToolView stateChangesView)
    {
        var catalog = new DialogCatalog();

        _ = catalog.Locator.Register<AnimCommandsEditorWindowViewModel>(() => animCommandsView, framed: false);
        _ = catalog.Locator.Register<StateChangesEditorWindowViewModel>(() => stateChangesView, framed: false);

        return new DialogHost(catalog, new DialogService(catalog.Locator, DialogHost.OwnerResolver, DialogHost.ServiceOptions));
    }

    // The view models of the editor resolve a wad, an editor and services in their constructors, which a unit test has not got.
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
