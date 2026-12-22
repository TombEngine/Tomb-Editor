using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Agent;

/// <summary>
/// Runs the commands of an agent in a command host of their own and reads their answers, for the tests of the contributors of the shell.
/// </summary>
internal sealed class AgentCommandRunner : IDisposable
{
	private readonly CommandHost _host = new();

	public AgentCommandRunner(params ICommandContributor[] contributors)
	{
		foreach (ICommandContributor contributor in contributors)
			_ = _host.Register(contributor);
	}

	public Task<CommandRunResult> RunAsync<TArguments>(string id, TArguments arguments)
		=> _host.RunAsync(CommandRunRequest.Create(id, arguments));

	/// <summary>Runs a command that must succeed and reads its answer.</summary>
	public async Task<T> ReadAsync<T>(string id, object arguments, CancellationToken cancellationToken = default)
	{
		CommandRunResult result = await _host.RunAsync(CommandRunRequest.Create(id, arguments), cancellationToken: cancellationToken);

		return result.ReadValue<T>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
	}

	/// <summary>Runs a command that must be refused and gives the reason.</summary>
	public async Task<string> RefusedAsync(string id, object arguments)
	{
		CommandRunResult result = await _host.RunAsync(CommandRunRequest.Create(id, arguments));

		Assert.AreNotEqual(CommandRunOutcome.Completed, result.Outcome, "The command must be refused.");

		return result.Message ?? string.Empty;
	}

	public void Dispose()
		=> _host.Dispose();
}
