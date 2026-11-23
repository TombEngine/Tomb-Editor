using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Engines.Languages;
using TombLib.Scripting.Languages;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The languages slice of the composition root: the built-in script languages with their labels.
/// </summary>
public static class StudioLanguagesServiceCollectionExtensions
{
	/// <summary>
	/// Registers the labels of the language libraries, filled from <see cref="ILocalizationService"/>, and the built-in languages built with them.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The ClassicScript language is created without its application host (the dispatcher and the open buffers), so its TRNG dialect has no
	/// project-wide diagnostics yet; the ClassicScript module of phase 6 supplies the host when the documents exist.
	/// </remarks>
	public static IServiceCollection AddStudioLanguages(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddSingleton(static provider => StudioLanguageLabels.CreateClassicScript(provider.GetRequiredService<ILocalizationService>()));

		services.AddSingleton<IReadOnlyList<IScriptLanguage>>(static provider =>
			BuiltInScriptLanguages.Create(classicScriptHost: null, provider.GetRequiredService<ClassicScriptLabels>()));

		return services;
	}
}
