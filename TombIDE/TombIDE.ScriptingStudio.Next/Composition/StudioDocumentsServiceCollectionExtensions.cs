using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System;
using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The documents slice of the composition root: the document store, the editor layout and the editors of one opened project.
/// </summary>
public static class StudioDocumentsServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the document identity policy, the navigation history, the editor theme and the
	/// <c>DocumentSession</c> that owns the store, the coordinator, the layout and the tab closer.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the workspace slice (the editors locate their resources through it) and the workbench services (the message box of the close
	/// question). The session is disposed with the scope, after the window that shows its tabs.
	/// </remarks>
	public static IServiceCollection AddStudioDocuments(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		// One policy serves the store, the layout, the history and the editors, so the comparison of paths cannot drift between them.
		services.AddScoped<DocumentIdentityPolicy>();
		services.AddScoped(static provider => new NavigationHistory(new NavigationHistoryOptions { IdentityPolicy = provider.GetRequiredService<DocumentIdentityPolicy>() }));

		services.AddScoped<EditorThemeService>();
		services.AddScoped<DocumentCloseConfirmation>();
		services.AddScoped<DocumentSession>();

		return services;
	}
}
