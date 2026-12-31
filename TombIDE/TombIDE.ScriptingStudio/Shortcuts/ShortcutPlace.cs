namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// Where the keys of a command work, as the Where column of the shortcut table shows it.
/// </summary>
/// <remarks>
/// The window has two areas: the Scripting Studio, and the rest of TombIDE around it. Inside the Studio the Studio has every key first, and a key that it lets through reaches the
/// commands of TombIDE that work everywhere (<see cref="Everywhere"/>), so a key of the Studio and a key of such a command share the Studio by turns rather than clash.
/// </remarks>
public enum ShortcutPlace
{
	/// <summary>Anywhere in the window; inside the Scripting Studio only when the Studio lets the key through.</summary>
	Everywhere,

	/// <summary>In TombIDE outside the Scripting Studio.</summary>
	Shell,

	/// <summary>Anywhere in the Scripting Studio.</summary>
	Studio,

	/// <summary>Only while a script editor has the keyboard focus.</summary>
	ScriptEditor
}

/// <summary>
/// The rules of the places of the shortcut table.
/// </summary>
public static class ShortcutPlaces
{
	/// <summary>
	/// Tells whether the keys of commands in two places can meet: both places reach one area of the window.
	/// </summary>
	/// <param name="first">The place of one command.</param>
	/// <param name="second">The place of the other command.</param>
	/// <returns><see langword="true"/> when one key press could reach both commands.</returns>
	public static bool Overlap(ShortcutPlace first, ShortcutPlace second)
		=> (AreasOf(first) & AreasOf(second)) != 0;

	/// <summary>
	/// Tells whether a command in a place is inside the Scripting Studio, whose keys come first there.
	/// </summary>
	/// <param name="place">The place.</param>
	/// <returns><see langword="true"/> for <see cref="ShortcutPlace.Studio"/> and <see cref="ShortcutPlace.ScriptEditor"/>.</returns>
	public static bool IsInStudio(ShortcutPlace place)
		=> place is ShortcutPlace.Studio or ShortcutPlace.ScriptEditor;

	// One bit for each area of the window: 1 is TombIDE outside the Studio, 2 the Studio.
	private static int AreasOf(ShortcutPlace place) => place switch
	{
		ShortcutPlace.Everywhere => 3,
		ShortcutPlace.Shell => 1,
		_ => 2
	};
}
