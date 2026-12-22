using System;
using System.Collections.Generic;
using System.Text.Json;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// The studio's side of one script language: the language itself as the studio needs it, and what the studio adds around it, which is
/// custom editors, commands, a settings page, status segments, build hooks and automation.
/// </summary>
/// <remarks>
/// <para>
/// One module for each language, never for an engine: a module does not know which engine its binding belongs to, so no
/// <c>is LuaEditor</c> test and no game version appears in it. The studio activates a module for each <see cref="TombLib.Scripting.Profiles.LanguageBinding"/>
/// of the engine profile whose language it answers (<see cref="LanguageBindingRegistry"/>). A module is a scoped service: it lives as long as
/// the project is open, and every member runs on the UI thread.
/// </para>
/// <para>
/// A language that has no module is not active: the files of its bindings open as plain text.
/// </para>
/// </remarks>
internal interface IStudioLanguageModule
{
	/// <summary>
	/// Gets the language that this module serves.
	/// </summary>
	ScriptLanguageId LanguageId { get; }

	/// <summary>
	/// Gets the language of this project: the editor tooling for the file format, built with the application hosts that only the studio has
	/// (the dispatcher, the open buffers).
	/// </summary>
	IScriptLanguage Language { get; }

	/// <summary>
	/// Completes the options of a binding with what only the project knows, before the language parses them (the TRX engine version).
	/// </summary>
	/// <param name="binding">The binding of the profile.</param>
	/// <param name="workspace">The workspace of the project.</param>
	/// <returns>The options to parse: by default those of the binding.</returns>
	JsonElement? AdjustOptions(LanguageBinding binding, ScriptWorkspace workspace)
		=> binding.Options;

	/// <summary>
	/// Tells which files of a binding belong to a library of its workspace (API stubs that the user reads and never edits), such as the folders that the
	/// <c>.luarc.json</c> of a Lua project lists. The Problems list shows the diagnostics of such a file only while it is open in an editor, as LuaLS and VS Code do.
	/// </summary>
	/// <param name="binding">The binding.</param>
	/// <returns>A test of a full file path, or <see langword="null"/> when the binding has no library.</returns>
	Func<string, bool>? GetLibraryFilter(ActiveBinding binding)
		=> null;

	/// <summary>
	/// Lists the library folders of a binding: the folders of API stubs that the language reads and the user never edits, such as the folders that the <c>.luarc.json</c> of a
	/// Lua project lists. They are the API reference that the agent commands serve.
	/// </summary>
	/// <param name="binding">The binding.</param>
	/// <returns>The full paths of the folders; none when the binding has no library.</returns>
	IReadOnlyList<string> GetLibraryFolders(ActiveBinding binding)
		=> [];

	/// <summary>
	/// Registers what is shared by every binding of the language: commands, the settings page, custom editors. It runs once when the first
	/// binding of the language activates.
	/// </summary>
	/// <param name="context">What the module may register with.</param>
	/// <returns>The registrations; disposing it removes them again.</returns>
	IDisposable Register(StudioModuleContext context);

	/// <summary>
	/// Activates one binding: wires what belongs to this binding alone (the features of the binding, a server state segment, the first analysis).
	/// It runs once for each binding, after <see cref="Register"/>.
	/// </summary>
	/// <param name="binding">The binding that activates.</param>
	/// <returns>The wiring; disposing it removes it again, before the feature set of the binding is disposed.</returns>
	IDisposable Activate(ActiveBinding binding);
}
