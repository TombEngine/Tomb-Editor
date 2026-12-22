#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.DockableViews.AnimationEditor;

namespace WadTool.Tests;

[TestClass]
[DoNotParallelize]
public class AnimationEditorPanelTests
{
    [TestMethod]
    public void PanelsLoadTheirXaml()
    {
        StaUiThread.Run(() =>
        {
            var styles = new ResourceDictionary { Source = new Uri("/WadTool;component/Features/DockableViews/AnimationEditor/PanelStyles.xaml", UriKind.Relative) };
            Assert.IsTrue(styles.Contains("Axis") && styles.Contains("Val") && styles.Contains("Nud") && styles.Contains("TbBtn"));

            UserControl[] panels =
            [
                new SkeletonPanel(),
                new TransformPanel(),
                new RootMotionPanel(),
                new BoundingBoxPanel(),
                new AnimationListPanel(),
                new CurrentAnimationPanel(),
                new AnimationBlendingPanel(),
                new TimelinePanel()
            ];

            foreach (var panel in panels)
            {
                panel.Measure(new Size(280.0, 400.0));
                Assert.IsNotNull(panel.Content);
            }
        });
    }

    [TestMethod]
    public void WindowLoadsItsXaml()
    {
        StaUiThread.Run(() =>
        {
            var window = new AnimationEditorWindow();

            Assert.IsNotNull(window.FindName("timelinePanel"));
            Assert.IsNotNull(window.FindName("dockManager"));
        });
    }

    [TestMethod]
    public void EveryDialogViewModelHasARegisteredView()
    {
        var catalog = new DialogCatalog();

        WadToolDialogCatalog.Register(catalog);

        string[] unregistered =
        [
            .. typeof(WadToolDialogCatalog).Assembly.GetTypes()
                .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(DialogViewModel)) && !catalog.Locator.CanLocate(type))
                .Select(type => type.FullName!)
        ];

        Assert.AreEqual(0, unregistered.Length, "No dialog view is registered for: " + string.Join(", ", unregistered));
    }

    [TestMethod]
    public void EveryDialogViewLoadsItsXaml()
    {
        var failures = new System.Collections.Generic.List<string>();

        foreach (var type in typeof(WadToolDialogCatalog).Assembly.GetTypes().Where(type => type.Name.EndsWith("Window") && type.Namespace?.StartsWith("WadTool.Features.Dialogs") == true))
        {
            StaUiThread.Run(() =>
            {
                try
                {
                    Assert.IsInstanceOfType(Activator.CreateInstance(type), typeof(DialogView));
                }
                catch (Exception exception)
                {
                    failures.Add(type.Name + ": " + exception.GetBaseException().Message);
                }
            });
        }

        Assert.AreEqual(0, failures.Count, string.Join("; ", failures));
    }
}
