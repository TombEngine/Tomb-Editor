using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Where an application keeps the <see cref="TextRenderingChoice"/> of its user, in its own settings file.
/// </summary>
public interface ITextRenderingStore
{
    /// <summary>
    /// Reads the stored choice.
    /// </summary>
    /// <returns>The choice; <see cref="TextRenderingChoice.Aliased"/> when the user has made none.</returns>
    TextRenderingChoice Load();

    /// <summary>
    /// Stores a choice.
    /// </summary>
    /// <param name="choice">The choice of the user.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>A task that completes when the choice is written.</returns>
    ValueTask SaveAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default);
}
