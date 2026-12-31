namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Shows the panels of the extensions in a program. All members are called on the UI thread. The surface keeps <see cref="ExtensionPanelEntry.IsShown"/> up to date.
/// </summary>
public interface IPanelSurface
{
    /// <summary>Gets why no panel can be shown or hidden now, as a text for the user, or <see langword="null"/>.</summary>
    string? Unavailable => null;

    /// <summary>
    /// Shows a panel, or brings it to the front.
    /// </summary>
    /// <param name="panel">The panel.</param>
    void Show(ExtensionPanelEntry panel);

    /// <summary>
    /// Hides a panel that is shown.
    /// </summary>
    /// <param name="panel">The panel.</param>
    void Hide(ExtensionPanelEntry panel);
}
