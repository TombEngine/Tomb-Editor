using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.QuickPick;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.CommandPalette;
using TombEditor.Features.Toolbar;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Workbench.Palette;

namespace TombEditor.Tests.Commands;

/// <summary>
/// The table of the command icons (<see cref="CommandIcons"/>): it names real commands and real icons, and the menu, the toolbar, the command palette and the buttons of the panels show the icon of
/// the table.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class CommandIconsTests
{
    [TestMethod]
    public void EveryEntry_NamesACommandAndAnIcon()
    {
        HashSet<string> commands = [.. CommandHandler.Commands.Select(static command => command.Name)];
        HashSet<string> icons = [.. typeof(IconSources).Assembly.GetManifestResourceNames()];

        string[] wrong =
        [
            .. CommandIcons.All.Where(entry => !commands.Contains(entry.Key) || !icons.Contains($"TombLib.Icons.Svg.{entry.Value.Replace('/', '.')}.svg"))
                .Select(static entry => $"{entry.Key}: {entry.Value}")
        ];

        Assert.AreEqual(string.Empty, string.Join(", ", wrong));
    }

    [TestMethod]
    public void TheMenuTheToolbarAndThePalette_ShowTheIconOfTheTable()
    {
        StaUiThread.Run(() =>
        {
            using SurfaceRig rig = SurfaceRig.Create();

            foreach (SurfaceRig.MenuEntry entry in rig.Menu)
                AssertIcon(entry.Command, (entry.Item.Icon as Image)?.Source, "menu");

            ButtonBase[] buttons = [.. ToolbarButtonRegistry.Specs.Select(ToolbarButtonRegistry.CreateButton).OfType<ButtonBase>()];

            Assert.AreEqual(ToolbarButtonRegistry.Specs.Count - 1, buttons.Length, "Every button but the dropdown runs a command.");

            foreach (ButtonBase button in buttons)
                AssertIcon(EditorToolButton.GetCommand(button) ?? string.Empty, ((Image)button.Content).Source, "toolbar");

            PaletteHost palette = rig.Provider.GetRequiredService<PaletteHost>();

            palette.Open(PaletteModes.Commands);
            UiPump.WaitUntil(() => palette.Controller.State.Rows.Any(static row => row.Item is not null), "the palette to list");

            QuickPickItem[] items = [.. palette.Controller.State.Rows.Select(static row => row.Item).OfType<QuickPickItem>()];

            Assert.IsTrue(items.Any(static item => item.IconKey == CommandPaletteRows.NoIconKey) && items.Any(static item => !item.IsEnabled && item.IconKey != CommandPaletteRows.NoIconKey));

            foreach (QuickPickItem item in items)
                Assert.AreEqual(CommandIcons.GetPath(item.Key) ?? CommandPaletteRows.NoIconKey, item.IconKey, item.Key);
        });
    }

    [TestMethod]
    public void TheButtonsOfThePanels_ShowTheIconOfTheTable()
    {
        string folder = Path.Combine(Golden.RepositoryRoot, "TombEditor", "Features");
        var wrong = new List<string>();
        int found = 0;

        foreach (string file in Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories))
        {
            foreach (XElement button in XElement.Load(file).Descendants())
            {
                Match command = ToolTipCommand().Match(button.Attribute("ToolTip")?.Value ?? string.Empty);
                Match icon = button.Descendants().Where(static element => element.Name.LocalName == "Image").Select(static image => IconPath().Match(image.Attribute("Source")?.Value ?? string.Empty))
                    .FirstOrDefault(static match => match.Success) ?? Match.Empty;

                if (!command.Success || !icon.Success)
                    continue;

                found++;

                // The browser of the imported geometry adds with a plus, as the other lists do; the menu and the toolbar show what is added.
                if (command.Groups["id"].Value != "AddImportedGeometry" && CommandIcons.GetPath(command.Groups["id"].Value) != icon.Groups["path"].Value)
                    wrong.Add($"{Path.GetFileName(file)}: {command.Groups["id"].Value} shows {icon.Groups["path"].Value}");
            }
        }

        Assert.IsTrue(found >= 25, "The panels have buttons with an icon that run a command: " + found);
        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, wrong));
    }

    [TestMethod]
    public void TheLightTypesOfTheLightingPanel_ShowTheIconOfTheCommandThatAddsThem()
    {
        string file = Path.Combine(Golden.RepositoryRoot, "TombEditor", "Features", "DockableViews", "LightingPanel", "LightingView.xaml");
        XElement list = XElement.Load(file).Descendants().Single(static element => element.Name.LocalName == "ComboBox" && element.Attribute("SelectedIndex")?.Value == "{Binding SelectedLightType}");
        string[] shown = [.. list.Descendants().Where(static element => element.Name.LocalName == "Image").Select(static image => IconPath().Match(image.Attribute("Source")?.Value ?? string.Empty).Groups["path"].Value)];

        // The panel lists the types in the order of the enum.
        string?[] expected = [.. Enum.GetValues<LightType>().Select(static type => CommandIcons.GetPath(GetAddCommand(type)))];

        CollectionAssert.AreEqual(expected, shown);
    }

    private static string GetAddCommand(LightType type) => type switch
    {
        LightType.Point => "AddPointLight",
        LightType.Shadow => "AddShadow",
        LightType.Spot => "AddSpotLight",
        LightType.Effect => "AddEffectLight",
        LightType.Sun => "AddSunLight",
        LightType.FogBulb => "AddFogBulb",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    private static void AssertIcon(string command, ImageSource? shown, string surface)
        => Assert.AreSame(CommandIcons.GetPath(command) is { } path ? IconSources.LoadLive(path) : null, shown, $"{command} in the {surface}");

    [GeneratedRegex("CommandToolTip\\s+(?<id>[A-Za-z0-9]+)")]
    private static partial Regex ToolTipCommand();

    [GeneratedRegex("tomb:Icon\\s+(?<path>[^}]+)}")]
    private static partial Regex IconPath();
}
