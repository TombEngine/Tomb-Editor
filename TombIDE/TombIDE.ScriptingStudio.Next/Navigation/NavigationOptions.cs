using Nickelony.CodeKit.Documents.Views.Layout;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// How a jump shows its target.
/// </summary>
/// <param name="Preview">Whether the tab is a preview tab, which the next preview replaces (a result the user is looking through).</param>
/// <param name="Activate">Whether the tab becomes the active one and takes the focus.</param>
/// <param name="Group">The editor group that gets the tab, or <see langword="null"/> for the active group.</param>
public sealed record NavigationOptions(bool Preview = false, bool Activate = true, EditorGroup? Group = null)
{
	/// <summary>Gets the options of an ordinary jump: a permanent tab in the active group, activated.</summary>
	public static NavigationOptions Default { get; } = new();
}
