using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Workbench;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The options that the host registers before the settings and the workbench slices (the studio has no default places for its files), pointed at a folder of its own below the temporary folder.
/// </summary>
internal static class StudioTestOptions
{
	/// <summary>
	/// Registers <see cref="StudioSettingsOptions"/> and <see cref="StudioWorkbenchOptions"/> for a test that composes the whole studio and keeps nothing.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioTestOptions(this IServiceCollection services)
	{
		string folder = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"), "user");

		services.AddSingleton(new StudioSettingsOptions(Path.Combine(folder, "settings.json"), AccountSettingsFile: Path.Combine(folder, "account.json")));
		services.AddSingleton(new StudioWorkbenchOptions(Path.Combine(folder, "keys.json"), Path.Combine(folder, "layouts.json")));

		return services;
	}
}
