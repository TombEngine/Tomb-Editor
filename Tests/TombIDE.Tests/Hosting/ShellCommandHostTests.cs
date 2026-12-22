using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Hosting;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The command host of the shell as the program composes it: the commands of the menus and keys of the shell and the commands of an agent go into one catalog, which refuses two commands of
/// one id, so a shared id stops TombIDE at its start.
/// </summary>
[TestClass]
public class ShellCommandHostTests
{
	// Makes the command contributors that the composition registers without the window: the shell of the fakes, and a service that refuses every call for each interface they take. Making the
	// descriptors calls none of them.
	private sealed class DescribeOnlyServices(ShellParts parts) : IServiceProvider
	{
		public object? GetService(Type serviceType)
		{
			if (serviceType == typeof(ShellViewModel))
				return parts.Shell;

			if (serviceType == typeof(Localizer))
				return parts.Text;

			if (serviceType == typeof(TimeProvider))
				return TimeProvider.System;

			if (serviceType == typeof(NewProjectOptions))
				return new NewProjectOptions(string.Empty);

			if (serviceType == typeof(ProjectFolderService))
				return new ProjectFolderService(parts.Documents);

			if (serviceType == typeof(EngineStatusTracker))
				return parts.EngineStatus;

			if (serviceType == typeof(LevelEditorLauncher))
				return new LevelEditorLauncher(parts.LevelServices.Tools, parts.Starter);

			if (serviceType == typeof(AgentInstanceLookup))
				return new AgentInstanceLookup(new AgentInstanceRegistry(Path.Combine(parts.Workspace.Root, AgentInstanceRegistry.FolderName)), static _ => AgentSwitchState.Off, TimeProvider.System);

			if (serviceType.IsClass && typeof(ICommandContributor).IsAssignableFrom(serviceType))
				return ActivatorUtilities.CreateInstance(this, serviceType);

			// The questions of the container itself (IServiceProviderIsService) have no answer, and an optional service of a contributor (the keyboard focus of a page or of a studio) is left
			// out.
			return serviceType.IsInterface && serviceType.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) != true ? DescribeOnlyService.For(serviceType) : null;
		}
	}

	private sealed class NoStateNotifier : ICommandStateNotifier
	{
		public void RaiseCommandStateChanged(string? commandId = null) { }
	}

	private readonly List<string> _folders = [];

	[TestCleanup]
	public void DeleteFolders()
	{
		foreach (string folder in _folders.Where(Directory.Exists))
			Directory.Delete(folder, recursive: true);
	}

	// Registers the contributors in one host in the order of their registrations, as the host of the program does, and names the ids that a contributor shares with those before it.
	private static List<string> RegisterInOneHost(IEnumerable<ICommandContributor> contributors)
	{
		using var host = new CommandHost();
		var names = new List<string>();

		foreach (ICommandContributor contributor in contributors)
		{
			string[] shared = [.. host.Catalog.Descriptors.Select(static command => command.Id).Intersect(contributor.CreateCommands(new NoStateNotifier()).Select(static command => command.Id))];

			Assert.AreEqual(0, shared.Length, $"The commands of '{contributor.Contributor}' take ids that the catalog has already: {string.Join(", ", shared)}.");

			_ = host.Register(contributor);
			names.Add(contributor.Contributor);
		}

		Assert.IsTrue(names.Any(static name => name.StartsWith("agent.", StringComparison.Ordinal)), "The commands of an agent are in the host of the shell: " + string.Join(", ", names));

		return names;
	}

	private static IEnumerable<ICommandContributor> CreateContributors(IServiceCollection services, IServiceProvider provider)
	{
		foreach (ServiceDescriptor descriptor in services.Where(static descriptor => descriptor.ServiceType == typeof(ICommandContributor)))
		{
			yield return (ICommandContributor)(descriptor.ImplementationInstance
				?? descriptor.ImplementationFactory?.Invoke(provider)
				?? ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType ?? throw new AssertFailedException("A contributor without a type.")));
		}
	}

	// The commands of an agent as the program registers them, beside the commands of the menus and keys of the shell. It runs without WPF, so it runs wherever .NET does.
	[TestMethod]
	public void TheCommandsOfAnAgent_TakeNoIdOfTheMenusAndKeysOfTheShell()
	{
		using ShellParts parts = new();
		var provider = new DescribeOnlyServices(parts);
		var services = new ServiceCollection();

		_ = services.AddTombIdeAgent();

		_ = RegisterInOneHost([new ShellCommandContributor(parts.Shell, parts.Text), .. CreateContributors(services, provider)]);
	}

	// The whole composition of Program, so a contributor that any part of it adds is in the host too.
	[TestMethod]
	public void EveryCommandThatTheProgramRegisters_FitsIntoTheOneCommandHostOfTheShell()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-command-host-tests-" + Guid.NewGuid().ToString("N"));

		_folders.Add(folder);

		var environment = new AppEnvironment(Path.Combine(folder, "program"), Path.Combine(folder, "program", "TombIDE.exe"), Path.Combine(folder, "config"), null, "instance");
		var services = new ServiceCollection();

		_ = services.AddTombIdeCore(environment).AddTombIdeStudio(environment).AddTombIdeShell(environment).AddTombIdeAgent();

		using ShellParts parts = new();

		List<string> names = RegisterInOneHost(CreateContributors(services, new DescribeOnlyServices(parts)));

		CollectionAssert.Contains(names, "shell", "The commands of the menus and keys of the shell.");
	}
}
