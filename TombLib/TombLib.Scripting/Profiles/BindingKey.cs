using System;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// The identity of a language binding: its language plus its normalized root folder.
/// </summary>
/// <remarks>
/// <para>
/// Features, language servers and settings are kept per binding, so they key on this value and never on the
/// <see cref="LanguageBinding"/> record. Record equality of a binding compares the glob lists by reference, so the same
/// binding read twice is not equal; two bindings of the same language with the same root are the same binding for the
/// purposes of identity, whatever their globs.
/// </para>
/// <para>
/// The root is the normalized relative root of <see cref="BindingRoot.Normalize"/> and compares ignoring case (the
/// scripts of a project travel between platforms). Create keys with <see cref="Create"/>; a default value has no language.
/// </para>
/// </remarks>
/// <param name="Language">The language of the binding.</param>
/// <param name="Root">The normalized root folder, relative to the script folder, written with slashes; empty for the script folder itself.</param>
public readonly record struct BindingKey(ScriptLanguageId Language, string Root)
{
	/// <summary>
	/// Gets the identity of a binding.
	/// </summary>
	/// <param name="binding">The binding.</param>
	/// <returns>The key made of the language and the normalized root of <paramref name="binding"/>.</returns>
	/// <exception cref="ArgumentException">The root of <paramref name="binding"/> is rooted or has a <c>..</c> segment.</exception>
	public static BindingKey Create(LanguageBinding binding)
		=> new(binding.Language, BindingRoot.Normalize(binding.RootFolder));

	/// <inheritdoc/>
	public bool Equals(BindingKey other)
		=> Equals(Language, other.Language) && string.Equals(Root, other.Root, StringComparison.OrdinalIgnoreCase);

	/// <inheritdoc/>
	public override int GetHashCode()
		=> HashCode.Combine(Language, string.GetHashCode(Root.AsSpan(), StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	public override string ToString()
		=> string.IsNullOrEmpty(Root) ? $"{Language}" : $"{Language}:{Root}";
}
