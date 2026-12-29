using System.IO;
using System.Xml.Linq;
using TombEditor.Commands;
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

    [TestMethod]
    public void TheWindowMenu_NamesThePanelsAsTheirTabsDo()
    {
        foreach (string command in new[]
        {
            "ShowSectorOptions", "ShowRoomOptions", "ShowItemBrowser", "ShowImportedGeometryBrowser", "ShowContentBrowser", "ShowTriggerList", "ShowLighting", "ShowPalette",
            "ShowTexturePanel", "ShowObjectList", "ShowItemProperties", "ShowLevelProblems", "ShowFlybyTimeline"
        })
        {
            string name = command["Show".Length..];

            Assert.AreEqual(Panel(char.ToLowerInvariant(name[0]) + name[1..]).Attribute("Title")?.Value, EditorSurfaceBindings.GetPanelName(command), command);
        }
    }

    private static XElement Panel(string contentId)
        => XDocument.Load(Path.Combine(RepositoryLocator.FindRoot(), "TombEditor", "MainWindow.xaml"))
            .Descendants()
            .Single(element => element.Attribute("ContentId")?.Value == contentId);
}
