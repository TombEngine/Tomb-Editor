using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.ColorSpaces;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The editor colors as part of the theme (R9 slice I3a; F43): the code colors of the one theme of the application, written in the one swap of the theme and never to the
/// resources of the application. An <c>editor.theme</c> that an older preview stored is never read, and the settings file keeps it.
/// </summary>
[TestClass]
public class EditorThemeServiceTests
{
	private static Color SurfaceOf(AppThemeService themes, string id)
	{
		ArgbColor color = themes.GetEditorColors(themes.Catalog.Find(id)!)!["EditorSurfaceBackground"];

		return Color.FromArgb(color.A, color.R, color.G, color.B);
	}

	private static Color AppliedSurface()
		=> ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground]).Color;

	[TestMethod]
	public void TheEditorColours_FollowTheWindowTheme_InTheOneSwapOfTheTheme_AndNothingIsWrittenToTheApplicationResources() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		var editors = studio.Services.GetRequiredService<EditorThemeService>();
		var changes = new List<NotifyCollectionChangedAction>();
		var notifier = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;
		var raised = 0;

		void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
			=> changes.Add(e.Action);

		editors.Changed += (_, _) => raised++;

		try
		{
			notifier.CollectionChanged += OnCollectionChanged;

			themes.Preview(BuiltInThemes.Light.Id);

			CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes, "One swap of the palette, with the editor colours in it.");
			Assert.AreEqual(1, raised, "The views are told once, after the swap.");
			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Light.Id), AppliedSurface(), "The editors take the colours of the window theme.");
			Assert.AreSame(themes.GetCodeTheme(themes.Catalog.Find(BuiltInThemes.Light.Id)!), editors.CodeTheme);
			Assert.IsFalse(Application.Current.Resources.Keys.Cast<object>().Contains(EditorResourceKeys.EditorSurfaceBackground), "Nothing is written to the resources of the application itself.");

			changes.Clear();
			themes.Preview(BuiltInThemes.Black.Id);

			CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes);
			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Black.Id), AppliedSurface());
		}
		finally
		{
			notifier.CollectionChanged -= OnCollectionChanged;
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void AnEditorThemeOfAnOlderPreview_IsNeverRead_AndAWriteOfAnotherSettingKeepsItInTheFile() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		themes.ApplyStored();

		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			_ = Directory.CreateDirectory(studio.UserFolder);
			File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), """{ "editor.theme": "tombide.monokai" }""");
		});

		var editors = studio.Services.GetRequiredService<EditorThemeService>();

		// The theme of the window wins: its code colors are on, not Monokai's.
		Assert.AreNotEqual("tombide.monokai", themes.Current.Id);
		Assert.AreSame(themes.GetCodeTheme(themes.Current), editors.CodeTheme);
		Assert.AreEqual(SurfaceOf(themes, themes.Current.Id), AppliedSurface());
		Assert.AreNotEqual(SurfaceOf(themes, "tombide.monokai"), AppliedSurface());

		_ = await studio.Services.GetRequiredService<ISettings>().SetValueAsync(EditorSettings.FontSize, 22.0);

		string text = File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json"));

		StringAssert.Contains(text, "editor.theme", "The store keeps a value that nothing declares.");
		StringAssert.Contains(text, "tombide.monokai");
	});

	[TestMethod]
	public void WhenTheStudioStops_TheEditorColoursLeaveTheTheme_WithOneSwapOfTheTheme() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;
		var changes = new List<NotifyCollectionChangedAction>();
		var notifier = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;
		object? before;

		void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
			=> changes.Add(e.Action);

		await using (StudioHarness studio = await StudioHarness.StartAsync())
		{
			before = Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground];

			notifier.CollectionChanged += OnCollectionChanged;
		}

		try
		{
			CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes, "The contributors of the studio leave with one swap.");
			Assert.AreNotSame(before, Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground]);
		}
		finally
		{
			notifier.CollectionChanged -= OnCollectionChanged;
			themes.ApplyStored();
		}
	});
}
