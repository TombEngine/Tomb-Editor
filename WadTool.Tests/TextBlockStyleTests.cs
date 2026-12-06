#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Windows;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.StaticEditor;

namespace WadTool.Tests;

/// <summary>Checks that the keyed text styles of the editor windows build on the DarkUI text style, so they keep its font size and its foreground rule.</summary>
[TestClass]
[DoNotParallelize]
public class TextBlockStyleTests
{
    [TestMethod]
    public void AnimationEditorTextStylesBuildOnTheDarkUiTextStyle()
        => StaTestHost.Run(() => AssertBuildOnTextStyle(new AnimationEditorWindow().Resources, "Lbl", "TbLbl"));

    [TestMethod]
    public void MeshEditorTextStylesBuildOnTheDarkUiTextStyle()
        => StaTestHost.Run(() => AssertBuildOnTextStyle(new MeshEditorWindow().Resources, "Lbl"));

    [TestMethod]
    public void SkeletonEditorTextStylesBuildOnTheDarkUiTextStyle()
        => StaTestHost.Run(() => AssertBuildOnTextStyle(new SkeletonEditorWindow().Resources, "AxisLabel"));

    [TestMethod]
    public void StaticEditorTextStylesBuildOnTheDarkUiTextStyle()
        => StaTestHost.Run(() => AssertBuildOnTextStyle(new StaticEditorWindow().Resources, "AxisLabel"));

    [TestMethod]
    public void AnimCommandEditorTextStylesBuildOnTheDarkUiTextStyle()
        => StaTestHost.Run(() => AssertBuildOnTextStyle(new AnimCommandEditor().Resources, "FieldLabel"));

    [TestMethod]
    public void PanelTextStylesBuildOnTheDarkUiTextStyle()
    {
        StaTestHost.Run(() =>
        {
            var styles = new ResourceDictionary { Source = new Uri("/WadTool;component/Features/DockableViews/AnimationEditor/PanelStyles.xaml", UriKind.Relative) };

            AssertBuildOnTextStyle(styles, "Val", "FieldLbl");
        });
    }

    private static void AssertBuildOnTextStyle(ResourceDictionary resources, params string[] keys)
    {
        var textStyle = Application.Current.FindResource(typeof(System.Windows.Controls.TextBlock));

        foreach (var key in keys)
        {
            var style = FindStyle(resources, key);

            Assert.IsNotNull(style, "No style " + key);
            Assert.AreSame(textStyle, style.BasedOn, "The style " + key + " does not build on the DarkUI text style.");
        }
    }

    private static Style? FindStyle(ResourceDictionary resources, string key)
    {
        if (resources[key] is Style style)
            return style;

        foreach (var merged in resources.MergedDictionaries)
        {
            if (FindStyle(merged, key) is { } found)
                return found;
        }

        return null;
    }
}
