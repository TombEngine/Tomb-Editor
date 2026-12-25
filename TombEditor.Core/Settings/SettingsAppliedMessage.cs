namespace TombEditor.Settings;

/// <summary>
/// Sent on the messenger of the editor after settings were applied as a whole (<see cref="ISettingsAnnouncer"/>: the options window, a command that toggles a setting, a reload of
/// the settings files), on the thread of the editor. The services of the open level hear it first, on the channel of the session. The parts of the program that read settings once
/// read them again.
/// </summary>
/// <param name="UpdateKeyboardShortcuts">Whether the keyboard shortcuts are read again.</param>
/// <param name="UpdateLayout">Whether the layout of the windows is applied again.</param>
/// <param name="UpdateToolbarLayout">Whether the buttons of the toolbar are laid out again.</param>
public sealed record SettingsAppliedMessage(bool UpdateKeyboardShortcuts, bool UpdateLayout, bool UpdateToolbarLayout);
