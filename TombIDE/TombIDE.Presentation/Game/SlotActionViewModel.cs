using System.Windows.Input;

namespace TombIDE.Presentation.Game;

/// <summary>
/// One action of a slot, a line of the toolbar list under the text of the slot (design U20): the primary action first (Change Picture...), then Use Blank, Reset to Default, the link to the
/// script and Show in Explorer. A label that is longer than the column ends with an ellipsis and has its tooltip; it never wraps.
/// </summary>
/// <param name="Label">The text of the action.</param>
/// <param name="IconKey">The key of its icon.</param>
/// <param name="Command">What it does; the action is disabled while the command cannot run.</param>
/// <param name="Tooltip">The tooltip, which says what the action does and names its shortcut.</param>
/// <param name="AutomationId">The id that UI Automation and the tests find the action by.</param>
public sealed record SlotActionViewModel(string Label, string IconKey, ICommand Command, string Tooltip, string AutomationId);
