using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>The heuristic of the spacing ratchet, case by case (<see cref="SpacingScan"/>): what counts as a one-sided sibling margin and what is an inset.</summary>
[TestClass]
public class SpacingScanTests
{
    private const string Header = "<StackPanel xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">";

    private static readonly Dictionary<string, string> s_thicknesses = new() { ["Metric_SmallThickness_Right"] = "4,0,0,0", ["Metric_MediumThickness"] = "8,8,8,8" };

    private static readonly Dictionary<string, string> s_doubles = new() { ["Metric_MediumThicknessWidth"] = "8" };

    private static List<SpacingFinding> Scan(string children)
        => SpacingScan.Scan(Header + children + "</StackPanel>", s_thicknesses, s_doubles);

    [TestMethod]
    [DataRow("0,8,0,0")]
    [DataRow("0,0,6,0")]
    [DataRow("4,0,0,0")]
    [DataRow("0,0,0,4")]
    [DataRow("0,3")]
    [DataRow("2,0")]
    [DataRow("0,4,0,4")]
    [DataRow("6,0,6,0")]
    [DataRow("{StaticResource Metric_SmallThickness_Right}")]
    public void AMarginWithNonZeroSidesOnOneAxisIsOneSided(string margin)
        => Assert.AreEqual(1, Scan($"<Button Margin=\"{margin}\" /><Button />").Count, margin);

    [TestMethod]
    [DataRow("6")]
    [DataRow("4,4")]
    [DataRow("19,8,0,0")]
    [DataRow("4,0,0,4")]
    [DataRow("0")]
    [DataRow("0,0,0,0")]
    [DataRow("-4,0,0,0")]
    [DataRow("0,-1,0,0")]
    [DataRow("{StaticResource Metric_MediumThickness}")]
    [DataRow("{TemplateBinding Padding}")]
    [DataRow("{Binding Gap}")]
    [DataRow("{StaticResource Unknown}")]
    public void AnInsetAnOverlapAndAMarginThatIsNotReadIsNotCounted(string margin)
        => Assert.AreEqual(0, Scan($"<Button Margin=\"{margin}\" /><Button />").Count, margin);

    [TestMethod]
    public void AnElementWithoutSiblingsIsNotCounted()
        => Assert.AreEqual(0, Scan("<Button Margin=\"0,8,0,0\" />").Count);

    [TestMethod]
    public void AParentThatIsNoPanelIsNotCounted()
        => Assert.AreEqual(0, Scan("<Border><Button Margin=\"0,8,0,0\" /></Border>").Count);

    [TestMethod]
    public void APropertyElementIsNeitherASiblingNorAnElement()
        => Assert.AreEqual(
            0,
            SpacingScan.Scan("<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Grid.RowDefinitions><RowDefinition Height=\"Auto\" /></Grid.RowDefinitions><Button Margin=\"0,8,0,0\" /></Grid>", s_thicknesses).Count);

    [TestMethod]
    public void TheSpacedPanelsAreTheParentsOfSiblings()
        => Assert.AreEqual(
            1,
            SpacingScan.Scan("<spaced:SpacedGrid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:spaced=\"clr-namespace:Nickelony.Toolkit.SpacedPanels.Wpf\"><Button Margin=\"0,4,0,0\" /><Button /></spaced:SpacedGrid>", s_thicknesses).Count);

    [TestMethod]
    public void ACommentWithAReasonExemptsTheElementAfterItAndTheExemptionIsCounted()
    {
        FileScan scan = SpacingScan.ScanAll(Header + "<!-- spacing-ok: a hairline that touches its neighbor --><Rectangle Margin=\"0,0,0,4\" /><Button Margin=\"0,8,0,0\" /></StackPanel>", s_thicknesses, s_doubles);

        Assert.AreEqual(1, scan.Findings.Count);
        Assert.AreEqual(1, scan.Exemptions.Count);
        Assert.AreEqual("Rectangle", scan.Exemptions[0].Element);
    }

    [TestMethod]
    [DataRow("<!-- spacing-ok -->")]
    [DataRow("<!-- spacing-ok: -->")]
    [DataRow("<!-- spacing-ok:   -->")]
    [DataRow("<!-- spacing-okay: no -->")]
    public void ACommentWithoutAReasonExemptsNothing(string comment)
        => Assert.AreEqual(2, Scan(comment + "<Rectangle Margin=\"0,0,0,4\" /><Button Margin=\"0,8,0,0\" />").Count, comment);

    [TestMethod]
    [DataRow("<Button.Margin><Thickness Top=\"8\" /></Button.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness Top=\"{StaticResource Metric_MediumThicknessWidth}\" /></Button.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness Left=\"4\" Right=\"4\" /></Button.Margin>", 1)]
    [DataRow("<StackPanel.Margin><Thickness Top=\"8\" /></StackPanel.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness Left=\"8\" Top=\"8\" /></Button.Margin>", 0)]
    [DataRow("<Button.Margin><Thickness Top=\"-4\" /></Button.Margin>", 0)]
    [DataRow("<Button.Margin><Thickness Top=\"{Binding Gap}\" /></Button.Margin>", 0)]
    [DataRow("<Button.Margin>0,8,0,0</Button.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness>0,8,0,0</Thickness></Button.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness>4,4</Thickness></Button.Margin>", 0)]
    [DataRow("<Button.Margin><Thickness>{StaticResource Metric_SmallThickness_Right}</Thickness></Button.Margin>", 1)]
    [DataRow("<Button.Margin><Thickness>0,-4,0,0</Thickness></Button.Margin>", 0)]
    public void AMarginWrittenAsAPropertyElementIsRead(string property, int expected)
        => Assert.AreEqual(expected, Scan($"<Button>{property}</Button><Button />").Count, property);

    [TestMethod]
    public void TheFindingKnowsItsLineItsElementAndItsParent()
    {
        SpacingFinding finding = Scan("\n<Button Margin=\"0,8,0,0\" /><Button />").Single();

        Assert.AreEqual(2, finding.Line);
        Assert.AreEqual("Button", finding.Element);
        Assert.AreEqual("StackPanel", finding.Parent);
        Assert.AreEqual("0,8,0,0", finding.Margin);
    }
}
