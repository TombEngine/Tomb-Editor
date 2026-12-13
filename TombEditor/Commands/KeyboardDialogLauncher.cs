#nullable enable

using Nickelony.Toolkit.KeyBindings;
using NLog;
using System;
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

    /// <summary>
    /// Reads the file of the keys again and shows the dialog. A failure is shown to the user and the dialog opens over what is in force.
    /// </summary>
    /// <param name="editor">The editor, which shows messages.</param>
    /// <param name="owner">The owner window of the dialog.</param>
    /// <param name="keys">The key bindings.</param>
    /// <param name="messages">Tells the user a failure.</param>
    /// <param name="getRejectionReason">Returns why the file of the keys was refused, or <see langword="null"/>; it is the reason that a failed save names. A test gives none.</param>
    /// <returns>A task that ends when the dialog is on the screen. It never faults.</returns>
    public static async Task ShowAsync(Editor editor, IWindowOwner owner, WorkbenchKeyBindings keys, IMessageService messages, Func<string?>? getRejectionReason = null)
    {
        try
        {
            // The reload takes the turn on the file, which waits for another instance that is writing it: not on the thread of the window.
            KeyBindingOutcome outcome = await Task.Run(() => keys.Service.ReloadAsync());

            if (outcome is not KeyBindingOutcome.Succeeded)
                s_logger.Warn("The key file could not be read again ({0}), so the dialog edits the keys in force.", outcome);

            getRejectionReason ??= static () => ServiceLocator.GetService<SharedKeyBindingOverrideStore>()?.RejectionReason;

            DialogHost.Show(new KeyboardLayoutWindowViewModel(new KeyBindingEditSession(keys, getRejectionReason), messages), owner);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Error(exception, "The keyboard dialog could not be opened.");
            editor.SendMessage("The keyboard dialog could not be opened: " + exception.Message, PopupType.Error);
        }
    }
}
