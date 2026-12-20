using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TombLib.Workbench.AgentBridge.Instances;

/// <summary>
/// The list of the agent bridges of the suite that serve now, kept as a folder of small files of the current user, one file per bridge: a bridge adds its file when it starts
/// and removes it when it stops, and the relay of an agent reads the folder to list the running tools and to find the pipe of the one the agent picks.
/// </summary>
/// <remarks>
/// <para>
/// A process that ends without stopping its bridge leaves its file behind. A file counts only while its process runs, with the start time it wrote, so a process that later takes
/// over the same id does not inherit it; <see cref="List"/> skips the others and deletes their files. The list is a guide, not a guarantee: a bridge can stop between a read and a
/// connection, and the connection then fails with its own message.
/// </para>
/// <para>
/// The list says nothing about who may connect: a pipe admits the current user alone, whatever a file says.
/// </para>
/// </remarks>
public sealed class AgentInstanceRegistry
{
    /// <summary>The name of the folder of the list, beside the agent settings file of the suite.</summary>
    public const string FolderName = "AgentInstances";

    private const string FileExtension = ".json";
    private const int MaxFileBytes = 64 * 1024;

    // A start time that the system reports twice can differ by the rounding of the clock that counts it.
    private static readonly TimeSpan s_startTimeTolerance = TimeSpan.FromSeconds(1);

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    /// <summary>Initializes a new instance of the <see cref="AgentInstanceRegistry"/> class.</summary>
    /// <param name="folder">The full path of the folder of the list; it is created when the first bridge adds itself.</param>
    public AgentInstanceRegistry(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        Folder = folder;
    }

    /// <summary>Gets the full path of the folder of the list.</summary>
    public string Folder { get; }

    /// <summary>
    /// Gets the list that belongs to an agent settings file: the folder <see cref="FolderName"/> beside it. Every tool and every relay derives the list from the settings file of the
    /// suite, so they all read and write the same folder, and a test that gives a settings file of its own gets a list of its own.
    /// </summary>
    /// <param name="agentSettingsFile">The full path of the agent settings file of the suite.</param>
    /// <returns>The list.</returns>
    public static AgentInstanceRegistry BesideSettingsFile(string agentSettingsFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentSettingsFile);

        string folder = Path.GetDirectoryName(Path.GetFullPath(agentSettingsFile)) ?? throw new ArgumentException("The settings file has no folder.", nameof(agentSettingsFile));

        return new AgentInstanceRegistry(Path.Combine(folder, FolderName));
    }

    /// <summary>Adds an instance to the list, or replaces its entry, which is how a bridge tells that the file it has open changed.</summary>
    /// <param name="instance">The instance.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder cannot be written by the current user.</exception>
    public void Publish(AgentInstance instance)
    {
        Directory.CreateDirectory(Folder);

        string path = PathOf(instance.Bridge);
        string temporary = Path.Combine(Folder, instance.Bridge + "." + Guid.NewGuid().ToString("N") + ".tmp");
        var entry = new Entry
        {
            Bridge = instance.Bridge,
            Tool = instance.ToolId,
            ProcessId = instance.ProcessId,
            ProcessStarted = instance.ProcessStartedUtc,
            Document = instance.Document
        };

        // A reader never sees half a file: the entry is written aside and moved over the old one.
        File.WriteAllText(temporary, JsonSerializer.Serialize(entry, s_jsonOptions));

        try
        {
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);

            throw;
        }
    }

    /// <summary>Removes an instance from the list. An instance that is not listed is ignored.</summary>
    /// <param name="bridge">The name of the bridge of the instance.</param>
    /// <exception cref="IOException">The file could not be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder cannot be written by the current user.</exception>
    public void Withdraw(string bridge)
        => File.Delete(PathOf(bridge));

    /// <summary>
    /// Reads the instances that run now, and deletes the files of the processes that have ended. A file that cannot be read, or that names a bridge another file name claims, is
    /// skipped.
    /// </summary>
    /// <returns>The instances, ordered by tool and then by the start of their process, oldest first.</returns>
    public IReadOnlyList<AgentInstance> List()
    {
        if (!Directory.Exists(Folder))
            return [];

        var instances = new List<AgentInstance>();

        foreach (string path in Directory.EnumerateFiles(Folder))
        {
            if (!string.Equals(Path.GetExtension(path), FileExtension, StringComparison.OrdinalIgnoreCase) || Read(path) is not { } instance)
                continue;

            switch (CheckProcess(instance))
            {
                case ProcessState.Running:
                    instances.Add(instance);
                    break;

                case ProcessState.Ended:
                    DeleteQuietly(path);
                    break;
            }
        }

        return [.. instances.OrderBy(static instance => instance.ToolId, StringComparer.Ordinal).ThenBy(static instance => instance.ProcessStartedUtc).ThenBy(static instance => instance.Bridge, StringComparer.Ordinal)];
    }

    private static AgentInstance? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);

            if (file.Length > MaxFileBytes)
                return null;

            Entry? entry = JsonSerializer.Deserialize<Entry>(File.ReadAllText(path), s_jsonOptions);

            // The file name is the bridge name, so a file cannot claim the pipe of another bridge.
            if (entry is not { Bridge: { Length: > 0 } bridge, Tool: { Length: > 0 } tool, ProcessId: > 0 }
                || !string.Equals(Path.GetFileNameWithoutExtension(path), bridge, StringComparison.Ordinal))
            {
                return null;
            }

            return new AgentInstance(bridge, tool, entry.ProcessId, entry.ProcessStarted.ToUniversalTime(), string.IsNullOrWhiteSpace(entry.Document) ? null : entry.Document);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // A file that is being replaced, or that another program damaged, is not an instance.
            return null;
        }
    }

    private static ProcessState CheckProcess(AgentInstance instance)
    {
        try
        {
            using var process = Process.GetProcessById(instance.ProcessId);

            DateTime started = process.StartTime.ToUniversalTime();

            return (started - instance.ProcessStartedUtc).Duration() <= s_startTimeTolerance ? ProcessState.Running : ProcessState.Ended;
        }
        catch (ArgumentException)
        {
            // No process has the id.
            return ProcessState.Ended;
        }
        catch (InvalidOperationException)
        {
            // The process ended while it was read.
            return ProcessState.Ended;
        }
        catch (Win32Exception)
        {
            // A process of another user, or of a higher integrity, has the id: it is no bridge this user can reach, but the file may belong to one that runs elevated.
            return ProcessState.Unknown;
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another relay deletes it, or the next read tries again.
        }
    }

    private string PathOf(string bridge)
        => Path.Combine(Folder, bridge + FileExtension);

    private enum ProcessState
    {
        Running,
        Ended,
        Unknown
    }

    // The file of one instance. The property names are the keys of the JSON, which the relays of every tool read.
    private sealed class Entry
    {
        public string? Bridge { get; set; }

        public string? Tool { get; set; }

        public int ProcessId { get; set; }

        public DateTime ProcessStarted { get; set; }

        public string? Document { get; set; }
    }
}
