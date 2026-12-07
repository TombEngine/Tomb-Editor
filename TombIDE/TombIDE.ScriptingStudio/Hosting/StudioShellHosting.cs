namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// How the host of the studios shows them, which decides what the window of a studio is made of: a studio of the new TombIDE lives in a window that has a quick pick and a navigation history of its
/// own (the title bar), so the studio makes no palette popup, no command center box and no Back and Forward. A studio of the old TombIDE, mounted into a WinForms tab, has neither and makes
/// all of them. The host registers it in the service container of each studio; a container without it is standalone.
/// </summary>
/// <param name="IsShellHosted">Whether the host provides the quick pick and the navigation history (<see cref="IScriptingStudioShellLink"/>).</param>
public sealed record StudioShellHosting(bool IsShellHosted)
{
	/// <summary>Gets the hosting of a studio that stands alone: it has its own palette popup, command center box and Back and Forward.</summary>
	public static StudioShellHosting Standalone { get; } = new(false);

	/// <summary>Gets the hosting of the studios of the new TombIDE shell.</summary>
	public static StudioShellHosting Shell { get; } = new(true);
}
