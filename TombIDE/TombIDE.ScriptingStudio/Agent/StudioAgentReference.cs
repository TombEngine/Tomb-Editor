using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.Editor.Context;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Runtime.CompilerServices;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The command reference of the Scripting Studio bridge of TombIDE for agents (<c>docs/agents/tombide-commands.md</c>): the commands that an agent can reach, made without a studio, so it is made
/// wherever .NET runs.
/// </summary>
/// <remarks>
/// The commands are those that the startup steps of <see cref="Composition.StudioAgentServiceCollectionExtensions.AddStudioAgentBridge"/> register. No command of the reference runs: the steps have no
/// services. A listed command that the catalog lacks fails <see cref="Create"/>.
/// </remarks>
public static class StudioAgentReference
{
	/// <summary>
	/// Creates the reference.
	/// </summary>
	/// <returns>The reference, with every listed command.</returns>
	/// <exception cref="InvalidOperationException">The catalog lacks a listed command.</exception>
	public static AgentToolReference Create()
	{
		using var host = new CommandHost();

		using var context = new EditorContextService(DescribeOnlyService.For<IUiDispatcher>());

		_ = host.Register("studio.agent", AgentCommandDescriptors.Create(context, CreateHooks(), new DocumentIdentityPolicy(), Path.GetFullPath("Script"), static (_, _) => throw Refusal(), static (_, _, _) => throw Refusal()));
		_ = host.Register("studio.agent.files", WithoutServices<AgentFileCommands>().CreateCommands());
		_ = host.Register("studio.agent.check", [WithoutServices<AgentCheckCommand>().CreateCommand()]);
		_ = host.Register("studio.agent.api", WithoutServices<AgentApiCommands>().CreateCommands());

		return new AgentToolReference(AgentTools.TombIde, StudioAgentDefinition.Instructions, StudioAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors])
			.RequireEvery(StudioAgentDefinition.CommandIds);
	}

	// A step keeps its services to run its commands and reads none of them while it makes the descriptors. Its constructor is not called, because the call names DocumentSession, whose type holds views
	// of the editor and cannot be loaded where no WPF is.
	private static T WithoutServices<T>()
		where T : class, IStudioStartupStep
		=> (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

	// The library leaves out a command whose hook is missing, so the hooks are those that AgentCommands gives.
	private static EditorCommandHooks CreateHooks()
		=> new()
		{
			OpenDocumentAsync = static (_, _) => throw Refusal(),
			ReadTextAsync = static (_, _) => throw Refusal(),
			GetDocumentVersionAsync = static (_, _) => throw Refusal(),
			GetDiagnosticsAsync = static (_, _) => throw Refusal(),
			GetWorkspaceDiagnosticsAsync = static _ => throw Refusal(),
			ReviewChangeAsync = static (_, _) => throw Refusal()
		};

	private static NotSupportedException Refusal()
		=> new("The commands of the reference are described and never run.");
}
