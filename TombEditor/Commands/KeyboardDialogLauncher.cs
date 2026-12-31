#nullable enable

using Nickelony.Toolkit.KeyBindings;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Features.Dialogs.KeyboardLayout;
using TombEditor.Notifications;
using TombLib.Extensions.Hosting;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// Opens the keyboard dialog over the keys in force: the key bindings read the file of the keys again first, so a key that another instance of the editor changed meanwhile is the one that the dialog
/// shows and edits.
/// </summary>
public static class KeyboardDialogLauncher
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static int s_isOpening;

    /// <summary>
    /// Reads the file of the keys again and shows the dialog. A failure is shown to the user and the dialog opens over the keys in force. While the dialog is being opened or is open, a second call does nothing.
    /// </summary>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="owner">The owner window of the dialog, or <see langword="null"/> for none.</param>
    /// <param name="keys">The key bindings.</param>
    /// <param name="extensionCommands">The commands of the extensions, which the dialog lists after those of the editor.</param>
    /// <param name="messages">Tells the user a failure.</param>
    /// <param name="localization">The localization service, which words what the user is told.</param>
    /// <returns>A task that ends when the dialog is closed, with how it ended. It never faults.</returns>
    public static Task<CommandEnd> ShowAsync(INotificationService notifications, IWindowOwner? owner, WorkbenchKeyBindings keys, IEnumerable<ExtensionCommandEntry> extensionCommands, IMessageService messages, ILocalizationService localization)
        => ShowAsync(notifications, owner, keys, extensionCommands, messages, static (dialog, window) => DialogHost.Show(dialog, window), localization);

    /// <summary>
    /// Reads the file of the keys again and shows the dialog with a delegate; the delegate of a test does not open a window.
    /// </summary>
    /// <param name="notifications">Shows messages to the user.</param>
    /// <param name="owner">The owner window of the dialog, or <see langword="null"/> for none.</param>
    /// <param name="keys">The key bindings.</param>
    /// <param name="extensionCommands">The commands of the extensions, which the dialog lists after those of the editor.</param>
    /// <param name="messages">Tells the user a failure.</param>
    /// <param name="show">Shows the dialog, modally.</param>
    /// <param name="localization">The localization service, which words what the user is told and which the dialog uses.</param>
    /// <returns>A task that ends when the dialog was shown, with how it ended. It never faults.</returns>
    internal static async Task<CommandEnd> ShowAsync(INotificationService notifications, IWindowOwner? owner, WorkbenchKeyBindings keys, IEnumerable<ExtensionCommandEntry> extensionCommands, IMessageService messages, Action<KeyboardLayoutWindowViewModel, IWindowOwner?> show, ILocalizationService localization)
    {
        // The reload can wait for the turn on the file, and the dialog is modal: a second command while either is under way would stack a second dialog on the first.
        if (Interlocked.Exchange(ref s_isOpening, 1) == 1)
            return CommandEnd.NotPossible("The window of the keyboard shortcuts is open already.");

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
                messages.ShowError(localization.Format("~TombEditor.KeyboardLayout.RefusedFileNotice", reason));
            }

            var dialog = new KeyboardLayoutWindowViewModel(new KeyBindingEditSession(keys, () => keys.RejectionReason), extensionCommands, messages, localization);

            show(dialog, owner);

            return CommandEnd.FromWindow(dialog.DialogResult == true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard dialog could not be opened.");

            string message = DescribeOpenFailure(localization, exception);

            notifications.NotifyOrClear(message, PopupType.Error);

            return CommandEnd.Failed(message);
        }
        finally
        {
            _ = Interlocked.Exchange(ref s_isOpening, 0);
        }
    }

    // The words of the failure come from the language file, and a failure to find them must not fault a task that never faults.
    private static string DescribeOpenFailure(ILocalizationService localization, Exception exception)
    {
        try
        {
            return localization.Format("~TombEditor.KeyboardLayout.OpenFailed", exception.Message);
        }
        catch (Exception formatting) when (formatting is not OutOfMemoryException)
        {
            s_logger.Warn(formatting, "The words of the failure to open the keyboard dialog could not be found.");

            return "The keyboard dialog could not be opened: " + exception.Message;
        }
    }
}
