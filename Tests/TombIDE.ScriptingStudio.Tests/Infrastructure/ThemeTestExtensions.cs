using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.ColorThemes;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// Helpers for the tests that show a theme (F43: one theme colors the window, the editors and the code) and wait for the editors to carry its code colors.
/// </summary>
internal static class ThemeTestExtensions
{
	/// <summary>
	/// Previews a theme of the catalog (nothing is stored) and waits until the editors of the studio carry its code theme. A test that calls this shows the stored
	/// theme again at its end with <see cref="AppThemeService.ApplyStored"/>.
	/// </summary>
	/// <param name="studio">The studio.</param>
	/// <param name="id">The id of a catalog theme, or empty for the stored theme.</param>
	public static async Task ShowThemeAsync(this StudioHarness studio, string id)
	{
		var editors = studio.Services.GetRequiredService<EditorThemeService>();
		var themes = studio.Services.GetRequiredService<AppThemeService>();

		if (id.Length == 0)
			themes.ApplyStored();
		else
			themes.Preview(id);

		ColorTheme? expected = themes.GetCodeTheme(themes.Current);

		await WpfTestHost.WaitUntilAsync(() => ReferenceEquals(editors.CodeTheme, expected), "the code colors " + (id.Length == 0 ? "of the stored theme" : "of " + id) + " are on");
	}
}
