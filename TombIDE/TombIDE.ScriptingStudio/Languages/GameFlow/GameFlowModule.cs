using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Languages.GameFlow;

/// <summary>
/// The studio's module for GameFlow (plan 2.5, T17, T33): the <c>Script.txt</c> of the TR2 and TR3 engines.
/// </summary>
/// <remarks>
/// <para>
/// The language needs no host: it has no server and no project-wide analysis, so activating a binding creates nothing and the features of a document are the
/// providers of the language library (completion, hover, definition, diagnostics, folding and the document symbols). The module registers the settings page
/// (whether the compiler window waits for the user), and the Help commands that open the manuals (no key declarations: a command of a module that a project does not activate must not sit unregistered in the key catalog). The build is the generic Build command
/// over the builder of the profile (<c>gameFlow2</c> or <c>gameFlow3</c>; the version gate of the TR3 compiler is in the builder, which reads the product version
/// of the engine executable), and there is no build on save, because the compilers are external programs.
/// </para>
/// </remarks>
internal sealed class GameFlowModule(IServiceProvider services) : IStudioLanguageModule
{
	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => GameFlowIds.Language;

	/// <inheritdoc/>
	public IScriptLanguage Language { get; } = new GameFlowLanguage();

	/// <inheritdoc/>
	public IDisposable Register(StudioModuleContext context)
	{
		var registrations = new DisposableList();

		_ = registrations.Add(context.Settings.Register(GameFlowSettings.All));
		_ = registrations.Add(context.Commands.Register("studio.gameFlow", ActivatorUtilities.CreateInstance<GameFlowCommands>(services).Create()));

		return registrations;
	}

	/// <inheritdoc/>
	public IDisposable Activate(ActiveBinding binding)
		=> new DisposableList();
}
