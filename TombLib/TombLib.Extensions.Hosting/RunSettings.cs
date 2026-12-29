using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Keeps the options of an extension of the command line in the memory, because nothing of it goes into the settings. They begin as they are stored for the installed extension with the same id.
/// </summary>
/// <param name="stored">The settings of the program.</param>
public sealed class RunSettings(IExtensionSettings stored) : IExtensionSettings
{
    /// <inheritdoc />
    public event Action? OptionsChanged;

    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => stored.TurnedOn;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options { get; private set; } = stored.Options;

    /// <inheritdoc />
    /// <remarks>An extension of the command line cannot be turned on or off, so nothing is written.</remarks>
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
        => Task.CompletedTask;

    /// <inheritdoc />
    public Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
    {
        Options = change(Options);
        OptionsChanged?.Invoke();

        return Task.CompletedTask;
    }
}
