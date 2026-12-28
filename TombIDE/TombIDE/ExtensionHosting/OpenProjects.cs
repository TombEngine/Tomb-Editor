using TombIDE.Extensions;
using TombIDE.Presentation.Shell;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Tells the extensions about the project in front.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
public sealed class OpenProject(ShellViewModel shell) : IOpenProject
{
	/// <inheritdoc/>
	public string? FileName => shell.ActiveSession?.ProjectFile;
}
