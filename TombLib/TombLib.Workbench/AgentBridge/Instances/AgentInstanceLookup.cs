using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// Finds the running tool that has a file open, in the list of the running instances: a command that opens a file in another tool of the suite answers with the instance, which an
/// agent then selects with the relay of that tool.
/// </summary>
/// <param name="registry">The list of the running instances.</param>
/// <param name="readSwitch">Reads the master switch of a tool by its id (<see cref="SuiteAgentSettingsStore.ReadSwitch"/>).</param>
/// <param name="time">The clock of the wait.</param>
public sealed class AgentInstanceLookup(AgentInstanceRegistry registry, Func<string, AgentSwitchState> readSwitch, TimeProvider time)
{
    // The list is a folder of small files that another process writes, so it is read again now and then instead of watched.
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(500);

    /// <summary>Reads whether the agents of a tool are turned on; an instance of a tool whose agents are off is never in the list.</summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>What the settings of the suite say now.</returns>
    public AgentSwitchState ReadSwitch(string toolId)
        => readSwitch(toolId);

    /// <summary>Finds the instance of a tool that has a file open now.</summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <param name="document">The full path of the file.</param>
    /// <returns>The instance that started first, or <see langword="null"/> when none has the file open with its agent bridge on.</returns>
    public AgentInstance? Find(string toolId, string document)
    {
        try
        {
            return registry.List().FirstOrDefault(instance => instance.ToolId == toolId && instance.Document is { Length: > 0 } open && AgentFilePaths.AreSameFile(open, document));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The list is a guide: one that cannot be read now names no instance.
            return null;
        }
    }

    /// <summary>Waits until an instance of a tool has a file open.</summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <param name="document">The full path of the file.</param>
    /// <param name="timeout">The longest wait.</param>
    /// <param name="cancellationToken">A token that cancels the wait.</param>
    /// <returns>The instance, or <see langword="null"/> when none had the file open before the wait ended.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public async Task<AgentInstance?> WaitAsync(string toolId, string document, TimeSpan timeout, CancellationToken cancellationToken)
    {
        long started = time.GetTimestamp();

        while (true)
        {
            // Every entry is a file that is read and a process that is looked up, which is no work for the UI thread that waits.
            if (await Task.Run(() => Find(toolId, document), cancellationToken).ConfigureAwait(false) is { } instance)
                return instance;

            if (time.GetElapsedTime(started) >= timeout)
                return null;

            await Task.Delay(s_interval, time, cancellationToken).ConfigureAwait(false);
        }
    }
}
