using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.UserPipes;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// Connects to the pipe of a running agent bridge by the name of the bridge, the way the relay of the library does, for a relay that chooses the bridge while it runs.
/// </summary>
/// <remarks>
/// The library derives the pipe of a bridge from its name and keeps the prefix of that derivation internal, and its relay connects only once, at its start, over the standard
/// streams of the process. This class repeats the derivation; the tests of the relay connect to a real bridge of the library through it, so a change of the prefix fails them.
/// </remarks>
internal static class AgentBridgePipe
{
    // The prefix that Nickelony.Toolkit.Commands.Mcp gives the pipe of a bridge.
    private const string PipePrefix = "nmcp";

    /// <summary>Connects to a bridge and checks that the process that serves it is one the current user trusts.</summary>
    /// <param name="bridge">The name of the bridge.</param>
    /// <param name="timeout">How long to wait for the bridge to accept the connection.</param>
    /// <param name="cancellationToken">A token that cancels the wait.</param>
    /// <returns>The connected pipe, which the caller disposes.</returns>
    /// <exception cref="ArgumentException">The name is not a valid bridge name.</exception>
    /// <exception cref="TimeoutException">Nobody accepted the connection in time: the bridge is off, or every connection is in use.</exception>
    /// <exception cref="UnauthorizedAccessException">The pipe is not open to the current user, or a process of lower integrity serves it.</exception>
    /// <exception cref="IOException">The bridge closed the connection at once.</exception>
    public static async Task<Stream> ConnectAsync(string bridge, TimeSpan timeout, CancellationToken cancellationToken)
    {
        NamedPipeClientStream pipe = UserPipeOperations.CreateClient(UserPipeOperations.PipeName(PipePrefix, bridge));

        try
        {
            await pipe.ConnectAsync((int)timeout.TotalMilliseconds, cancellationToken).ConfigureAwait(false);

            UserPipeOperations.VerifyServer(pipe);

            return pipe;
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }
}
