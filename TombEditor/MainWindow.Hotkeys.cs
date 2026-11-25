#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Linq;
using System.Windows.Interop;
using TombEditor.Features.FlybyTimeline.UI;
using TombLib.WPF;
using TombLib.WPF.Input;

namespace TombEditor
{
    public partial class MainWindow
    {
        private void InstallHotkeyFilter() => ComponentDispatcher.ThreadFilterMessage += OnThreadFilterMessage;

        private void RemoveHotkeyFilter() => ComponentDispatcher.ThreadFilterMessage -= OnThreadFilterMessage;

        private void OnThreadFilterMessage(ref MSG message, ref bool handled)
        {
            if (handled || message.message is not (0x0100 or 0x0104))
                return;

            Keys keyData = (Keys)(int)message.wParam | KeyboardState.ModifierKeys;
            handled = HandleHotkey(keyData);
        }

        /// <summary>
        /// WPF-shell port of <c>FormMain.ProcessCmdKey</c>. Returns <see langword="true"/> to swallow
        /// the key (so it is not processed further), mirroring the legacy return values.
        /// </summary>
        private bool HandleHotkey(Keys keyData)
        {
            // Only act when this window or one of its floating dock windows is the active one; modal dialogs
            // and other windows handle their own keys (the legacy ProcessCmdKey was scoped to FormMain in the
            // same way). A floating dock window is part of the main window, so its keys follow the same path.
            bool floatingDockWindowActive = !IsActive && IsFloatingDockWindowActive();

            if (!IsActive && !floatingDockWindowActive)
                return false;

            // Disable all hotkeys in fly mode except ToggleFlyMode; the Alt key is swallowed so the menu bar does not activate.
            if (_editor.FlyMode && !_editor.Configuration.UI_Hotkeys["ToggleFlyMode"].Contains(keyData))
                return keyData.HasFlag(Keys.Alt);

            if (_editor.CameraPreviewMode != CameraPreviewType.None)
            {
                if (keyData == Keys.Escape)
                {
                    _editor.ToggleCameraPreview(false);
                    return true;
                }

                // Disable all hotkeys in camera preview mode except PreviewCamera
                if (!_editor.Configuration.UI_Hotkeys["PreviewCamera"].Contains(keyData))
                    return true;
            }

            // Don't process reserved camera keys
            if (KeyboardInput.DirectionalCameraKeys.Contains(keyData))
                return false;

            // Don't process one-key and shift hotkeys if we're focused on a control which allows text input
            if (FocusedControlSupportsTextInput(keyData))
                return false;

            // The flyby timeline has its own Delete, Space and Select all shortcuts (renumbering, single undo, playback).
            if (FocusedTimelineHandlesKey(keyData))
                return false;

            CommandHandler.ExecuteHotkey(new CommandArgs
            {
                Editor = _editor,
                KeyData = keyData,
                Window = floatingDockWindowActive ? this.GetWin32Window() : WPFUtils.GetWindowOwner()
            });

            // Don't open menus with the alt key
            if (keyData.HasFlag(Keys.Alt))
                return true;

            return false;
        }

        private static bool FocusedTimelineHandlesKey(Keys keyData)
            => System.Windows.Input.Keyboard.FocusedElement is FlybyTimelineControl
                && keyData is Keys.Delete or Keys.Back or Keys.Space or (Keys.Control | Keys.A);

        /// <summary>
        /// Returns <see langword="true"/> when a floating dock window (a toolbox pulled out of the main
        /// window, or the popped-out 3D / 2D view) is the active window.
        /// </summary>
        private bool IsFloatingDockWindowActive()
            => dockManager.FloatingWindows.Any(window => window.IsActive)
            || editorDockManager.FloatingWindows.Any(window => window.IsActive);

        /// <summary>
        /// WPF-aware equivalent of <c>KeyboardInput.IsEditingText</c>: returns
        /// <see langword="true"/> when the focused element is a text-entry control that should
        /// receive the key as input instead of having it trigger a hotkey.
        /// </summary>
        private static bool FocusedControlSupportsTextInput(Keys keyData)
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
            return System.Windows.Input.Keyboard.FocusedElement is
                System.Windows.Controls.Primitives.TextBoxBase or
                System.Windows.Controls.PasswordBox or
                System.Windows.Controls.ComboBox;
        }

    }
}
