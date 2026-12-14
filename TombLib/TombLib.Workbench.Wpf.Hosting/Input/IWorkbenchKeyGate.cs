using System.Windows.Input;

namespace TombLib.Workbench.Wpf.Input;

/// <summary>
/// A rule that a host runs before the key bindings see a key press: a mode of the host that stops every command but one, keys that a control keeps, a modifier that must not open a menu.
/// </summary>
/// <remarks>
/// <para>
/// The gate stops <em>keys</em>, not commands. A menu click and a button still run a command in a mode that blocks its key, because the gate sits in front of the key router and
/// nowhere else. A host that wants a command to be unavailable declares that on the command.
/// </para>
/// <para>
/// <see cref="WorkbenchKeyRouter"/> calls the gate for every key-down event of every window that it is attached to, on the thread of the window, after the double-tap detector has seen the
/// key and before a chord in progress is looked at. The gate sees key-down events only: the double tap of a modifier and the mouse gestures bypass it, and a gate that ignores a key (Escape, for
/// instance) leaves a chord in progress pending, because the router never sees that key. The gate may act (leave a mode of the host) as long as it is quick and does not throw: the router does not catch.
/// </para>
/// </remarks>
public interface IWorkbenchKeyGate
{
    /// <summary>
    /// Decides what the router does with a key-down event.
    /// </summary>
    /// <param name="e">The key-down event, in the preview phase.</param>
    /// <returns>What the router does with the key.</returns>
    KeyGateDecision Check(KeyEventArgs e);
}
