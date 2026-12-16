using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Building;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Building;

/// <summary>
/// Creates the builder that an engine profile names by identifier.
/// </summary>
/// <remarks>
/// The registry holds the built-in builders: <c>ngScripter</c>, <c>ngCenter</c> and <c>tr4Script</c> of IrisScript (through its builder
/// factory, which maps <c>ngScripter</c> to <c>ngCenter</c> while the NG Center option is set) and <c>gameFlow2</c> and <c>gameFlow3</c> of
/// GameFlow. A builder is created for a workspace, so the profile of the workspace decides nothing here but the identifier.
/// </remarks>
public sealed class ScriptBuilderRegistry
{
	private readonly IrisScriptBuilderFactory _irisScript;
	private readonly IrisScriptLanguage _irisScriptLanguage = new();
	private readonly ILoggerFactory? _loggerFactory;
	private readonly Func<bool> _getPauseGameFlowCompiler;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptBuilderRegistry"/> class.
	/// </summary>
	/// <param name="getIrisScriptSettings">
	/// Reads the IrisScript build options, including the NG Center option, each time a builder is chosen, so a change applies at once.
	/// </param>
	/// <param name="loggerFactory">The logger factory of the builders, or <see langword="null"/> to log nothing.</param>
	/// <param name="getPauseGameFlowCompiler">
	/// Reads each time a GameFlow builder is created whether the compiler window waits for the user when it finishes (the studio
	/// reads its GameFlow pause setting), so a change applies at once; <see langword="null"/> never pauses.
	/// </param>
	public ScriptBuilderRegistry(Func<IrisScriptBuildSettings> getIrisScriptSettings, ILoggerFactory? loggerFactory = null, Func<bool>? getPauseGameFlowCompiler = null)
	{
		_irisScript = new IrisScriptBuilderFactory(getIrisScriptSettings, loggerFactory);
		_loggerFactory = loggerFactory;
		_getPauseGameFlowCompiler = getPauseGameFlowCompiler ?? (() => false);
	}

	/// <summary>
	/// Gets the identifiers of the built-in builders, which an engine profile may name.
	/// </summary>
	public static IReadOnlyList<ScriptBuilderId> BuiltInIds { get; } =
	[
		IrisScriptIds.NgScripterBuilder,
		IrisScriptIds.NgCenterBuilder,
		IrisScriptIds.Tr4ScriptBuilder,
		GameFlowIds.GameFlow2Builder,
		GameFlowIds.GameFlow3Builder
	];

	/// <summary>
	/// Determines whether a builder is registered.
	/// </summary>
	/// <param name="builder">The identifier of the builder.</param>
	/// <returns><see langword="true"/> when <see cref="Create"/> can create it.</returns>
	public bool IsRegistered(ScriptBuilderId builder)
		=> BuiltInIds.Contains(builder);

	/// <summary>
	/// Determines whether a build on save may run the builder: only the in-process TRNG builder can.
	/// </summary>
	/// <param name="builder">The identifier of the builder as the profile names it.</param>
	/// <returns><see langword="true"/> when the builder may run on save.</returns>
	public bool CanBuildOnSave(ScriptBuilderId builder)
		=> _irisScript.CanBuildOnSave(builder);

	/// <summary>
	/// Creates the builder of an identifier for a workspace.
	/// </summary>
	/// <param name="builder">The identifier of the builder as the profile names it.</param>
	/// <param name="workspace">The workspace to build.</param>
	/// <returns>The builder, or <see langword="null"/> when no builder is registered under the identifier.</returns>
	public IScriptBuilder? Create(ScriptBuilderId builder, ScriptWorkspace workspace)
	{
		if (builder == GameFlowIds.GameFlow2Builder || builder == GameFlowIds.GameFlow3Builder)
			return new GameFlowBuilder(workspace, builder, _getPauseGameFlowCompiler(), _loggerFactory?.CreateLogger<GameFlowBuilder>());

		return _irisScript.Create(builder, workspace, FindIrisScriptOptions(workspace));
	}

	// The TRNG builder needs the dialect, constants file and main language of the IrisScript binding of the profile.
	private IrisScriptOptions? FindIrisScriptOptions(ScriptWorkspace workspace)
	{
		foreach (LanguageBinding binding in workspace.Profile.Languages)
		{
			if (binding.Language != IrisScriptIds.Language)
				continue;

			return _irisScriptLanguage.ParseOptions(binding.Options).Options as IrisScriptOptions;
		}

		return null;
	}
}
