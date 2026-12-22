using DarkUI.WPF.Tests.Infrastructure;
using System.Xml;
using System.Xml.Linq;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A button that shows only an icon needs a style for icons (<c>ButtonWithIconOnly</c>): the padding of the plain button is made for text, so it leaves about
/// 10 pixels of a button of 24 for an icon of 16. An icon button is also a square.
/// </summary>
[TestClass]
public class IconButtonScanTests
{
    private static readonly string[] s_buttons = ["Button", "ToggleButton", "RepeatButton"];

    [TestMethod]
    public void NoIconButton_UsesTheStyleOfATextButton()
    {
        string[] found = [.. HostIconButtons().Where(static found => !HasStyle(found.Button)).Select(Describe)];

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, found), "Give these buttons Style=\"{DynamicResource ButtonWithIconOnly}\".");
    }

    [TestMethod]
    public void IconButtonsWithTheSharedStyle_AreSquare()
    {
        string[] found = [.. HostIconButtons().Where(static found => found.Button.Attribute("Style")?.Value.Contains("WithIconOnly", StringComparison.Ordinal) == true && !IsSquare(found.Button)).Select(Describe)];

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, found), "An icon button is 24 by 24: set no height, and the width only to 24.");
    }

    [TestMethod]
    public void TheScan_TellsIconButtonsFromTheOthers()
    {
        var root = XElement.Parse("""
            <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
              <Button Width="24"><Button.Margin>1</Button.Margin><Image /></Button>
              <Button Style="{DynamicResource ButtonWithIconOnly}" Width="30"><Image /></Button>
              <Button Style="{DynamicResource ButtonWithIconOnly}" Width="24"><Image /></Button>
              <ToolBar><Button><Image /></Button></ToolBar>
              <Button Content="Text" />
              <Button><StackPanel><Image /><TextBlock /></StackPanel></Button>
            </StackPanel>
            """);

        XElement[] buttons = [.. IconButtons(root)];

        Assert.AreEqual(3, buttons.Length);
        Assert.IsFalse(HasStyle(buttons[0]));
        Assert.IsFalse(IsSquare(buttons[1]));
        Assert.IsTrue(HasStyle(buttons[2]) && IsSquare(buttons[2]));
    }

    private static IEnumerable<(string File, XElement Button)> HostIconButtons()
    {
        foreach ((_, SourceFile file) in HostProjects.HostFiles())
        {
            if (!file.IsXaml)
                continue;

            foreach (XElement button in IconButtons(XElement.Parse(file.Code, LoadOptions.SetLineInfo)))
                yield return (file.RelativePath, button);
        }
    }

    private static IEnumerable<XElement> IconButtons(XElement root) => root.DescendantsAndSelf().Where(static element =>
    {
        XElement[] content = [.. element.Elements().Where(static child => !child.Name.LocalName.Contains('.', StringComparison.Ordinal))];

        // A ToolBar gives its own style to the buttons in it.
        return s_buttons.Contains(element.Name.LocalName) && content is [{ Name.LocalName: "Image" }] && element.Parent?.Name.LocalName != "ToolBar";
    });

    private static bool HasStyle(XElement button) => button.Attribute("Style") is not null || button.Elements().Any(static child => child.Name.LocalName.EndsWith(".Style", StringComparison.Ordinal));

    private static bool IsSquare(XElement button)
        => button.Attribute("Height") is null && button.Attribute("Width")?.Value is null or "24" or "{StaticResource Metric_InputControl_Height}";

    private static string Describe((string File, XElement Button) found) => $"{found.File}:{((IXmlLineInfo)found.Button).LineNumber}";
}
