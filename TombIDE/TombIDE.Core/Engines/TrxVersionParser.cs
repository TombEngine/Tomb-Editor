using System;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// Reads the version text of a TRX engine executable. The current releases write <c>TRX 1.12.3</c>. The older releases wrote their own numbering, with a
/// prefix of their own (<c>TR1X </c>) or with none, and they are mapped to a <c>0.x</c> version so that they compare lower than every current release.
/// </summary>
public static class TrxVersionParser
{
	/// <summary>The prefix of the version text of the current releases.</summary>
	public const string ModernPrefix = "TRX ";

	/// <summary>
	/// Parses a version text.
	/// </summary>
	/// <param name="text">The version text of the executable.</param>
	/// <param name="legacyPrefix">The prefix of the version text of the older releases (<c>TR1X </c>), or <see langword="null"/> when the older releases have none.</param>
	/// <returns>
	/// The version. A current release gives its version as it is; an older release gives <c>0.</c> and its version, with a fourth component dropped to make room.
	/// </returns>
	/// <exception cref="FormatException">The text has no version, or it is not a version.</exception>
	public static Version Parse(string text, string? legacyPrefix)
	{
		bool isLegacy = legacyPrefix is null
			? !text.StartsWith(ModernPrefix, StringComparison.Ordinal)
			: text.StartsWith(legacyPrefix, StringComparison.Ordinal);

		string prefix = isLegacy ? legacyPrefix ?? string.Empty : ModernPrefix;
		string number = (text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : text).Trim();

		if (number.Length == 0)
			throw new FormatException("The version text is empty after its prefix is removed.");

		if (!isLegacy)
			return Version.Parse(number);

		// The "0." takes the place of the first component, so a version of four components loses its last one.
		string[] parts = number.Split('.');

		return Version.Parse("0." + string.Join('.', parts.Take(3)));
	}
}
