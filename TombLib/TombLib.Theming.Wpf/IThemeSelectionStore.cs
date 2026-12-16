using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Where an application keeps the identity of the theme that its user picked. Each application stores the one string in its own
/// settings file; see <see cref="ThemeSelectionStore"/> for adapters.
/// </summary>
public interface IThemeSelectionStore
{
    /// <summary>
    /// Reads the stored identity.
    /// </summary>
    /// <returns>The identity, or <see langword="null"/> or an empty string when the user has not picked a theme yet.</returns>
    string? Load();

    /// <summary>
    /// Stores an identity.
    /// </summary>
    /// <param name="id">The identity of the theme that the user picked.</param>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>A task that completes when the identity is written.</returns>
    ValueTask SaveAsync(string id, CancellationToken cancellationToken = default);
}
