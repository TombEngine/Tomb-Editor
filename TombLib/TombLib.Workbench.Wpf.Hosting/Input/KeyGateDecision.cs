namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// What <see cref="WorkbenchKeyRouter"/> does with a key-down event after the <see cref="IWorkbenchKeyGate"/> of the host has seen it.
/// </summary>
public enum KeyGateDecision
{
    /// <summary>Hand the key to the key bindings, as a router with no gate does: a key whose command ran is consumed.</summary>
    Dispatch,

    /// <summary>
    /// Hand the key to the key bindings and never consume it because a command ran: the control that has the focus sees the key as well (a host whose hotkeys have always run beside the
    /// handlers of its controls, such as Escape that also clears a selection of a grid). A key that belongs to a chord is still consumed: the stroke that starts or continues one, the stroke that breaks one, and the stroke that completes one, so the last stroke of a chord never also acts in the control (DECISIONS H.31).
    /// </summary>
    DispatchAndPassOn,

    /// <summary>Hand the key to the key bindings, and then mark the key handled whether or not a command ran (a host that keeps a modifier from opening a menu).</summary>
    DispatchAndHandle,

    /// <summary>Hand the key to nobody: no command runs, and the key keeps its normal route to the control that has the focus.</summary>
    Ignore,

    /// <summary>Consume the key: no command runs, and no control sees it.</summary>
    Handle
}
