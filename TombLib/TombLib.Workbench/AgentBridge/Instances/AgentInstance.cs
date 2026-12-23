using System;
using System.Diagnostics;
using System.Security.Cryptography;
using Nickelony.Toolkit.UserPipes;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// One running agent bridge of a tool of the suite, as the list of the running instances holds it: the relay of an agent reads it to tell two open windows of a tool apart and to
/// connect to the one the agent picks.
/// </summary>
/// <param name="Bridge">
/// The name of the bridge, which its pipe derives from and which identifies the instance: <see cref="CreateBridgeName"/> makes one for each bridge, so two windows of a tool,
/// or two projects that one TombIDE runs, serve two pipes.
/// </param>
/// <param name="ToolId">The id of the tool (<see cref="AgentTool.Id"/>), which picks the relay that can connect to it: the relay of a tool connects to the instances of that tool.</param>
/// <param name="ProcessId">The id of the process that serves the bridge.</param>
/// <param name="ProcessStartedUtc">When that process started, in UTC; with the process id it tells a running process from a later one that took over the same id.</param>
/// <param name="Document">The full path of the file or the project folder that the instance has open, or <see langword="null"/> when it has none or serves no single one.</param>
public sealed record AgentInstance(string Bridge, string ToolId, int ProcessId, DateTime ProcessStartedUtc, string? Document)
{
    // The key of a bridge name is base 36, the lowercase letters and the digits.
    private const string KeyCharacters = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const int KeyLength = 6;

    /// <summary>
    /// Makes the bridge name of a new instance of a tool: the id of the tool, a dot and a random key of six letters or digits. The key is random rather than the process id,
    /// because one process can run several bridges of one tool (TombIDE runs a studio for each open project), and a process id does not fit the name in every case.
    /// </summary>
    /// <param name="toolId">The id of the tool.</param>
    /// <returns>A name that the pipes of the user accept (<see cref="UserPipeOperations.ValidateName"/>).</returns>
    /// <exception cref="ArgumentException">The id of the tool leaves no room for the key, or holds a character that a pipe name cannot.</exception>
    public static string CreateBridgeName(string toolId)
    {
        Span<char> key = stackalloc char[KeyLength];

        for (int i = 0; i < key.Length; i++)
            key[i] = KeyCharacters[RandomNumberGenerator.GetInt32(KeyCharacters.Length)];

        string name = toolId + "." + new string(key);

        UserPipeOperations.ValidateName(name, nameof(toolId));

        return name;
    }

    /// <summary>Describes a bridge of the current process.</summary>
    /// <param name="bridge">The name of the bridge.</param>
    /// <param name="toolId">The id of the tool.</param>
    /// <param name="document">The file or project that the instance has open, or <see langword="null"/>.</param>
    /// <returns>The instance, with the id and the start time of the current process.</returns>
    public static AgentInstance OfCurrentProcess(string bridge, string toolId, string? document)
    {
        using var process = Process.GetCurrentProcess();

        return new AgentInstance(bridge, toolId, process.Id, process.StartTime.ToUniversalTime(), document);
    }
}
