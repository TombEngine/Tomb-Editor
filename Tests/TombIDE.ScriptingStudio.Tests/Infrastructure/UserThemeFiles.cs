using System.IO;
using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// Theme files that a test drops into the themes folder of the shared test host, which the theme service reads again at once. Dispose it to remove the files, so the next
/// test sees the catalog of the host as it was.
/// </summary>
internal sealed class UserThemeFiles : IDisposable
{
	private readonly AppThemeService _themes = WpfTestHost.Themes;
	private readonly List<string> _files = [];

	/// <summary>
	/// Writes a theme file and reads the catalog again.
	/// </summary>
	/// <param name="fileName">The name of the file below the themes folder.</param>
	/// <param name="text">The text of the file.</param>
	public void Add(string fileName, string text)
	{
		_ = Directory.CreateDirectory(_themes.UserFolder);

		string path = Path.Combine(_themes.UserFolder, fileName);

		File.WriteAllText(path, text);
		_files.Add(path);
		_themes.Reload();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (string path in _files)
			File.Delete(path);

		_files.Clear();
		_themes.Reload();
	}
}
