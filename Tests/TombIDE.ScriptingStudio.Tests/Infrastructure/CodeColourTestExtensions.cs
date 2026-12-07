using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.ColorThemes;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// Helpers for the tests that choose code colours for the editors (the setting <c>editor.theme</c>, R9 decision D9) and wait for them to be on.
/// </summary>
internal static class CodeColourTestExtensions
{
	/// <summary>Writes the code colours setting and waits until the editors of the studio carry the code theme of that theme.</summary>
	/// <param name="studio">The studio.</param>
	/// <param name="id">The id of a catalog theme, or empty for the code colours of the window theme.</param>
	public static async Task ChooseCodeColoursAsync(this StudioHarness studio, string id)
	{
		var themes = studio.Services.GetRequiredService<EditorThemeService>();
		var appThemes = studio.Services.GetRequiredService<AppThemeService>();

		_ = await studio.Services.GetRequiredService<ISettings>().SetAsync(StudioSettings.EditorTheme, id);

		ColorTheme? expected = id.Length == 0 ? appThemes.GetCodeTheme(appThemes.Current) : appThemes.GetCodeTheme(appThemes.Catalog.Find(id)!);

		await WpfTestHost.WaitUntilAsync(() => ReferenceEquals(themes.CodeTheme, expected), "the code colours " + (id.Length == 0 ? "of the window theme" : id) + " are on");
	}
}
