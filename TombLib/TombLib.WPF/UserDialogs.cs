using CustomMessageBox.WPF;
using Nickelony.Toolkit.MessageBox;
using System;
using TombLib.Services;

namespace TombLib.WPF;

/// <summary>Shows themed WPF messages using framework independent dialog contracts.</summary>
public static class UserDialogs
{
    /// <summary>Shows a message owned by the corresponding application window.</summary>
    public static MessageBoxOutcome Show(IWindowOwner? owner, string message, string caption = "",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
    {
        var parent = WPFUtils.GetOwnerWindow(owner?.Handle ?? IntPtr.Zero);
        var messageButtons = Enum.Parse<CMessageBoxButtons>(buttons.ToString());
        var messageIcon = icon switch
        {
            MessageBoxIcon.Error => CMessageBoxIcon.Error,
            MessageBoxIcon.Warning => CMessageBoxIcon.Warning,
            MessageBoxIcon.Information => CMessageBoxIcon.Information,
            MessageBoxIcon.Question => CMessageBoxIcon.Question,
            _ => CMessageBoxIcon.None
        };
        var selectedButton = Enum.Parse<CMessageBoxDefaultButton>(defaultButton.ToString());
        var result = parent is null
            ? CMessageBox.Show(message, caption, messageButtons, messageIcon, selectedButton)
            : CMessageBox.Show(parent, message, caption, messageButtons, messageIcon, selectedButton);

        return GetAnswer(result, buttons);
    }

    // A box that closes without one of its buttons (the X of its title bar, Alt+F4) gives no result, and a caller that asks only for a No would go on. It counts as the button that
    // changes nothing: Cancel when the box has one, otherwise No or Abort.
    internal static MessageBoxOutcome GetAnswer(CMessageBoxResult result, MessageBoxButtons buttons) => result switch
    {
        not CMessageBoxResult.None => Enum.Parse<MessageBoxOutcome>(result.ToString()),
        _ => buttons switch
        {
            MessageBoxButtons.OK => MessageBoxOutcome.OK,
            MessageBoxButtons.YesNo => MessageBoxOutcome.No,
            MessageBoxButtons.AbortRetryIgnore => MessageBoxOutcome.Abort,
            _ => MessageBoxOutcome.Cancel
        }
    };

    /// <summary>Shows a message owned by the active application window.</summary>
    public static MessageBoxOutcome Show(string message, string caption = "", MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        => Show(null, message, caption, buttons, icon, defaultButton);

    /// <summary>Shows a message with its icon and default confirmation button.</summary>
    public static MessageBoxOutcome Show(IWindowOwner? owner, string message, string caption, MessageBoxIcon icon)
        => Show(owner, message, caption, MessageBoxButtons.OK, icon);

    /// <summary>Explains that a file path contains unsupported characters.</summary>
    public static MessageBoxOutcome NonANSIFilePathError(IWindowOwner? owner)
        => Show(owner, "Filename or path is invalid. Please use standard characters.", "Wrong filename", MessageBoxIcon.Error);

    /// <summary>Explains that an object's Lua name is already assigned.</summary>
    public static MessageBoxOutcome LuaNameAlreadyTakenError(IWindowOwner? owner)
        => Show(owner, "The value of Lua Name is already taken by another object", "Error", MessageBoxIcon.Error);
}
