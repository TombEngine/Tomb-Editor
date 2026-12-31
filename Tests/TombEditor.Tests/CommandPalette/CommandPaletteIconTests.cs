using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.QuickPick.Wpf;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.CommandPalette;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Workbench.Palette;

namespace TombEditor.Tests.CommandPalette;

/// <summary>
/// The icons in the rows of the open command palette: a command shows the image that the menu shows (which follows the theme), and a command without one keeps the space of it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandPaletteIconTests
{
    [TestMethod]
    public void ARowShowsTheIconOfItsCommand_AndARowWithoutAnIconStaysInLine()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create(TRVersion.Game.TombEngine);
            using var rig = GroupHostRig.Create(workspace, localized: true);
            var palette = rig.Services.GetRequiredService<PaletteHost>();
            var content = new Grid();
            var window = new Window { Content = content, Width = 700, Height = 500, Left = 0, Top = 0, ShowInTaskbar = false };

            window.Show();

            try
            {
                using var launcher = new CommandPaletteLauncher(palette);

                launcher.Attach(window, static () => 0.0);
                launcher.Show();

                (Image withIcon, double textWithIcon) = FindRow(palette, launcher, "Undo");
                (Image without, double textWithout) = FindRow(palette, launcher, "Cut");

                Assert.AreSame(IconSources.LoadLive(CommandIcons.All["Undo"]), withIcon.Source);
                Assert.AreEqual(16.0, withIcon.ActualWidth);
                Assert.AreEqual(Visibility.Visible, without.Visibility);
                Assert.IsTrue(((DrawingImage)without.Source).Drawing is GeometryDrawing { Brush: SolidColorBrush { Color.A: 0 } }, "The picture of a row without an icon is empty.");
                Assert.AreEqual(textWithIcon, textWithout, 0.01, "The names start at the same place.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static (Image Icon, double TextLeft) FindRow(PaletteHost palette, CommandPaletteLauncher launcher, string commandId)
    {
        QuickPickBox box = launcher.Box ?? throw new AssertFailedException("The palette is not open.");
        string title = CommandHandler.GetCommand(commandId).FriendlyName;

        palette.Controller.SetText(PaletteModes.Commands.Prefix + title);
        UiPump.WaitUntil(() => palette.Controller.State.Rows.FirstOrDefault(static row => row.Item is not null)?.Item?.Key == commandId, commandId + " to lead the list");
        UiPump.Flush();
        box.UpdateLayout();

        ListBoxItem row = Descendants(box).OfType<ListBoxItem>().First(item => (item.DataContext as QuickPickRowModel)?.Row.Item?.Key == commandId);
        var icon = Descendants(row).OfType<Image>().Single();
        TextBlock label = Descendants(row).OfType<TextBlock>().First(static text => text.Name == "Label");

        return (icon, label.TranslatePoint(default, box).X);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            yield return child;

            foreach (DependencyObject deeper in Descendants(child))
                yield return deeper;
        }
    }
}
