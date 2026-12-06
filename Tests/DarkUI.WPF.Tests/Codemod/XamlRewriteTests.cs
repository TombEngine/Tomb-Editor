using R8Codemod;
using static DarkUI.WPF.Tests.Codemod.CodemodFixtures;

namespace DarkUI.WPF.Tests.Codemod;

/// <summary>The codemod on XAML: each form of an old key and of <c>x:Static</c>, the removal of the unused namespace, idempotence and the refusals.</summary>
[TestClass]
public class XamlRewriteTests
{
    [TestMethod]
    public void DynamicResource_OfAnOldBrush_BecomesTheBrushOfItsToken()
    {
        var result = Rewrite("A.xaml", "<Border Background=\"{DynamicResource Brush_Background}\" BorderBrush=\"{DynamicResource Brush_Background_Low}\" />");

        Assert.AreEqual("<Border Background=\"{DynamicResource Brush_Surface}\" BorderBrush=\"{DynamicResource Brush_Surface_Sunken}\" />", result.Text);
        Assert.AreEqual(2, result.Edits.Count);
        Assert.AreEqual(0, result.Refusals.Count);
    }

    [TestMethod]
    public void StaticResource_OfAnOldBrush_BecomesTheBrushOfItsToken()
    {
        var result = Rewrite("A.xaml", "<Border Background=\"{StaticResource Brush_Background}\" />");

        Assert.AreEqual("<Border Background=\"{StaticResource Brush_Surface}\" />", result.Text);
    }

    [TestMethod]
    public void TheResourceKeyForm_KeepsItsShape()
    {
        var result = Rewrite("A.xaml", "<Border Background=\"{DynamicResource ResourceKey=Brush_Background}\" />");

        Assert.AreEqual("<Border Background=\"{DynamicResource ResourceKey=Brush_Surface}\" />", result.Text);
    }

    [TestMethod]
    public void AnOldColourKey_BecomesTheColourToken_AndAKeyWithoutAPrefixBecomesABrush()
    {
        var result = Rewrite("A.xaml", "<Setter Value=\"{DynamicResource Color_Background}\" /><Setter Value=\"{DynamicResource Dock_Gap}\" />");

        Assert.AreEqual("<Setter Value=\"{DynamicResource Color_Surface}\" /><Setter Value=\"{DynamicResource Brush_Surface_Sunken}\" />", result.Text);
    }

    [TestMethod]
    public void AKeyThatIsNotAnAlias_IsLeftAlone()
    {
        const string text = "<Border Background=\"{DynamicResource Brush_Surface}\" Margin=\"{StaticResource Metric_SmallFontSize}\" />";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(0, result.Edits.Count + result.Refusals.Count);
    }

    [TestMethod]
    public void XStatic_OfADefaultsMember_BecomesAStaticResourceOfItsMetric()
    {
        string text = Window("<TextBlock FontSize=\"{x:Static darkUI:Defaults.SmallFontSize}\" Margin=\"{x:Static darkUI:Defaults.MediumThickness}\" />");
        var result = Rewrite("A.xaml", text);

        StringAssert.Contains(result.Text, "FontSize=\"{StaticResource Metric_SmallFontSize}\" Margin=\"{StaticResource Metric_MediumThickness}\"");
        Assert.AreEqual(2, result.Edits.Count);
    }

    [TestMethod]
    public void XStatic_InAPropertyElementAndInABinding_IsRewritten()
    {
        string text = Window(
            """
            <Border>
            	<Border.Margin>
            		<Thickness Left="{x:Static darkUI:Defaults.MediumThicknessWidth}" Top="{ x:Static darkUI:Defaults.MediumThicknessWidth }" />
            	</Border.Margin>
            	<Border.Tag>
            		<sys:Double>{x:Static darkUI:Defaults.SmallFontSize}</sys:Double>
            	</Border.Tag>
            	<TextBlock Text="{Binding Source={x:Static darkUI:Defaults.SmallFontSize}}" />
            </Border>
            """);
        var result = Rewrite("A.xaml", text);

        StringAssert.Contains(result.Text, "<Thickness Left=\"{StaticResource Metric_MediumThicknessWidth}\" Top=\"{StaticResource Metric_MediumThicknessWidth}\" />");
        StringAssert.Contains(result.Text, "<sys:Double>{StaticResource Metric_SmallFontSize}</sys:Double>");
        StringAssert.Contains(result.Text, "Text=\"{Binding Source={StaticResource Metric_SmallFontSize}}\"");
        Assert.AreEqual(4, result.Edits.Count);
    }

