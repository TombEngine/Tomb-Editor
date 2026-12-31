using Keys = TombLib.Input.EditorKey;
using System.Windows;
using TombEditor.Features.FlybyTimeline.UI;
using TombLib.WPF.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The decisions of the legacy key filter of the main window (<c>HandleHotkey</c>), copied statement by statement over
/// plain inputs, so the gate of the router is tested against what the filter did and not against a second reading of it.
/// </summary>
/// <remarks>
/// The copy keeps the expressions as they were written, among them the bit test of the text rule and the precedence of the timeline test. What the original reads from the editor and from the
/// WPF focus comes in as arguments, and what it does (leaving the preview, running the hotkey commands) comes out as the result.
/// </remarks>
internal static class LegacyKeyFilterOracle
{
    /// <summary>What the legacy filter did with a key.</summary>
    /// <param name="Swallowed"><see langword="true"/> when the filter returned <see langword="true"/>, so the key went no further.</param>
    /// <param name="RanHotkeys"><see langword="true"/> when the filter called <c>CommandHandler.ExecuteHotkey</c>.</param>
    /// <param name="LeftPreview"><see langword="true"/> when the filter ended the camera preview.</param>
    public readonly record struct Decision(bool Swallowed, bool RanHotkeys, bool LeftPreview);

    /// <summary>Runs the filter for a key.</summary>
    /// <param name="keyData">The key with its modifiers, as <c>(Keys)wParam | KeyboardState.ModifierKeys</c>.</param>
    /// <param name="flyMode">The <c>FlyMode</c> of the editor.</param>
    /// <param name="previewMode"><see langword="true"/> when the <c>CameraPreviewMode</c> of the editor is not <c>None</c>.</param>
    /// <param name="isToggleFlyModeKey">Whether <c>UI_Hotkeys["ToggleFlyMode"]</c> holds the key.</param>
    /// <param name="isPreviewCameraKey">Whether <c>UI_Hotkeys["PreviewCamera"]</c> holds the key. The callers also pass the key of <c>ToggleFlyMode</c>, which the filter swallowed during a preview.</param>
    /// <param name="focused">The element with the keyboard focus.</param>
    /// <returns>What the filter did.</returns>
    public static Decision Run(Keys keyData, bool flyMode, bool previewMode, bool isToggleFlyModeKey, bool isPreviewCameraKey, IInputElement? focused)
    {
        // Disable all hotkeys in fly mode except ToggleFlyMode; the Alt key is swallowed so the menu bar does not activate.
        if (flyMode && !isToggleFlyModeKey)
            return new Decision(keyData.HasFlag(Keys.Alt), false, false);

        if (previewMode)
        {
            if (keyData == Keys.Escape)
                return new Decision(true, false, true);

            // Disable all hotkeys in camera preview mode except PreviewCamera
            if (!isPreviewCameraKey)
                return new Decision(true, false, false);
        }

        // Don't process reserved camera keys
        if (KeyboardInput.DirectionalCameraKeys.Contains(keyData))
            return new Decision(false, false, false);

        // Don't process one-key and shift hotkeys if we're focused on a control which allows text input
        if (FocusedControlSupportsTextInput(keyData, focused))
            return new Decision(false, false, false);

        // The flyby timeline has its own Delete, Space and Select all shortcuts (renumbering, single undo, playback).
        if (FocusedTimelineHandlesKey(keyData, focused))
            return new Decision(false, false, false);

        // Don't open menus with the alt key
        return new Decision(keyData.HasFlag(Keys.Alt), true, false);
    }

    private static bool FocusedTimelineHandlesKey(Keys keyData, IInputElement? focused)
        => focused is FlybyTimelineControl
        && keyData is Keys.Delete or Keys.Back or Keys.Space or (Keys.Control | Keys.A);

    private static bool FocusedControlSupportsTextInput(Keys keyData, IInputElement? focused)
    {
        bool textRelevantKey =
            keyData.HasFlag(Keys.Control | Keys.A) ||
            keyData.HasFlag(Keys.Control | Keys.X) ||
            keyData.HasFlag(Keys.Control | Keys.C) ||
            keyData.HasFlag(Keys.Control | Keys.V) ||
            (!keyData.HasFlag(Keys.Control) && !keyData.HasFlag(Keys.Alt));

        if (!textRelevantKey)
            return false;

        // Lists and grids do not block hotkeys: the legacy DarkListView panels (Objects in room, Trigger list) did not either.
        return focused is
            System.Windows.Controls.Primitives.TextBoxBase or
            System.Windows.Controls.PasswordBox or
            System.Windows.Controls.ComboBox;
    }
}
