using Microsoft.Extensions.Logging;
using System;
using TombLib.Scripting.Building;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Creates the builders of ClassicScript and decides which TRNG compiler builds.
/// </summary>
/// <remarks>
/// A TRNG engine profile names the <c>ngScripter</c> builder. The build-only option of the first release can swap it for the
/// old <c>ngCenter</c> builder, which cannot build on save. Diagnostics are not part of the choice: they come from NG_Scripter.NET
/// whichever compiler builds.
/// </remarks>
public sealed class ClassicScriptBuilderFactory
{
	private readonly Func<ClassicScriptBuildSettings> _getSettings;
	private readonly ILoggerFactory? _loggerFactory;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptBuilderFactory"/> class.
	/// </summary>
	/// <param name="getSettings">Gets the current build settings; it is read each time a builder is chosen or created.</param>
	/// <param name="loggerFactory">The logger factory, or <see langword="null"/> to log nothing.</param>
	public ClassicScriptBuilderFactory(Func<ClassicScriptBuildSettings> getSettings, ILoggerFactory? loggerFactory = null)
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
		=> profileBuilder == ClassicScriptIds.NgScripterBuilder && _getSettings().UseNgCenter
			? ClassicScriptIds.NgCenterBuilder
			: profileBuilder;

	/// <summary>
	/// Determines whether a builder can build on save.
	/// </summary>
	/// <param name="builder">The builder that runs.</param>
	/// <returns>
	/// <see langword="true"/> for the in-process NG_Scripter.NET builder; <see langword="false"/> for NG Center, which copies files
	/// and runs an external program, and for every other builder.
	/// </returns>
	public static bool SupportsBuildOnSave(ScriptBuilderId builder)
		=> builder == ClassicScriptIds.NgScripterBuilder;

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
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <returns>The builder, or <see langword="null"/> when this factory does not know <paramref name="profileBuilder"/>.</returns>
	public IScriptBuilder? Create(ScriptBuilderId profileBuilder, ScriptWorkspace workspace, ClassicScriptOptions? options = null)
	{
		ScriptBuilderId effective = GetEffectiveBuilderId(profileBuilder);

		if (effective == ClassicScriptIds.NgScripterBuilder)
			return new NgScripterBuilder(workspace, options, _loggerFactory?.CreateLogger<NgScripterBuilder>());

		if (effective == ClassicScriptIds.NgCenterBuilder)
			return new NgCenterBuilder(workspace, _getSettings().UseNewIncludeMethod, _loggerFactory?.CreateLogger<NgCenterBuilder>());

		if (effective == ClassicScriptIds.Tr4ScriptBuilder)
			return new Tr4ScriptBuilder(workspace, _loggerFactory?.CreateLogger<Tr4ScriptBuilder>());

		return null;
	}
}
