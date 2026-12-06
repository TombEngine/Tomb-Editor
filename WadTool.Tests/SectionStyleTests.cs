#nullable enable

using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.SkeletonEditor;

namespace WadTool.Tests;

/// <summary>Checks that the sections of the editor windows are the DarkUI section family and no longer a template of their own.</summary>
[TestClass]
[DoNotParallelize]
public class SectionStyleTests
{
    [TestMethod]
    public void AnimationEditorGroupBoxesAreTheFlatSection()
    {
        StaTestHost.Run(() => AssertGroupBoxIsFlatSection(new AnimationEditorWindow()));
    }

    [TestMethod]
    public void SkeletonEditorGroupBoxesAreTheFlatSection()
    {
        StaTestHost.Run(() => AssertGroupBoxIsFlatSection(new SkeletonEditorWindow()));
    }

    [TestMethod]
    public void MeshEditorHeadersAreSectionHeaders()
    {
        StaTestHost.Run(() => Assert.AreEqual(3, LogicalDescendants(new MeshEditorWindow()).OfType<SectionHeader>().Count()));
    }

    private static void AssertGroupBoxIsFlatSection(FrameworkElement view)
    {
        var style = view.Resources[typeof(GroupBox)] as Style;

        Assert.IsNotNull(style, "The view does not style its group boxes.");
        Assert.AreSame(Application.Current.FindResource("SectionGroupBoxFlat"), style.BasedOn);
        Assert.AreEqual(0, style.Setters.Count, "The group box style of the view sets something of its own.");
    }

    private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;

            foreach (var descendant in LogicalDescendants(child))
                yield return descendant;
        }
    }
}
