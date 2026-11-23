using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text.Json;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.TRX;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.Trx;

/// <summary>
/// The studio's module for TRX (plan 2.5, T17, T26, T33): the JSON5 game flow files of the TR1X, TR2X and TR3X engines.
/// </summary>
/// <remarks>
/// <para>
/// The language needs no host: it has no server and no project-wide analysis. The module registers the settings page (the comma closers of typed brackets), applies
/// them to the TRX editors, and completes the options of its bindings with the engine version of the project, because the removed-keyword diagnostics depend on it
/// and the bundled profile cannot carry a version that is per project. A binding whose profile names a version keeps it. There is no builder: the engine reads the
/// files as they are, and a build has nothing to do for TRX. Level registration is the TRX script integration (<c>trx</c>) of the profile.
/// </para>
/// </remarks>
internal sealed class TrxModule(IServiceProvider services) : IStudioLanguageModule
{
	private const string EngineVersionOption = "engineVersion";

	/// <inheritdoc/>
	public ScriptLanguageId LanguageId => TrxLanguage.LanguageId;

	/// <inheritdoc/>
	public IScriptLanguage Language { get; } = new TrxLanguage();

	/// <inheritdoc/>
	public JsonElement? AdjustOptions(LanguageBinding binding, ScriptWorkspace workspace)
	{
		if (workspace.EngineVersion is not { } version)
			return binding.Options;

		var options = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

		if (binding.Options is { ValueKind: JsonValueKind.Object } given)
		{
			foreach (JsonProperty property in given.EnumerateObject())
				options[property.Name] = property.Value.Clone();
		}
		else if (binding.Options is { ValueKind: not JsonValueKind.Null })
		{
			// Options that are no object are the language's to refuse.
			return binding.Options;
		}

		// The version of the profile wins: a profile that names one means it.
		if (!options.ContainsKey(EngineVersionOption))
			options[EngineVersionOption] = JsonSerializer.SerializeToElement(version.ToString());

		return JsonSerializer.SerializeToElement(options);
	}

	/// <inheritdoc/>
	public IDisposable Register(StudioModuleContext context)
	{
		var registrations = new DisposableList();

		_ = registrations.Add(context.Settings.Register(TrxSettings.All));
		_ = registrations.Add(new TrxAutoAddCommas(services.GetRequiredService<DocumentSession>(), services.GetRequiredService<ISettings>()));

		return registrations;
	}

	/// <inheritdoc/>
	public IDisposable Activate(ActiveBinding binding)
		=> new DisposableList();
}
