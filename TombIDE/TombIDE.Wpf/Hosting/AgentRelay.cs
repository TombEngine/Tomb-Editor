using Nickelony.Toolkit.Commands.Mcp;
using TombIDE.Core.Hosting;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The relay mode of the agent bridge (plan step 4.8): started with <see cref="CommandLineOptions.AgentRelaySwitch"/>, the executable connects the standard input and output of
/// the agent that started it to the bridge of the running TombIDE and creates no window.
/// </summary>
/// <remarks>
/// <para>
/// Keep this class, and the check in <c>Program.Main</c>, free of UI types: the runtime loads the types that a method names when it compiles the method, so anything WPF here
/// (or in <c>Main</c>) would load the UI libraries before the relay connects. A test starts the real executable and looks at what it has loaded.
/// </para>
/// <para>
/// The bridge itself is off by default: the user turns it on in Options, Agent bridge, and the studio of a running IDE serves it (step 8.1). A relay started while it is off finds
/// nobody listening, exits with code 1 after a few seconds and says so on standard error.
/// </para>
/// </remarks>
internal static class AgentRelay
{
	/// <summary>
	/// Runs the relay until the agent closes its input.
	/// </summary>
	/// <returns><c>0</c> when the agent closed its input; <c>1</c> when the bridge could not be reached.</returns>
	/// <remarks>
	/// The entry point of a WPF host is a synchronous STA method, so it blocks on the relay; no synchronization context exists yet and no window either, so nothing can deadlock.
	/// </remarks>
	public static int Run()
		=> CommandMcpRelay.RunAsync(AgentBridgeOptions.DefaultName).GetAwaiter().GetResult();
}
