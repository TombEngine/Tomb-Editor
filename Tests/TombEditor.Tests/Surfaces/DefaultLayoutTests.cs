using System.IO;
using System.Xml.Linq;
using TestSupport;

namespace TombEditor.Tests.Surfaces;

/// <summary>Checks the arrangement of the panels that the main window starts with, which is the arrangement of the WinForms editor.</summary>
[TestClass]
public class DefaultLayoutTests
{
    [TestMethod]
    public void TheItemProperties_AreTheSecondTabOfTheTextures()
    {
        XElement pane = Panel("itemProperties").Parent ?? throw new InvalidOperationException("The panel has no pane.");

        Assert.AreEqual("texturePanel, itemProperties", string.Join(", ", pane.Elements().Select(static panel => panel.Attribute("ContentId")?.Value)));
        Assert.AreEqual("True", Panel("texturePanel").Attribute("IsSelected")?.Value, "The textures are in front.");
    }

    private static XElement Panel(string contentId)
        => XDocument.Load(Path.Combine(RepositoryLocator.FindRoot(), "TombEditor", "MainWindow.xaml"))
            .Descendants()
            .Single(element => element.Attribute("ContentId")?.Value == contentId);
}
