#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using TombEditor.Features.FlybyTimeline.UI;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF.Input;

namespace TombEditor.Commands;

/// <summary>
/// The rules that run before a key press looks for a command, as the gate of the key router.
/// </summary>
/// <remarks>
/// <para>
/// The rules apply in this order, and each one answers a <see cref="KeyGateDecision"/>:
/// </para>
/// <list type="number">
/// <item><description><b>Fly mode.</b> Every key but the key of <c>ToggleFlyMode</c> is dropped, and a key that holds Alt is consumed so that the menu bar does not open.</description></item>
/// <item><description><b>Camera preview mode.</b> Escape leaves the preview and is consumed. Every key but the keys of <c>PreviewCamera</c> and <c>ToggleFlyMode</c>, which end the preview too, is consumed.</description></item>
/// <item><description><b>Reserved camera keys.</b> The plain arrow keys and PageUp and PageDown (<see cref="KeyboardInput.DirectionalCameraKeys"/>) are no hotkeys: the movement timer of the 3D view uses them.</description></item>
/// <item><description><b>The text rule.</b> A key that a text input keeps (<see cref="IsTextRelevant"/>) is no hotkey while the focus is in a text box, a password box or a combo box. A combo box without a text field has no use for a key that holds Ctrl, so such a key runs its command there. It is the only place of this rule: every command is Global, so the rule is applied to each key and never to a command.</description></item>
/// <item><description><b>The panels of extensions.</b> While the focus is inside the content of an extension, it keeps the keys without Ctrl and Alt and the ones that select, copy and delete, so Delete never deletes an object of the level from there. The other shortcuts run their command.</description></item>
/// <item><description><b>The flyby timeline.</b> Delete, Back, Space and Ctrl+A belong to the timeline control while it has the focus.</description></item>
/// <item><description><b>Lists.</b> Shift+Up and Shift+Down extend the selection of a list with several rows (the object list, the trigger list, the content browser) and run no command, or they would also rotate the objects that the rows select.</description></item>
/// <item><description><b>Alt.</b> A key that holds Alt is consumed even when no command ran, so a command on Alt+key never opens the menu bar.</description></item>
/// <item><description><b>Pass on.</b> Any other key runs its command and still reaches the control that has the focus (<see cref="KeyGateDecision.DispatchAndPassOn"/>): the key is not marked as handled, so Escape also clears the selection of the asset grid and Delete also runs the delete of the trigger list.</description></item>
/// </list>
/// <para>
/// The gate runs only while the main window or one of its floating dock windows is the active window. The router is attached to those windows and to no other, so a key
/// pressed in a dialog or in a tool window never reaches this gate, and the rule needs no test of its own.
/// </para>
/// <para>
/// A key is a hotkey when it is one of the keys of a command, and the gate asks the key bindings that question: does this press resolve to the command
/// (<see cref="KeyBindingService.TryGetCommandId(KeyChord, string?, out string?)"/>), by its character or by its position. A command that the user bound to a chord of two strokes is
/// never the key that lets fly mode or the camera preview through.
/// </para>
/// <para>
/// The gate stops keys and nothing else: the commands of a menu or a button still run in the modes that block their keys.
/// </para>
/// </remarks>
public sealed class TombEditorKeyGate : IWorkbenchKeyGate
{
    private const string ToggleFlyMode = "ToggleFlyMode";
    private const string PreviewCamera = "PreviewCamera";

    private readonly IKeyGateCamera _camera;
    private readonly WorkbenchKeyBindings _keys;
    private readonly IEditorFocusProbe _focus;
    private readonly Func<IInputElement?> _getFocusedElement;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorKeyGate"/> class.
    /// </summary>
    /// <param name="camera">The camera of the 3D view, which tells whether it flies or previews.</param>
    /// <param name="keys">The key bindings, which tell whether a press is the key of <c>ToggleFlyMode</c> or of <c>PreviewCamera</c>.</param>
    /// <param name="focus">Tells whether the keyboard focus is outside a text input (<see cref="TombEditorEditingFocus"/>).</param>
    /// <param name="getFocusedElement">Returns the element that has the keyboard focus, or <see langword="null"/> for the keyboard focus (<see cref="Keyboard.FocusedElement"/>); a test gives its own.</param>
    public TombEditorKeyGate(IKeyGateCamera camera, WorkbenchKeyBindings keys, IEditorFocusProbe focus, Func<IInputElement?>? getFocusedElement = null)
    {
        _camera = camera;
        _keys = keys;
        _focus = focus;
        _getFocusedElement = getFocusedElement ?? (static () => Keyboard.FocusedElement);
    }

