using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Surfaces;

/// <summary>
/// Translates the text that a menu, a toolbar and a context menu show for a command, so the catalog stays in plain English and
/// the studio localizes through its own string table (T3).
/// </summary>
/// <remarks>
/// The surface calls the members once per entry on every refresh. A member returns <see langword="null"/> to show the
/// English text of the descriptor or the last name of the menu path.
/// </remarks>
public interface ICommandTextProvider
{
    /// <summary>Gets the title a command shows, or <see langword="null"/> for the title of the descriptor.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The translated title.</returns>
    string? GetTitle(CommandDescriptor command);

    /// <summary>Gets the header of a menu from its path such as <c>View/Text</c>, or <see langword="null"/> for the last name.</summary>
    /// <param name="menuPath">The path of the menu.</param>
    /// <returns>The translated header.</returns>
    string? GetMenuTitle(string menuPath);

    /// <summary>Gets the access key of a menu, or <see langword="null"/> when it has none.</summary>
    /// <param name="menuPath">The path of the menu.</param>
    /// <returns>The access key.</returns>
    char? GetMenuAccessKey(string menuPath);

    /// <summary>Gets the category a command shows in the palette, or <see langword="null"/> for the category of the descriptor.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The translated category.</returns>
    string? GetCategory(CommandDescriptor command)
        => null;
}
