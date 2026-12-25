namespace TombEditor.Settings;

/// <summary>
/// Tells the parts of the program that settings were applied as a whole (<see cref="SettingsAppliedMessage"/>): the options window, a command that toggles a setting and a reload of
/// the settings files call it after the settings were written. The step height and the object brush have announcements of their own. One for the program.
/// </summary>
/// <remarks>Each announcement is made on the UI thread and returns when everybody heard it.</remarks>
public interface ISettingsAnnouncer
{
    /// <summary>
    /// Announces applied settings. The services of the open level hear them first, then the views, and at the end the lighting of the rooms follows the quality of the light
    /// preview.
    /// </summary>
    /// <param name="updateKeyboardShortcuts">Whether the keyboard shortcuts are read again.</param>
    /// <param name="updateLayout">Whether the layout of the windows is applied again.</param>
    /// <param name="updateToolbarLayout">Whether the buttons of the toolbar are laid out again.</param>
    void AnnounceApplied(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false);

    /// <summary>
    /// Announces that a command moved the step height of the settings (<see cref="StepHeightChangedMessage"/>). Nothing else follows the settings then.
    /// </summary>
    /// <param name="previous">The step height before, in level units.</param>
    /// <param name="current">The step height now, in level units.</param>
    void AnnounceStepHeight(int previous, int current);

    /// <summary>
    /// Announces that the settings of the object brush changed (<see cref="ObjectBrushSettingsChangedMessage"/>). Nothing else follows the settings then, so a drag of a slider does not
    /// apply every setting of the program.
    /// </summary>
    void AnnounceObjectBrush();
}
