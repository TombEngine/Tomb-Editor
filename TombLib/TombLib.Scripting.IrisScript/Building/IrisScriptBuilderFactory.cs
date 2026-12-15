using Microsoft.Extensions.Logging;
using System;
using TombLib.Scripting.Building;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Creates the builders of IrisScript and decides which TRNG compiler builds.
/// </summary>
/// <remarks>
/// A TRNG engine profile names the <c>ngScripter</c> builder and a TR4 profile the <c>tr4Script</c> builder; both compile in
/// process with IrisScript. The build-only option of the first release can swap the TRNG builder for the old <c>ngCenter</c>
/// builder, which cannot build on save. Diagnostics are not part of the choice: they come from IrisScript whichever compiler
/// builds.
/// </remarks>
public sealed class IrisScriptBuilderFactory
{
	private readonly Func<IrisScriptBuildSettings> _getSettings;
	private readonly ILoggerFactory? _loggerFactory;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptBuilderFactory"/> class.
	/// </summary>
	/// <param name="getSettings">Gets the current build settings; it is read each time a builder is chosen or created.</param>
	/// <param name="loggerFactory">The logger factory, or <see langword="null"/> to log nothing.</param>
	public IrisScriptBuilderFactory(Func<IrisScriptBuildSettings> getSettings, ILoggerFactory? loggerFactory = null)
	{
		_getSettings = getSettings;
		_loggerFactory = loggerFactory;
	}

	/// <summary>
	/// Gets the builder that runs for a builder of the engine profile, with the build-only option applied.
	/// </summary>
	/// <param name="profileBuilder">The builder named by the profile.</param>
	/// <returns><c>ngCenter</c> for <c>ngScripter</c> while the option selects NG Center; <paramref name="profileBuilder"/> otherwise.</returns>
	public ScriptBuilderId GetEffectiveBuilderId(ScriptBuilderId profileBuilder)
		=> profileBuilder == IrisScriptIds.NgScripterBuilder && _getSettings().UseNgCenter
			? IrisScriptIds.NgCenterBuilder
			: profileBuilder;

	/// <summary>
	/// Determines whether a builder can build on save.
	/// </summary>
	/// <param name="builder">The builder that runs.</param>
	/// <returns>
	/// <see langword="true"/> for the in-process IrisScript builders (TRNG and TR4); <see langword="false"/> for NG Center, which
	/// copies files and runs an external program, and for every other builder.
	/// </returns>
	public static bool SupportsBuildOnSave(ScriptBuilderId builder)
		=> builder == IrisScriptIds.NgScripterBuilder || builder == IrisScriptIds.Tr4ScriptBuilder;

	/// <summary>
	/// Determines whether a builder of the engine profile can build on save with the current settings.
	/// </summary>
	/// <param name="profileBuilder">The builder named by the profile.</param>
	/// <returns><see langword="true"/> unless the option selects NG Center for it.</returns>
	public bool CanBuildOnSave(ScriptBuilderId profileBuilder)
		=> SupportsBuildOnSave(GetEffectiveBuilderId(profileBuilder));

	/// <summary>
	/// Creates the builder for a builder of the engine profile.
	/// </summary>
	/// <param name="profileBuilder">The builder named by the profile.</param>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The builder, or <see langword="null"/> when this factory does not know <paramref name="profileBuilder"/>.</returns>
	public IScriptBuilder? Create(ScriptBuilderId profileBuilder, ScriptWorkspace workspace, IrisScriptOptions? options = null)
	{
		ScriptBuilderId effective = GetEffectiveBuilderId(profileBuilder);

		if (effective == IrisScriptIds.NgScripterBuilder)
			return new NgScripterBuilder(workspace, options, _loggerFactory?.CreateLogger<NgScripterBuilder>());

		if (effective == IrisScriptIds.NgCenterBuilder)
		{
			IrisScriptBuildSettings settings = _getSettings();

			return new NgCenterBuilder(workspace, settings.UseNewIncludeMethod, _loggerFactory?.CreateLogger<NgCenterBuilder>(), settings.DescribeNgCenterSetupProblem);
		}

		if (effective == IrisScriptIds.Tr4ScriptBuilder)
			return new Tr4ScriptBuilder(workspace, options, _loggerFactory?.CreateLogger<Tr4ScriptBuilder>());

		return null;
	}
}
