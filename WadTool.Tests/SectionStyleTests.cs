#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows;
using System.Windows.Controls;
using WadTool.Features.Dialogs.AnimEditor;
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

    private static void AssertGroupBoxIsFlatSection(FrameworkElement view)
    {
        var style = view.Resources[typeof(GroupBox)] as Style;

        Assert.IsNotNull(style, "The view does not style its group boxes.");
        Assert.AreSame(Application.Current.FindResource("SectionGroupBoxFlat"), style.BasedOn);
        Assert.AreEqual(0, style.Setters.Count, "The group box style of the view sets something of its own.");
    }
}
