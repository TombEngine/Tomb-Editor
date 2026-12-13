namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// What <see cref="WorkbenchKeyRouter"/> does with a key-down event after the <see cref="IWorkbenchKeyGate"/> of the host has seen it.
/// </summary>
public enum KeyGateDecision
{
    /// <summary>Hand the key to the key bindings, as a router with no gate does.</summary>
    Dispatch,

    /// <summary>Hand the key to the key bindings, and then mark the key handled whether or not a command ran (a host that keeps a modifier from opening a menu).</summary>
    DispatchAndHandle,

    /// <summary>Hand the key to nobody: no command runs, and the key keeps its normal route to the control that has the focus.</summary>
    Ignore,

    /// <summary>Consume the key: no command runs, and no control sees it.</summary>
    Handle
}
