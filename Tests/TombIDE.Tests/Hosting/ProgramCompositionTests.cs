using Microsoft.Extensions.DependencyInjection;
using TombIDE.Agent;
using TombIDE.Core.Settings;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The container of the program, built with its own registrations and checks: a service that takes something nobody registered ends TombIDE with a message before its window exists.
/// </summary>
[TestClass]
public class ProgramCompositionTests
{
	[TestMethod]
	public void TheProgramGetsItsWindowAndTheServicesThatItStarts()
	{
		string folder = Directory.CreateTempSubdirectory("tombide-composition-").FullName;

		try
		{
			WpfTestHost.Run(() =>
			{
				var environment = new AppEnvironment(folder, Path.Combine(folder, "TombIDE.exe"), folder, folder, "test");
				ServiceProvider provider = WpfTestHost.CreateApplicationServices()
					.AddTombIde(environment, new IdeSettingsStore(folder))
					.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

				try
				{
					Assert.IsNotNull(provider.GetRequiredService<ShellViewModel>());
					Assert.IsNotNull(provider.GetRequiredService<ShellWindow>());
					Assert.IsNotNull(provider.GetRequiredService<ProjectAgentController>());
					Assert.IsNotNull(provider.GetRequiredService<HostAgentTools>());
					Assert.AreSame(
						provider.GetRequiredService<StudioContainers>().AgentSettings,
						provider.GetRequiredService<AgentToolController>().Settings,
						"Two stores over one file would write each other's changes away.");
				}
				finally
				{
					WpfTestHost.Await(provider.DisposeAsync().AsTask());
				}
			});
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
