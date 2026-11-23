#nullable enable

using System;

namespace TombIDE.Hosting;

/// <summary>
/// The temporary switch between the old and the new Scripting Studio (plan phase 5, T23). It goes away with the old studio.
/// </summary>
/// <remarks>
/// <para>
/// The environment variable <see cref="VariableName"/> picks the studio: <c>new</c> selects the new studio, anything else (or nothing) the old
/// one. A variable and not a setting, because <c>IDEConfiguration</c> lives in TombIDE.Shared, which gets nothing new (plan T27), and because
/// the switch is read before the configuration is.
/// </para>
/// <para>
/// Exactly one studio composition is registered: the registrations of the old studio subscribe IDE and messenger handlers, and two sets
/// would apply every automation twice.
/// </para>
/// </remarks>
internal static class StudioSwitch
{
	/// <summary>
	/// The name of the environment variable that selects the studio.
	/// </summary>
	public const string VariableName = "TOMBIDE_STUDIO";

	/// <summary>
	/// Gets whether the new studio is selected.
	/// </summary>
	public static bool UseNewStudio
		=> IsNew(Environment.GetEnvironmentVariable(VariableName));

	/// <summary>
	/// Decides from the value of the variable.
	/// </summary>
	/// <param name="value">The value of the environment variable, or <see langword="null"/> when it is not set.</param>
	/// <returns><see langword="true"/> when the value is <c>new</c> (ignoring case).</returns>
	public static bool IsNew(string? value)
		=> string.Equals(value?.Trim(), "new", StringComparison.OrdinalIgnoreCase);
}
