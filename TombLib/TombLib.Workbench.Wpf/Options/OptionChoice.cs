namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// One entry of the drop-down of a setting with a list: the value that the files store and the text that the control shows for it.
/// </summary>
/// <param name="Value">The stored value.</param>
/// <param name="Label">The text of the entry.</param>
public sealed record OptionChoice(string Value, string Label);
