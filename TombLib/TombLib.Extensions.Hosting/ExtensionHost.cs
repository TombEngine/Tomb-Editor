using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// The extensions of the program: which ones there are, which ones the user turned on, and which ones run.
/// </summary>
/// <remarks>
/// An extension is off until the user turns it on (<see cref="IExtensionSettings.TurnedOn"/>), because it can do everything that the user can do on the computer. The choice counts from
/// the next start on: the keys are fixed when the program starts, and the code of an extension cannot be taken out of a running program. An extension starts after those that it uses. When one
/// that it needs does not run, it does not start either and stays turned on, so it starts once the other does.
/// </remarks>
/// <param name="environment">Where the extensions are.</param>
/// <param name="starter">Starts an extension.</param>
/// <param name="settings">Holds which extensions are turned on.</param>
/// <param name="logger">Takes what fails.</param>
/// <param name="logs">Takes what fails in one extension, or <see langword="null"/>.</param>
/// <param name="installer">Knows what the next start changes, or <see langword="null"/>.</param>
/// <param name="marks">Notices when the program ends while an extension starts, or <see langword="null"/>.</param>
public sealed class ExtensionHost(
    ExtensionEnvironment environment, ExtensionStarter starter, IExtensionSettings settings, ILogger<ExtensionHost>? logger = null, ExtensionLogs? logs = null, ExtensionInstaller? installer = null,
    ExtensionStartMarks? marks = null)
{
    private readonly List<RunningExtension> _running = [];
    private readonly List<ExtensionFailure> _failures = [];

    private IReadOnlyList<string> _runFolders = [];
    private bool _isWithoutInstalled;

    // The extensions that were just installed. The settings can still name them from an earlier time, until they are written.
    private IReadOnlyList<string> _new = [];

    /// <summary>Gets the name of the program in the description files.</summary>
    public string ProgramId => environment.ProgramId;

    /// <summary>Gets the folder that has one folder for each extension. It need not exist.</summary>
    public string Folder => environment.Folder;

    /// <summary>Gets the full path of the log file of the program, or <see langword="null"/> when it has none.</summary>
    public string? LogFile => environment.LogFile;

    /// <summary>Gets the extensions that <see cref="Find"/> found, by name.</summary>
    public IReadOnlyList<FoundExtension> Found { get; private set; } = [];

    /// <summary>Gets the extensions that run.</summary>
    public IReadOnlyList<RunningExtension> Running => _running;

    /// <summary>Gets the extensions that failed in <see cref="StartAsync"/> and are turned off since.</summary>
    public IReadOnlyList<ExtensionFailure> Failures => _failures;

    private IEnumerable<string> TurnedOn => settings.TurnedOn.Except(_new, StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets which of the found extensions work with each other.</summary>
    public ExtensionLinks Links => new(Found, GetState);

    /// <summary>
    /// Takes what the command line says. It comes before <see cref="Find"/>.
    /// </summary>
    /// <param name="arguments">What the command line says.</param>
    public void Use(ExtensionArguments arguments)
    {
        _runFolders = arguments.Folders;
        _isWithoutInstalled = arguments.NoExtensions;
    }

    /// <summary>
    /// Looks for the extensions, without running code of them. One that was installed since the last time is turned off, whatever the settings say.
    /// </summary>
    public void Find()
    {
        try
        {
            FoundExtension[] ofRun = [.. _runFolders.Select(folder => ExtensionFinder.FindOne(folder, environment) with { IsForThisRun = true })];
            IEnumerable<FoundExtension> installed = ExtensionFinder.Find(environment)
                .Where(extension => !ofRun.Any(other => IsSame(other.Folder, extension.Folder) || (extension.Manifest is { } manifest && IsSame(other.Manifest?.Id, manifest.Id))))
                .Select(extension => installer?.AddChange(extension) ?? extension)
                .Select(extension => marks?.AddBlock(extension) ?? extension);

            Found = [.. ofRun.DistinctBy(static extension => extension.Manifest?.Id ?? extension.Folder, StringComparer.OrdinalIgnoreCase), .. installed];

            if (installer?.TakeNew() is { Count: > 0 } added)
                _ = TurnOffAsync(added);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning(exception, "The folder of the extensions could not be read.");
        }
    }

    /// <summary>
    /// Starts the found extensions that are turned on. One that fails is left out and turned off, and the others start.
    /// </summary>
    /// <returns>A task that ends when the failed ones are turned off in the settings. The extensions run when the call returns.</returns>
    public Task StartAsync()
    {
        StartTurnedOn();

        HashSet<string> failed = _failures.Where(static failure => !failure.Extension.IsForThisRun).Select(static failure => failure.Extension.Manifest!.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return failed.Count == 0 ? Task.CompletedTask : settings.SetTurnedOnAsync([.. TurnedOn.Where(id => !failed.Contains(id))]);
    }

    /// <summary>
    /// Tells whether the user turned an extension on, which counts from the next start on.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns><see langword="true"/> when it is turned on, also when a problem keeps it from starting. One of the command line always is.</returns>
    public bool IsTurnedOn(FoundExtension extension)
        => extension.IsForThisRun || (extension.Manifest is { } manifest && TurnedOn.Contains(manifest.Id, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Tells whether an extension has failed in this run of the program, while it started or later.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns><see langword="true"/> when the log has a failure of it.</returns>
    public bool HasFailed(FoundExtension extension)
        => extension.Manifest is { } manifest && logs?.For(manifest.Id).HasFailure == true;

    /// <summary>
    /// Tells whether an extension is there for those that use it.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>Whether it is turned on, or that it failed in this run of the program.</returns>
    public ExtensionState GetState(FoundExtension extension)
    {
        if (_failures.Any(failure => failure.Extension.Folder == extension.Folder))
            return ExtensionState.Failed;

        return IsTurnedOn(extension) && !extension.IsRemoved ? ExtensionState.TurnedOn : ExtensionState.TurnedOff;
    }

    private static bool IsSame(string? text, string other)
        => string.Equals(text, other, StringComparison.OrdinalIgnoreCase);

    private async Task TurnOffAsync(IReadOnlyList<string> added)
    {
        _new = added;

        if (TurnedOn.Count() < settings.TurnedOn.Count)
            await settings.SetTurnedOnAsync([.. TurnedOn]).ConfigureAwait(true);

        _new = [];
    }

    private void StartTurnedOn()
    {
        ExtensionLinks links = Links;
        using ExtensionStartMarks.StartMark? mark = marks?.Begin();

        foreach ((FoundExtension extension, IReadOnlyList<FoundExtension> givers) in links.GetGiversFirst().Where(link => link.Extension.IsForThisRun || (!_isWithoutInstalled && IsTurnedOn(link.Extension) && !link.Extension.IsRemoved)))
        {
            if (extension.Problem is not null)
            {
                logger?.LogWarning("The extension {Name} is turned on and cannot be started: {Problem}", extension.Name, extension.Problem);
                continue;
            }

            if (links.FindProblems(extension).FirstOrDefault(static problem => problem.KeepsFromStarting) is { } blocking)
            {
                logger?.LogWarning("The extension {Name} is turned on and cannot be started because of {Giver}: {Problem}", extension.Name, blocking.Use.Id, blocking.Kind);
                continue;
            }

            // The author of an extension ends the program from the debugger, and starts it again to see why it failed. That is no fault of the one that started before it.
            if (extension.IsForThisRun)
                mark?.Clear();
            else
                mark?.Set(extension.Manifest!);

            Start(extension, givers);
        }
    }

    // The code of an extension can throw anything, and the program has to start all the same.
    private void Start(FoundExtension extension, IReadOnlyList<FoundExtension> givers)
    {
        try
        {
            _running.Add(starter.Start(extension, _running.Where(running => givers.Any(giver => giver.Folder == running.Folder))));
            logger?.LogInformation("The extension {Name} {Version} was started.", extension.Name, extension.Manifest!.Version);
        }
        catch (Exception exception)
        {
            Exception cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;

            logs?.For(extension.Manifest!.Id).Fail($"The extension {extension.Name} {extension.Manifest.Version} failed while it started.", cause);
            _failures.Add(new(extension, cause.Message));
        }
    }
}
