namespace TombEditor.Settings;

/// <summary>
/// Sent on the messenger of the program after the settings of the object brush (its radius, density, rotation and so on) changed. The 3D view draws the brush again and the
/// toolboxes read the settings again; nothing else follows, so a drag of a slider does not apply every setting of the program (<see cref="SettingsAppliedMessage"/>).
/// </summary>
public sealed record ObjectBrushSettingsChangedMessage;
