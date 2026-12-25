namespace TombEditor.Settings;

/// <summary>
/// Tells the parts of the program that settings were applied as a whole (<see cref="SettingsAppliedMessage"/>): the options window, a command that toggles a setting and a reload of
/// the settings files call it after the settings were written. One for the program.
/// </summary>
public interface ISettingsAnnouncer
{
    /// <summary>
    /// Announces applied settings. The services of the open level hear them first, then the views, and at the end the lighting of the rooms follows the quality of the light
    /// preview.
    /// </summary>
    /// <param name="updateKeyboardShortcuts">Whether the keyboard shortcuts are read again.</param>
    /// <param name="updateLayout">Whether the layout of the windows is applied again.</param>
    /// <param name="updateToolbarLayout">Whether the buttons of the toolbar are laid out again.</param>
    /// <remarks>It is called on the UI thread, and returns when everybody heard the settings.</remarks>
    void AnnounceApplied(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false);
}
