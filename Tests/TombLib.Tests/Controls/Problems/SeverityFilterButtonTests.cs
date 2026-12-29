using System.Windows.Automation;
using System.Windows.Controls;
using TombLib.Icons;
using TombLib.WPF.Controls.Problems;

namespace TombLib.Test;

/// <summary>The filter button of a list of problems shows the icon and the number of its severity, and its tool tip is its name for a screen reader.</summary>
[TestClass]
public class SeverityFilterButtonTests
{
    [TestMethod]
    public void TheButtonShowsTheIconAndTheNumber_AndIsNamedByItsToolTip() => StaTest.Run(static () =>
    {
        var button = new SeverityFilterButton { Severity = ProblemSeverity.Warning, Count = 12, ToolTip = "12 warnings" };
        var parts = (Panel)button.Content;

        Assert.AreSame(IconSources.LoadLive("General/severity-warning"), parts.Children.OfType<SeverityIcon>().Single().Source);
        Assert.AreEqual("12", parts.Children.OfType<TextBlock>().Single().Text);
        Assert.AreEqual("12 warnings", AutomationProperties.GetName(button));

        button.Count = 0;
        button.ToolTip = "No warnings";

        Assert.AreEqual("0", parts.Children.OfType<TextBlock>().Single().Text);
        Assert.AreEqual("No warnings", AutomationProperties.GetName(button));
    });

    [TestMethod]
    public void EverySeverityHasAnIconOfItsOwn()
    {
        string[] paths = [.. Enum.GetValues<ProblemSeverity>().Select(SeverityIcon.GetPath)];

        CollectionAssert.AllItemsAreUnique(paths);

        foreach (string path in paths)
            Assert.IsNotNull(IconSources.Load(path));
    }
}
