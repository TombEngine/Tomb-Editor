#nullable enable

using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using TestSupport;
using WadTool.Features.Dialogs;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests;

/// <summary>The smallest sizes of the panels and the dialogs of WadTool show every control, and a panel that is smaller scrolls.</summary>
[TestClass]
[DoNotParallelize]
public class SmallestSizeTests
{
    [TestMethod]
    public void EveryDockPanelShowsAllItsControlsAtItsSmallestSizeAndScrollsBelowIt()
        => StaUiThread.Run(() =>
        {
            Type[] panels =
            [
                .. new AnimationEditorWindow().dockManager.Layout.Descendents().OfType<LayoutAnchorable>()
                    .Select(static panel => panel.Content).OfType<UserControl>().Select(static view => view.GetType()).Distinct()
            ];

            string[] faults = [.. panels.SelectMany(SmallestSizeKit.CheckPanel)];

            Assert.AreEqual(8, panels.Length);
            Assert.AreEqual(0, faults.Length, string.Join(Environment.NewLine, faults));
        });

    [TestMethod]
    public void TheMainWindowShowsAllItsControlsAtItsSmallestSize()
        => StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            using var shown = new ShownContent(window, window.MinWidth - 16.0, window.MinHeight - 39.0);
            List<string> faults = LayoutFit.Problems(shown.Content);

            Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults));
        });

    [TestMethod]
    public void EveryDialogShowsAllItsControlsAtItsSmallestSize()
        => StaUiThread.Run(() =>
        {
            List<string> faults = SmallestSizeKit.CheckDialogs(typeof(WadToolDialogCatalog).Assembly, WadToolDialogCatalog.Register, []);

            Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults));
        });
}
