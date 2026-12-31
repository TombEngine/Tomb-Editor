using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Binds a language to a folder of the script folder and to the files in it that the language owns.
/// </summary>
/// <remarks>
/// The identity of a binding is its language plus its root folder (<see cref="BindingKey"/>), so one language can be
/// bound more than once, for example two Lua bindings with different roots. Record equality of this type is not that
/// identity: it compares the glob lists by reference, so use <see cref="Key"/> to key features and settings. A binding
/// carries no builder, no catalog and no engine knowledge.
/// </remarks>
/// <param name="Language">The language of the binding.</param>
/// <param name="RootFolder">
/// The folder of the binding, relative to the script folder, for example <c>.</c> or <c>Scripts</c>. It must not be rooted
/// or contain a <c>..</c> segment (<see cref="BindingRoot"/>).
/// </param>
/// <param name="Include">
/// Globs, relative to <paramref name="RootFolder"/>, of the files the language owns, for example <c>*.txt</c> or
/// <c>Includes/**/*.txt</c>.
/// </param>
/// <param name="Exclude">Globs, relative to <paramref name="RootFolder"/>, of files that stay out, for example <c>Engine/**</c>.</param>
/// <param name="Options">The options of the language; the language types and validates them (its <c>ParseOptions</c> method).</param>
public sealed record LanguageBinding(
	ScriptLanguageId Language,
	string RootFolder,
	IReadOnlyList<string> Include,
	IReadOnlyList<string> Exclude,
	JsonElement? Options = null)
{
	/// <summary>
	/// Gets the identity of the binding: its language plus its normalized root folder.
	/// </summary>
	/// <exception cref="ArgumentException">The root folder is rooted or has a <c>..</c> segment.</exception>
	public BindingKey Key => BindingKey.Create(this);
}
