#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using TombEditor.Features.FlybyTimeline.UI;
using TombEditor.Services;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF.Input;

namespace TombEditor.Commands;

/// <summary>
/// The rules that the old key filter of the main window ran before it looked for a command (<c>MainWindow.Hotkeys.cs</c>, <c>HandleHotkey</c>), as the gate of the key router.
/// </summary>
/// <remarks>
/// <para>
/// The rules are those of the old filter, in its order, and each one answers a <see cref="KeyGateDecision"/> where the old filter answered "swallow" or "let through":
/// </para>
/// <list type="number">
/// <item><description><b>Fly mode.</b> Every key but the key of <c>ToggleFlyMode</c> is dropped, and a key that holds Alt is consumed so that the menu bar does not open.</description></item>
/// <item><description><b>Camera preview mode.</b> Escape leaves the preview and is consumed. Every key but the key of <c>PreviewCamera</c> is consumed.</description></item>
/// <item><description><b>Reserved camera keys.</b> The plain arrow keys and PageUp and PageDown (<see cref="KeyboardInput.DirectionalCameraKeys"/>) are no hotkeys: the movement timer of the 3D view uses them.</description></item>
/// <item><description><b>The text rule.</b> A key that a text input keeps (<see cref="TombEditorKeyContributor.IsTextRelevant"/>, the old expression as it was written) is no hotkey while the focus is in a text box, a password box or a combo box.</description></item>
/// <item><description><b>The flyby timeline.</b> Delete, Back, Space and Ctrl+A belong to the timeline control while it has the focus.</description></item>
/// <item><description><b>Alt.</b> A key that holds Alt is consumed even when no command ran, so a command on Alt+key never opens the menu bar.</description></item>
/// </list>
/// <para>
/// The old filter also ran only while the main window or one of its floating dock windows was the active window. The router is attached to those windows and to no other, so a key
/// pressed in a dialog or in a tool window never reaches this gate, and the rule needs no test of its own.
/// </para>
/// <para>
/// A key stays a hotkey for the old filter when it is one of the keys of a command, and the gate asks the key bindings the same question: does this press resolve to the command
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

    private readonly Func<IEditorMode?> _getMode;
    private readonly WorkbenchKeyBindings _keys;
    private readonly IEditorFocusProbe _focus;
    private readonly Func<IInputElement?> _getFocusedElement;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorKeyGate"/> class.
    /// </summary>
    /// <param name="getMode">Returns the mode of the editor, or <see langword="null"/> while there is no editor; with no editor the gate lets every key through.</param>
    /// <param name="keys">The key bindings, which tell whether a press is the key of <c>ToggleFlyMode</c> or of <c>PreviewCamera</c>.</param>
    /// <param name="focus">Tells whether the keyboard focus is outside a text input (<see cref="TombEditorEditingFocus"/>).</param>
    /// <param name="getFocusedElement">Returns the element that has the keyboard focus, or <see langword="null"/> for the keyboard focus (<see cref="Keyboard.FocusedElement"/>); a test gives its own.</param>
    public TombEditorKeyGate(Func<IEditorMode?> getMode, WorkbenchKeyBindings keys, IEditorFocusProbe focus, Func<IInputElement?>? getFocusedElement = null)
    {
        _getMode = getMode;
        _keys = keys;
        _focus = focus;
        _getFocusedElement = getFocusedElement ?? (static () => Keyboard.FocusedElement);
    }

    /// <inheritdoc />
    public KeyGateDecision Check(KeyEventArgs e)
    {
        if (_getMode() is not { } mode)
            return KeyGateDecision.Dispatch;

        Keys keyData = EditorKeyData.From(e);

        if (mode.FlyMode && !IsKeyOf(ToggleFlyMode, e))
            return keyData.HasFlag(Keys.Alt) ? KeyGateDecision.Handle : KeyGateDecision.Ignore;

        if (mode.CameraPreviewMode != CameraPreviewType.None)
        {
            if (keyData == Keys.Escape)
            {
                mode.ToggleCameraPreview(false);

                return KeyGateDecision.Handle;
            }

            if (!IsKeyOf(PreviewCamera, e))
                return KeyGateDecision.Handle;
        }

        if (KeyboardInput.DirectionalCameraKeys.Contains(keyData))
            return KeyGateDecision.Ignore;

        if (TombEditorKeyContributor.IsTextRelevant(keyData) && !_focus.IsEditorFocused)
            return KeyGateDecision.Ignore;

        if (_getFocusedElement() is FlybyTimelineControl && IsTimelineKey(keyData))
            return KeyGateDecision.Ignore;

        return keyData.HasFlag(Keys.Alt) ? KeyGateDecision.DispatchAndHandle : KeyGateDecision.Dispatch;
    }

    // The flyby timeline has its own Delete, Space and Select all shortcuts (renumbering, single undo, playback).
    private static bool IsTimelineKey(Keys keyData)
        => keyData is Keys.Delete or Keys.Back or Keys.Space or (Keys.Control | Keys.A);

    // Does the press resolve to the command? The dispatcher reads a press as a stroke by character and a stroke by position and probes the character first; so does this.
    private bool IsKeyOf(string commandName, KeyEventArgs e)
    {
        if (e.ToKeyPress() is not { } press)
            return false;

        return IsBoundTo(commandName, press.CharacterStroke) || IsBoundTo(commandName, press.PositionStroke);
    }

    private bool IsBoundTo(string commandName, KeyStroke? stroke)
        => stroke is { } reading
            && _keys.Service.TryGetCommandId(new KeyChord(reading), context: null, out string? boundCommand)
            && string.Equals(boundCommand, commandName, StringComparison.Ordinal);
}
