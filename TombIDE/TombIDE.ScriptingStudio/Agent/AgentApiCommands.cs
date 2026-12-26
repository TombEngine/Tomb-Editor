using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Reference;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The commands that serve the API reference of the scripts to an agent: the API stubs that the languages of the project read, which for a TombEngine project are the stubs of the
/// TombEngine Lua API that TombIDE generates into the <c>.API</c> folder from the API description of the engine version (<c>LuaApiBuilder</c>). A project-scoped slice that registers
/// its commands with the command host.
/// </summary>
/// <remarks>
/// <para>
/// The reference is what the language server checks the scripts against, so an agent writes against the API of the engine version of the project and not one it remembers. It is
/// read when it is asked for, so a regenerated folder (an engine update) is served at once. A library folder that is outside the script folder, or leads out of it through a link,
/// is not served: the configuration of a project that came from elsewhere cannot point an agent at other files.
/// </para>
/// <para>
/// The commands stand in for MCP resources, which the command bridge does not serve; they are queries, so they need no approval once the bridge runs.
/// </para>
/// </remarks>
internal sealed class AgentApiCommands(CommandHost host, LanguageBindingRegistry bindings, AgentDocumentWriter writer) : IStudioStartupStep, IDisposable
{
	/// <summary>The lines of a page of <c>api.read</c> when the agent names no limit.</summary>
	internal const int DefaultPageLines = 400;

	/// <summary>The declarations of <c>api.search</c> when the agent names no limit.</summary>
	internal const int DefaultMatches = 20;

	private const int MaxPageLines = 2000;
	private const int MaxMatches = 100;

	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.agent.api", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	/// <summary>
	/// Creates the commands; it reads none of the services, so the command reference makes them without a studio.
	/// </summary>
	/// <returns>The commands.</returns>
	internal IReadOnlyList<CommandDescriptor> CreateCommands()
		=> [CreateListCommand(), CreateReadCommand(), CreateSearchCommand()];

	private CommandDescriptor CreateListCommand()
		=> CommandDescriptor
			.Create<ApiListResult>(AgentCommandIds.ListApi, CommandKind.Query, (_, _) => Task.FromResult(List()))
			.WithTitle("List the API Reference")
			.WithCategory("Reference")
			.WithDescription(
				"Lists the modules of the API reference of the scripts: the API stubs that the language server checks the scripts against. For a TombEngine project they are the "
				+ "TombEngine Lua API of the engine version of the project (Objects, Flow, Logic, Sound, View and the others), with every function, class, enum and field and its "
				+ "documentation. Read them before writing a level script, so the script uses the real API. Refused for a project whose scripts read no API stubs.");

	private CommandDescriptor CreateReadCommand()
		=> CommandDescriptor
			.Create<ReadApiArguments, ApiPageResult>(AgentCommandIds.ReadApi, CommandKind.Query, (arguments, _, _) => Task.FromResult(Read(arguments)))
			.WithTitle("Read the API Reference")
			.WithCategory("Reference")
			.WithDescription($"Reads a page of a module of the API reference, at most {MaxPageLines} lines at a time; the answer says where the next page starts.");

	private CommandDescriptor CreateSearchCommand()
		=> CommandDescriptor
			.Create<SearchApiArguments, ApiSearchAnswer>(AgentCommandIds.SearchApi, CommandKind.Query, (arguments, _, _) => Task.FromResult(Search(arguments)))
			.WithTitle("Search the API Reference")
			.WithCategory("Reference")
			.WithDescription("Finds the declarations of the API reference that hold a text, each whole with its documentation, parameters and return values: the quick way to look up one function, class or enum.");

	private ApiListResult List()
	{
		(ApiReference reference, IReadOnlyList<string> folders) = Load();

		List<ApiModuleEntry> modules = [];

		foreach (ApiModule module in reference.Modules)
		{
			ApiPage first = Guard(() => ApiReference.Read(module, 0, 1));

			modules.Add(new ApiModuleEntry(module.Name, first.Text, first.TotalLines));
		}

		return new ApiListResult([.. folders.Select(writer.Relative)], modules);
	}

	private ApiPageResult Read(ReadApiArguments arguments)
	{
		if (arguments.StartLine < 0)
			throw new CommandInvalidArgumentsException("startLine must not be negative.");

		if (arguments.MaxLines is < 1 or > MaxPageLines)
			throw new CommandInvalidArgumentsException($"maxLines must be from 1 to {MaxPageLines}.");

		(ApiReference reference, _) = Load();
		ApiModule module = Find(reference, arguments.Module);
		ApiPage page = Guard(() => ApiReference.Read(module, arguments.StartLine, arguments.MaxLines));

		return new ApiPageResult(page.Module, page.Text, page.StartLine, page.LineCount, page.TotalLines, page.NextLine);
	}

	private ApiSearchAnswer Search(SearchApiArguments arguments)
	{
		if (string.IsNullOrWhiteSpace(arguments.Text))
			throw new CommandInvalidArgumentsException("The text to find is empty.");

		if (arguments.MaxMatches is < 1 or > MaxMatches)
			throw new CommandInvalidArgumentsException($"maxMatches must be from 1 to {MaxMatches}.");

		(ApiReference reference, _) = Load();
		ApiModule? module = string.IsNullOrWhiteSpace(arguments.Module) ? null : Find(reference, arguments.Module);
		ApiSearchResult result = Guard(() => reference.Search(arguments.Text.Trim(), module, arguments.MaxMatches));

		return new ApiSearchAnswer([.. result.Blocks.Select(static block => new ApiMatch(block.Module, block.Line, block.Text))], result.HasMore);
	}

	// The library folders of every binding, inside the script folder only, and the reference read from them.
	private (ApiReference Reference, IReadOnlyList<string> Folders) Load()
	{
		List<string> folders = [];

		foreach (ActiveBinding binding in bindings.Bindings)
		{
			foreach (string folder in binding.Module.GetLibraryFolders(binding))
			{
				if (ScriptFolderPaths.TryResolve(bindings.Workspace.ScriptFolder, folder, out string? inside) && Directory.Exists(inside) && !folders.Contains(inside, StringComparer.OrdinalIgnoreCase))
					folders.Add(inside);
			}
		}

		ApiReference reference = Guard(() => ApiReference.FromFolders(folders));

		if (reference.Modules.Count == 0)
		{
			throw new CommandUnavailableException(
				"The scripts of this project read no API stubs, so there is no API reference to serve. TombEngine projects have one: TombIDE generates the stubs of the Lua API of "
				+ "the engine into the .API folder of the script folder when the project is created, opened or updated.");
		}

		return (reference, folders);
	}

	private static ApiModule Find(ApiReference reference, string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			throw new CommandInvalidArgumentsException("Name the module, as api.list names it.");

		return reference.Find(name) ?? throw new CommandInvalidArgumentsException($"The API reference has no module {name}. The modules are: {string.Join(", ", reference.Modules.Select(static module => module.Name))}.");
	}

	private static T Guard<T>(Func<T> read)
	{
		try
		{
			return read();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The API reference could not be read: {exception.Message}", exception);
		}
	}
}
