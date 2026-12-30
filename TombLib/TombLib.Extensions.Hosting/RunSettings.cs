using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Keeps the options of an extension of the command line in the memory, because they do not go into the settings. They begin as they are stored for the installed extension with the same id.
/// </summary>
/// <param name="stored">The settings of the program.</param>
public sealed class RunSettings(IExtensionSettings stored) : IExtensionSettings
{
    /// <inheritdoc />
    public event Action? OptionsChanged;

    /// <inheritdoc />
    public event Action? HiddenStatusItemsChanged
    {
        add => stored.HiddenStatusItemsChanged += value;
        remove => stored.HiddenStatusItemsChanged -= value;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => stored.TurnedOn;

    /// <inheritdoc />
    public IReadOnlyList<string> HiddenStatusItems => stored.HiddenStatusItems;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options { get; private set; } = stored.Options;

    /// <inheritdoc />
    /// <remarks>An extension of the command line cannot be turned on or off, so nothing is written.</remarks>
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
        => Task.CompletedTask;

    /// <inheritdoc />
    /// <remarks>The user hides an item by the id of its extension, so the choice counts for the installed extension too.</remarks>
    public Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
        => stored.SetHiddenStatusItemsAsync(ids);

    /// <inheritdoc />
    public Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
    {
        Options = change(Options);
        OptionsChanged?.Invoke();

        return Task.CompletedTask;
    }
}