    [TestMethod]
    public void AUnusedNamespace_IsRemovedWithItsLine()
    {
        string text = Window("<TextBlock FontSize=\"{x:Static darkUI:Defaults.SmallFontSize}\" />");
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(1, result.NamespacesRemoved);
        Assert.IsFalse(result.Text.Contains("xmlns:darkUI", StringComparison.Ordinal));
        Assert.AreEqual(
            Crlf(
                """
                <Window
                	xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                	xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
                <TextBlock FontSize="{StaticResource Metric_SmallFontSize}" />
                </Window>

                """),
            result.Text);
    }

    [TestMethod]
    public void ANamespace_StaysWhenSomethingElseUsesIt()
    {
        string text = Window("<darkUI:Thing /><TextBlock FontSize=\"{x:Static darkUI:Defaults.SmallFontSize}\" />");
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(0, result.NamespacesRemoved);
        StringAssert.Contains(result.Text, "xmlns:darkUI");
    }

    [TestMethod]
    public void ANamespace_StaysWhenAnotherDefaultsUseIsRefused()
    {
        string text = Window("<TextBlock FontSize=\"{x:Static darkUI:Defaults.SmallFontSize}\" Tag=\"{x:Static darkUI:Defaults.WithoutMetric}\" />");
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(1, result.Edits.Count);
        Assert.AreEqual(1, result.Refusals.Count);
        Assert.AreEqual(0, result.NamespacesRemoved);
    }

    [TestMethod]
    public void ANamespace_StaysWhenIgnorableNamesIt()
    {
        string text = Crlf(
            """
            <Window
            	xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
            	xmlns:darkUI="clr-namespace:DarkUI.WPF;assembly=DarkUI.WPF"
            	mc:Ignorable="darkUI">
            	<TextBlock FontSize="{x:Static darkUI:Defaults.SmallFontSize}" />
            </Window>
            """);
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(0, result.NamespacesRemoved);
    }

