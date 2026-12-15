using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Notices;

/// <summary>
/// A button of a notice or of a problem row (design U20): its text, what it does, and whether it is the default one of the notice. A button whose command cannot run is disabled by the
/// view, which is how an update that is blocked keeps its button.
/// </summary>
/// <param name="Label">The text of the button.</param>
/// <param name="Command">What it does.</param>
/// <param name="IsDefault">Whether it is the default button of the notice (Enter runs it).</param>
/// <param name="IconKey">The key of its icon, or <see langword="null"/> for a button without one.</param>
/// <param name="AutomationId">The id that UI Automation and the tests find the button by, or <see langword="null"/>.</param>
public sealed record NoticeAction(string Label, ICommand Command, bool IsDefault = false, string? IconKey = null, string? AutomationId = null);
