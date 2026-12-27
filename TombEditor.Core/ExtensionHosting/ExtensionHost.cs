using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The extensions of the editor: which ones there are, which ones the user turned on, and which ones run.
/// </summary>
/// <remarks>
/// An extension is off until the user turns it on (<see cref="ExtensionSettings.TurnedOn"/>), because it can do everything that the user can do on the computer. The choice counts from
/// the next start on: the keys are fixed when the program starts, and the code of an extension cannot be taken out of a running program.
/// </remarks>
/// <param name="environment">Where the extensions are.</param>
/// <param name="starter">Starts an extension.</param>
/// <param name="settings">Holds which extensions are turned on.</param>
/// <param name="logger">Takes what fails.</param>
public sealed class ExtensionHost(ExtensionEnvironment environment, ExtensionStarter starter, ISettings settings, ILogger<ExtensionHost>? logger = null)
{
    private readonly List<RunningExtension> _running = [];
    private readonly List<ExtensionFailure> _failures = [];

    /// <summary>Gets the folder that has one folder for each extension. It need not exist.</summary>
    public string Folder => environment.Folder;

    /// <summary>Gets the extensions that <see cref="Find"/> found, by name.</summary>
    public IReadOnlyList<FoundExtension> Found { get; private set; } = [];

    /// <summary>Gets the extensions that run.</summary>
    public IReadOnlyList<RunningExtension> Running => _running;

    /// <summary>Gets the extensions that failed in <see cref="StartAsync"/> and are turned off since.</summary>
    public IReadOnlyList<ExtensionFailure> Failures => _failures;

    /// <summary>
    /// Looks for the extensions, without running code of them.
    /// </summary>
    public void Find()
    {
        try
        {
            Found = ExtensionFinder.Find(environment.Folder);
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
        foreach (FoundExtension extension in Found.Where(IsTurnedOn))
        {
            if (extension.Problem is not null)
            {
                logger?.LogWarning("The extension {Name} is turned on and cannot be started: {Problem}", extension.Name, extension.Problem);
                continue;
            }

            Start(extension);
        }

        if (_failures.Count == 0)
            return Task.CompletedTask;

        HashSet<string> failed = _failures.Select(static failure => failure.Extension.Manifest!.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return settings.SetAsync(ExtensionSettings.TurnedOn, [.. settings.Get(ExtensionSettings.TurnedOn).Where(id => !failed.Contains(id))]);
    }

    /// <summary>
    /// Tells whether the user turned an extension on, which counts from the next start on.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns><see langword="true"/> when it is turned on, also when a problem keeps it from starting.</returns>
    public bool IsTurnedOn(FoundExtension extension)
        => extension.Manifest is { } manifest && settings.Get(ExtensionSettings.TurnedOn).Contains(manifest.Id, StringComparer.OrdinalIgnoreCase);

    // The code of an extension can throw anything, and the editor has to start all the same.
    private void Start(FoundExtension extension)
    {
        try
        {
            _running.Add(starter.Start(extension));
            logger?.LogInformation("The extension {Name} {Version} was started.", extension.Name, extension.Manifest!.Version);
        }
        catch (Exception exception)
        {
            Exception cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;

            logger?.LogError(exception, "The extension {Name} failed while it started.", extension.Name);
            _failures.Add(new(extension, cause.Message));
        }
    }
}