    [TestMethod]
    public void TheDarkUiUriAndAnotherPrefix_AreRecognised()
    {
        string text = Crlf(
            """
            <Window xmlns:local="clr-namespace:DarkUI.WPF" xmlns:ui="http://schemas.darkui.wpf/xaml">
            	<TextBlock FontSize="{x:Static local:Defaults.SmallFontSize}" Tag="{x:Static ui:Defaults.SmallFontSize}" />
            </Window>
            """);
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(2, result.Edits.Count);
        Assert.AreEqual(2, result.NamespacesRemoved);
        Assert.IsFalse(result.Text.Contains("xmlns:local", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheRewrite_IsIdempotent()
    {
        string text = Window("<Border Background=\"{DynamicResource Brush_Background}\" Margin=\"{x:Static darkUI:Defaults.MediumThickness}\" />");
        var first = Rewrite("A.xaml", text);
        var second = Rewrite("A.xaml", first.Text);

        Assert.AreNotEqual(text, first.Text);
        Assert.AreEqual(first.Text, second.Text);
        Assert.AreEqual(0, second.Edits.Count);
        Assert.AreEqual(0, second.NamespacesRemoved);
    }

    [TestMethod]
    public void Comments_AreNeitherRewrittenNorCounted()
    {
        const string text = "<!-- Background=\"{DynamicResource Brush_Background}\" {x:Static darkUI:Defaults.SmallFontSize} -->\r\n<Border />";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(0, result.Edits.Count + result.Refusals.Count);
    }

    [TestMethod]
    public void EverythingOutsideTheEdits_StaysByteForByte()
    {
        const string text = "\t<Border  Background = \"{DynamicResource   Brush_Background  }\"\r\n\t\tTag=\"a&amp;b\"   />\t\r\n\r\n\r\n";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual("\t<Border  Background = \"{DynamicResource   Brush_Surface  }\"\r\n\t\tTag=\"a&amp;b\"   />\t\r\n\r\n\r\n", result.Text);
    }

    [TestMethod]
    public void TheEdits_NameTheirLine()
    {
        var result = Rewrite("A.xaml", "<A />\r\n<B Background=\"{DynamicResource Brush_Background}\" />\r\n<C />");

        Assert.AreEqual(2, result.Edits.Single().Line);
    }

    [TestMethod]
    public void TheOptions_SelectTheKindOfRewrite()
    {
        string text = Window("<Border Background=\"{DynamicResource Brush_Background}\" Margin=\"{x:Static darkUI:Defaults.MediumThickness}\" />");

        var aliasesOnly = Rewrite("A.xaml", text, new RewriteOptions(true, false));
        var defaultsOnly = Rewrite("A.xaml", text, new RewriteOptions(false, true));

        StringAssert.Contains(aliasesOnly.Text, "Brush_Surface");
        StringAssert.Contains(aliasesOnly.Text, "x:Static darkUI:Defaults.MediumThickness");
        StringAssert.Contains(defaultsOnly.Text, "Brush_Background");
        StringAssert.Contains(defaultsOnly.Text, "Metric_MediumThickness");
    }

    [DataTestMethod]
    [DataRow("{DynamicResource Brush_HoverHighlight}", "overlay pair: migrate by hand (I2/I7)")]
    [DataRow("{DynamicResource Brush_CheckedHighlight}", "overlay pair: migrate by hand (I2/I7)")]
    [DataRow("{DynamicResource Opacity_HoveredHighlight}", "overlay pair")]
    [DataRow("{DynamicResource Brush_Differs_OnClassic}", "differs from Color_Surface on Classic")]
    public void AnAliasThatIsNotValuePreserving_IsRefusedWithItsReason(string use, string reason)
    {
        string text = $"<Border Background=\"{use}\" />";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(0, result.Edits.Count);
        Assert.AreEqual(1, result.Refusals.Count);
        StringAssert.Contains(result.Refusals[0].Reason, reason);
        Assert.AreEqual(1, result.Found(UseKind.Alias));
    }

    [TestMethod]
    public void AnAliasWithACompatValueEqualToItsToken_IsRenamed()
    {
        var result = Rewrite("A.xaml", "<Border Background=\"{DynamicResource Brush_Same_OnDark}\" />");

        Assert.AreEqual("<Border Background=\"{DynamicResource Brush_Surface}\" />", result.Text);
    }

    [TestMethod]
    public void ADockMemberRead_IsRefusedAndCounted()
    {
        const string text = "<Border Background=\"{DynamicResource {x:Static avalon:ResourceKeys.Background}}\" />";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(1, result.Refusals.Count);
        StringAssert.Contains(result.Refusals[0].Reason, "ResourceKeys");
    }

    [TestMethod]
    public void AKeyThatTheFileDefinesItself_IsNotRenamed()
    {
        const string text = "<SolidColorBrush x:Key=\"Brush_Background\" /><Border Background=\"{DynamicResource Brush_Background}\" />";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        StringAssert.Contains(result.Refusals.Single().Reason, "defines this key itself");
    }

    [DataTestMethod]
    [DataRow("{x:Static darkUI:Defaults.CurrentTheme}", "mutable")]
    [DataRow("{x:Static darkUI:Defaults.WithoutMetric}", "does not exist in Metrics.xaml")]
    [DataRow("{x:Static darkUI:Defaults.Drifted}", "differs from the member")]
    [DataRow("{x:Static darkUI:Defaults.WrongType}", "the type of Metric_WrongType (Double) differs from the member (Thickness)")]
    [DataRow("{x:Static darkUI:Defaults.Unknown}", "not a member")]
    public void ADefaultsUseWithoutAnEqualMetric_IsRefusedWithItsReason(string use, string reason)
    {
        string text = Window($"<TextBlock Tag=\"{use}\" />");
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(1, result.Refusals.Count);
        StringAssert.Contains(result.Refusals[0].Reason, reason);
    }

    [TestMethod]
    public void APrefixOfAnotherNamespace_AndAnUndeclaredPrefix_AreRefused()
    {
        const string text = "<Window xmlns:other=\"clr-namespace:Other.Library\"><A Tag=\"{x:Static other:Defaults.SmallFontSize}\" B=\"{x:Static nowhere:Defaults.SmallFontSize}\" /></Window>";
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(2, result.Refusals.Count);
        StringAssert.Contains(result.Refusals[0].Reason, "does not stand for DarkUI.WPF");
        StringAssert.Contains(result.Refusals[1].Reason, "not declared");
    }

    [TestMethod]
    public void ANamespace_StaysWhenACommentStillUsesItsPrefix()
    {
        string text = Window("<!-- <darkUI:Thing /> --><TextBlock FontSize=\"{x:Static darkUI:Defaults.SmallFontSize}\" />");
        var result = Rewrite("A.xaml", text);

        Assert.AreEqual(1, result.Edits.Count);
        Assert.AreEqual(0, result.NamespacesRemoved);
        Assert.AreEqual(1, result.NamespacesKept);
        StringAssert.Contains(result.Text, "xmlns:darkUI");
    }
}
