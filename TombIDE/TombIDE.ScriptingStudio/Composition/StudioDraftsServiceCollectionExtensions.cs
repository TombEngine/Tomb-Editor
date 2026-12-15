using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The drafts slice of the composition root: what the studio keeps of the text the user has not saved (plan T36).
/// </summary>
public static class StudioDraftsServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the drafts for crash recovery (always on, restored silently when the project opens) and the autosaver (behind a
	/// setting, off by default), with the options that name their folder and delays.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the documents, settings and project state slices, and is composed after the workbench slice: the startup steps run in registration
	/// order, and the drafts are restored after the session of the project (the saved tabs are open and arranged). The options are
	/// <see cref="StudioDocumentOptions.Default"/> unless a <see cref="StudioDocumentOptions"/> is registered first.
	/// </remarks>
	public static IServiceCollection AddStudioDrafts(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.TryAddSingleton(StudioDocumentOptions.Default);

		services.AddScoped<DocumentDraftService>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<DocumentDraftService>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<DocumentDraftService>());

		services.AddScoped<DocumentAutosaveService>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<DocumentAutosaveService>());

		return services;
	}
}
