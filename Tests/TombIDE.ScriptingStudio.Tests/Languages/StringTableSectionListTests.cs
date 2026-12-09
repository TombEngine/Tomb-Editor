using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The section list of the string table (owner feedback round 6, F83): a header, a bar at the selected section, the number of strings of each section, and the names that a reader of the
/// screen and a keyboard rely on, in Dark, Light and Classic.
/// </summary>
[TestClass]
public class StringTableSectionListTests
{
	private const string English = "; header comment\r\n[Strings]\r\nOne\r\nTwo\r\nThree\r\n\r\n[PSXStrings]\r\nFour\r\nFive\r\n[PCStrings]\r\nSix\r\n[ExtraNG]\r\n0: Zero\r\n1: One\r\n2: Two\r\n";

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), English);
		});

	[TestMethod]
	[DataRow(Theme.Dark)]
	[DataRow(Theme.Light)]
	[DataRow(Theme.WinRoomEdit)]
	public void TheSectionList_MarksTheSelectedSection_ShowsTheCountOfEach_AndKeepsItsNames(Theme theme) => WpfTestHost.RunAsync(async () =>
	{
		try
		{
			ThemeManager.Apply(theme);

			await using StudioHarness studio = await StartAsync();

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			EditorTab tab = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt")) ?? throw new InvalidOperationException("The file did not open.");
			var table = (StringTableEditor)(DocumentSession.EditorOf(tab) ?? throw new InvalidOperationException("The tab has no editor."));

			var view = new StringTableEditorView(table.ViewModel);
			var window = new Window { Content = view, Width = 640, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			window.Show();

			try
			{
				WpfTestHost.Flush();
				window.UpdateLayout();

				ListBox list = FindVisual<ListBox>(view).Single(static box => box.Name == "SectionList");

				// The names stay: the list is named for a reader of the screen, and a keyboard moves through it.
				Assert.AreEqual("Sections", AutomationProperties.GetName(list));
				Assert.IsTrue(list.Focusable);
				Assert.IsTrue(FindVisual<TextBlock>(view).Any(static text => text.Text == "Sections" && text.FontWeight == FontWeights.SemiBold), "The panel has a header.");

				// One count for each section, the number of its strings.
				CollectionAssert.AreEqual(new[] { 3, 2, 1, 3 }, table.ViewModel.Sections.Select(static section => section.RowCount).ToArray());
				CollectionAssert.AreEqual(new[] { "3", "2", "1", "3" }, FindVisual<TextBlock>(list).Select(static text => text.Text).Where(static text => text.Length == 1 && char.IsDigit(text[0])).ToArray(), "The badge of each section shows its count.");

				// The first section is selected, and its bar is the accent; the others keep the place of the bar and draw nothing.
				AssertBars(list, 0, theme);

				// A section that is selected by the keyboard takes the bar along.
				SelectSection(list, 2);
				WpfTestHost.Flush();
				window.UpdateLayout();

				Assert.AreSame(table.ViewModel.Sections[2], table.ViewModel.SelectedSection, "The list drives the selected section of the table.");
				AssertBars(list, 2, theme);
			}
			finally
			{
				window.Close();
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	private static void SelectSection(ListBox list, int index)
	{
		list.SelectedIndex = index;
		list.UpdateLayout();
	}

	private static void AssertBars(ListBox list, int selected, Theme theme)
	{
		var accent = (Color)Application.Current.FindResource("Color_Accent");

		for (int i = 0; i < list.Items.Count; i++)
		{
			var container = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(i);
			ContentPresenter presenter = FindVisual<ContentPresenter>(container).First();
			var bar = (Border)presenter.ContentTemplate.FindName("SelectionBar", presenter);
			var fill = (bar.Background as SolidColorBrush)?.Color ?? Colors.Transparent;

			if (i == selected)
				Assert.AreEqual(accent, fill, $"{theme}: the selected section has the accent bar.");
			else
				Assert.AreEqual(0, fill.A, $"{theme}: section {i} has no bar.");
		}
	}

	private static IEnumerable<T> FindVisual<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in FindVisual<T>(child))
				yield return inner;
		}
	}
}
