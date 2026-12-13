#nullable enable

using Nickelony.Toolkit.KeyBindings;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Keys;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// Opens the keyboard dialog over the keys in force: the key bindings read the file of the keys again first, so a key that another instance of the editor changed meanwhile is the one that the dialog
/// shows and edits (DECISIONS H.29; the old XML store followed the configuration watcher).
/// </summary>
public static class KeyboardDialogLauncher
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static int s_isOpening;

    /// <summary>
    /// Reads the file of the keys again and shows the dialog. A failure is shown to the user and the dialog opens over the keys in force. While the dialog is being opened or is open, a second call does nothing.
    /// </summary>
    /// <param name="editor">The editor, which shows messages.</param>
    /// <param name="owner">The owner window of the dialog.</param>
    /// <param name="keys">The key bindings.</param>
    /// <param name="messages">Tells the user a failure.</param>
    /// <returns>A task that ends when the dialog is on the screen. It never faults.</returns>
    public static Task ShowAsync(Editor editor, IWindowOwner owner, WorkbenchKeyBindings keys, IMessageService messages)
        => ShowAsync(editor, owner, keys, messages, static (dialog, window) => DialogHost.Show(dialog, window));

    /// <summary>
    /// Reads the file of the keys again and shows the dialog with a delegate; the delegate of a test does not open a window.
    /// </summary>
    /// <param name="editor">The editor, which shows messages.</param>
    /// <param name="owner">The owner window of the dialog.</param>
    /// <param name="keys">The key bindings.</param>
    /// <param name="messages">Tells the user a failure.</param>
    /// <param name="show">Shows the dialog, modally.</param>
    /// <param name="localization">The localization service of the dialog, or <see langword="null"/> for the one of the application.</param>
    /// <returns>A task that ends when the dialog was shown. It never faults.</returns>
    internal static async Task ShowAsync(Editor editor, IWindowOwner owner, WorkbenchKeyBindings keys, IMessageService messages, Action<KeyboardLayoutWindowViewModel, IWindowOwner> show, ILocalizationService? localization = null)
    {
        // The reload can wait for the turn on the file, and the dialog is modal: a second command while either is under way would stack a second dialog on the first.
        if (Interlocked.Exchange(ref s_isOpening, 1) == 1)
            return;

        try
        {
            // The reload takes the turn on the file, which waits for another instance that is writing it: not on the thread of the window.
            KeyBindingOutcome outcome = await Task.Run(() => keys.ReloadAsync());

            if (outcome is not KeyBindingOutcome.Succeeded)
                s_logger.Warn("The key file could not be read again ({0}), so the dialog edits the keys in force.", outcome);

            // A refused file refuses every save: the user learns it before editing, not when OK throws the edits away.
            if (keys.RejectionReason is { } reason)
            {
                s_logger.Warn("The key file is refused ({0}); the dialog opens over the keys in force and cannot save.", reason);
                messages.ShowError(ServiceLocator.ResolveService(localization).Format("~TombEditor.KeyboardLayout.RefusedFileNotice", reason));
            }

            show(new KeyboardLayoutWindowViewModel(new KeyBindingEditSession(keys, () => keys.RejectionReason), messages, localization), owner);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard dialog could not be opened.");
            editor.SendMessage("The keyboard dialog could not be opened: " + exception.Message, PopupType.Error);
        }
        finally
        {
            _ = Interlocked.Exchange(ref s_isOpening, 0);
        }
    }
}
