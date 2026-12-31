namespace TombLib.Workbench.Settings;

/// <summary>
/// A setting and the value to write for it, for a write of several settings in one step (<see cref="ISettings.SetValuesAsync"/>).
/// </summary>
/// <param name="Descriptor">The declaration of the setting.</param>
/// <param name="Value">The new value, of the type of the setting.</param>
public readonly record struct SettingValue(SettingDescriptor Descriptor, object? Value);
