using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Makes <see cref="ITextRenderingStore"/> adapters.
/// </summary>
public static class TextRenderingStore
{
    /// <summary>
    /// Makes a store from two delegates, for an application whose settings are a property of a configuration object.
    /// </summary>
    /// <param name="load">Reads the stored choice.</param>
    /// <param name="save">Writes the choice.</param>
    /// <returns>The store.</returns>
    public static ITextRenderingStore FromDelegates(Func<TextRenderingChoice> load, Func<TextRenderingChoice, CancellationToken, ValueTask> save)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(save);

        return new DelegateStore(load, save);
    }

    /// <summary>
    /// Makes a store that keeps the choice in memory, for tests and for hosts that persist nothing.
    /// </summary>
    /// <param name="initial">The choice that the store holds at the start.</param>
    /// <returns>The store.</returns>
    public static ITextRenderingStore InMemory(TextRenderingChoice initial = TextRenderingChoice.Aliased)
        => new MemoryStore(initial);

    /// <summary>
    /// Reads a choice from the name that a settings file holds.
    /// </summary>
    /// <param name="name">The name of a <see cref="TextRenderingChoice"/>, or <see langword="null"/> or an unknown text.</param>
    /// <returns>The choice; <see cref="TextRenderingChoice.Aliased"/> for a text that names none.</returns>
    public static TextRenderingChoice Parse(string? name)
        => Enum.TryParse(name, ignoreCase: true, out TextRenderingChoice choice) && Enum.IsDefined(choice) ? choice : TextRenderingChoice.Aliased;

    private sealed class DelegateStore(Func<TextRenderingChoice> load, Func<TextRenderingChoice, CancellationToken, ValueTask> save) : ITextRenderingStore
    {
        public TextRenderingChoice Load()
            => load();

        public ValueTask SaveAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default)
            => save(choice, cancellationToken);
    }

    private sealed class MemoryStore(TextRenderingChoice initial) : ITextRenderingStore
    {
        private TextRenderingChoice _choice = initial;

        public TextRenderingChoice Load()
            => _choice;

        public ValueTask SaveAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _choice = choice;

            return ValueTask.CompletedTask;
        }
    }
}