    /// <inheritdoc />
    public KeyGateDecision Check(KeyEventArgs e)
    {
        Keys keyData = EditorKeyData.From(e);

        if (_camera.FlyMode && !IsKeyOf(ToggleFlyMode, e))
            return keyData.HasFlag(Keys.Alt) ? KeyGateDecision.Handle : KeyGateDecision.Ignore;

        if (_camera.IsPreviewing)
        {
            if (keyData == Keys.Escape)
            {
                _camera.EndPreview();

                return KeyGateDecision.Handle;
            }

            if (!IsKeyOf(PreviewCamera, e) && !IsKeyOf(ToggleFlyMode, e))
                return KeyGateDecision.Handle;
        }

        if (KeyboardInput.DirectionalCameraKeys.Contains(keyData))
            return KeyGateDecision.Ignore;

        IInputElement? focused = _getFocusedElement();
        bool isChordInList = keyData.HasFlag(Keys.Control) && focused is ComboBox { IsEditable: false };

        if (IsTextRelevant(keyData) && !_focus.IsEditorFocused && !isChordInList)
            return KeyGateDecision.Ignore;

        if (IsContentKey(keyData) && IsInExtension(focused))
            return KeyGateDecision.Ignore;

        if (focused is FlybyTimelineControl && IsTimelineKey(keyData))
            return KeyGateDecision.Ignore;

        if (keyData is (Keys.Shift | Keys.Up) or (Keys.Shift | Keys.Down) && IsInMultiSelectList(focused))
            return KeyGateDecision.Ignore;

        return keyData.HasFlag(Keys.Alt) ? KeyGateDecision.DispatchAndHandle : KeyGateDecision.DispatchAndPassOn;
    }

    /// <summary>
    /// Tells whether a text input keeps a key. The bit test is deliberately broader than Ctrl+A, X, C and V, and is kept unchanged so that key behavior in text inputs does not change
    /// (do not simplify it to a plain test of those four chords): <c>HasFlag(Keys.Control | Keys.A)</c> tests that all the bits of Control and of A are set, so it holds for every Ctrl chord whose key code holds the bits
    /// of A (0x41), X (0x58), C (0x43) or V (0x56), for instance Ctrl+S, Ctrl+O, Ctrl+Z and Ctrl+Y, and not for Ctrl+N or Ctrl+F.
    /// </summary>
    /// <param name="keyData">The key with its modifiers.</param>
    /// <returns><see langword="true"/> when a text input keeps the key.</returns>
    internal static bool IsTextRelevant(Keys keyData)
        => keyData.HasFlag(Keys.Control | Keys.A)
            || keyData.HasFlag(Keys.Control | Keys.X)
            || keyData.HasFlag(Keys.Control | Keys.C)
            || keyData.HasFlag(Keys.Control | Keys.V)
            || (!keyData.HasFlag(Keys.Control) && !keyData.HasFlag(Keys.Alt));

    // The keys that lists, tables and texts use, whatever the extension has in its panel.
    private static bool IsContentKey(Keys keyData)
        => (!keyData.HasFlag(Keys.Control) && !keyData.HasFlag(Keys.Alt))
            || keyData is (Keys.Control | Keys.A) or (Keys.Control | Keys.C) or (Keys.Control | Keys.X) or (Keys.Control | Keys.V) or (Keys.Control | Keys.Insert) or (Keys.Control | Keys.Delete) or (Keys.Control | Keys.Back);

    private static bool IsInExtension(IInputElement? focused)
    {
        for (var element = focused as DependencyObject; element is not null; element = GetParent(element))
        {
            if (element is ExtensionContent)
                return true;
        }

        return false;
    }

    // A link in a text is no visual.
    private static DependencyObject? GetParent(DependencyObject element)
        => (element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : null) ?? LogicalTreeHelper.GetParent(element);

    // The flyby timeline has its own Delete, Space and Select all shortcuts (renumbering, single undo, playback).
    private static bool IsTimelineKey(Keys keyData)
        => keyData is Keys.Delete or Keys.Back or Keys.Space or (Keys.Control | Keys.A);

    // The rows of a list take the focus, not the list; the list itself has it while it is empty.
    private static bool IsInMultiSelectList(IInputElement? focused)
    {
        ListBox? list = focused as ListBox ?? (focused is ListBoxItem row ? ItemsControl.ItemsControlFromItemContainer(row) as ListBox : null);

        return list is { SelectionMode: not SelectionMode.Single };
    }

    // Does the press resolve to the command? The dispatcher reads a press as a stroke by character and a stroke by position, probes the character first and runs the first command that it finds:
    // so does this, and the command of the reading by character wins even when the reading by position is bound to another command.
    private bool IsKeyOf(string commandName, KeyEventArgs e)
    {
        if (e.ToKeyPress() is not { } press)
            return false;

        foreach (KeyStroke? reading in new[] { press.CharacterStroke, press.PositionStroke })
        {
            if (reading is { } stroke && _keys.Service.TryGetCommandId(new KeyChord(stroke), context: null, out string? boundCommand))
                return string.Equals(boundCommand, commandName, StringComparison.Ordinal);
        }

        return false;
    }
}
