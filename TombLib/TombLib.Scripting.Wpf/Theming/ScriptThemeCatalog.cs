using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// The editor colour themes the user can pick from: the bundled themes, then the themes of the user's folder, and the files that
/// could not be used. A catalog never changes; a new read makes a new one.
/// </summary>
public sealed class ScriptThemeCatalog
{
	private readonly string? _darkDefaultId;
	private readonly string? _lightDefaultId;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptThemeCatalog"/> class.
	/// </summary>
	/// <param name="themes">The themes, in the order the list shows them within each origin.</param>
	/// <param name="issues">The files that could not be used.</param>
	/// <param name="darkDefaultId">The identity of the theme for a dark application theme, or <see langword="null"/> for the first dark theme.</param>
	/// <param name="lightDefaultId">The identity of the theme for a light application theme, or <see langword="null"/> for the first light theme.</param>
	public ScriptThemeCatalog(IReadOnlyList<ScriptTheme> themes, IReadOnlyList<ScriptThemeIssue> issues, string? darkDefaultId, string? lightDefaultId)
	{
		Themes = themes;
		Issues = issues;

		_darkDefaultId = darkDefaultId;
		_lightDefaultId = lightDefaultId;
	}

	/// <summary>
	/// Reads the bundled themes, which the application ships in <c>Configs/Themes</c>, into a catalog.
	/// </summary>
	/// <param name="resources">Locates the content folders of the application.</param>
	/// <param name="logger">Receives a warning for each theme that cannot be read.</param>
	/// <returns>The catalog; a theme that fails to read is logged, listed in <see cref="Issues"/> and left out, never fatal.</returns>
	public static ScriptThemeCatalog LoadBundled(IScriptResourceLocator resources, ILogger? logger = null)
	{
		ScriptThemeLoader.BundledThemes bundled = ScriptThemeLoader.ReadBundled(resources.GetPath(ScriptResourceArea.Configs, "Themes"), logger);

		return new ScriptThemeCatalog(bundled.Themes, bundled.Issues, bundled.DarkDefaultId, bundled.LightDefaultId);
	}

	/// <summary>
	/// Gets the catalog that has nothing in it.
	/// </summary>
	public static ScriptThemeCatalog Empty { get; } = new([], [], null, null);

	/// <summary>
	/// Gets the themes, the bundled ones first in the order of the manifest, then the user's, ordered by origin and label.
	/// </summary>
	public IReadOnlyList<ScriptTheme> Themes { get; }

	/// <summary>
	/// Gets the files that could not be used, each with its place of fault, for the options page to show.
	/// </summary>
	public IReadOnlyList<ScriptThemeIssue> Issues { get; }

	/// <summary>
	/// Finds a theme by its identity.
	/// </summary>
	/// <param name="id">The identity, as the settings store it; compared without regard to case.</param>
	/// <returns>The theme, or <see langword="null"/> when the catalog has none with that identity (a theme file that was removed).</returns>
	public ScriptTheme? Find(string? id)
		=> id is null ? null : Themes.FirstOrDefault(theme => string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// Gets the theme that colours the editor until the user picks one: the dark default for a dark application theme (the DarkUI Dark,
	/// Black and Classic themes), the light default for a light one.
	/// </summary>
	/// <param name="darkApplicationTheme">Whether the application theme has a dark background.</param>
	/// <returns>
	/// The default theme; when the manifest's default is missing, the first theme of that brightness, then any theme;
	/// <see langword="null"/> only when the catalog is empty.
	/// </returns>
	public ScriptTheme? GetDefault(bool darkApplicationTheme)
	{
		if (Find(darkApplicationTheme ? _darkDefaultId : _lightDefaultId) is { } named)
			return named;

		return Themes.FirstOrDefault(theme => ScriptThemeKinds.IsDark(theme.Kind) == darkApplicationTheme) ?? Themes.FirstOrDefault();
	}
}
