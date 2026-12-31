#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The question before a command writes over a file that an extension named. The window in which the user chooses a file asks the same by itself.
/// </summary>
internal static class FileReplacement
{
    /// <summary>Asks whether to write over a file, when there is one.</summary>
    /// <param name="owner">The window that asks.</param>
    /// <param name="path">The full path of the file.</param>
    /// <param name="answer">The answer of the extension, or <see langword="null"/> to ask the user.</param>
    /// <param name="caption">The caption of the question, which is what the command does.</param>
    /// <returns>How the command ends, or <see langword="null"/> when it goes on.</returns>
    public static CommandEnd? Ask(IWindowOwner? owner, string path, bool? answer, string caption)
    {
        if (answer == true || !File.Exists(path))
            return null;

        if (answer == false)
            return CommandEnd.NotPossible($"The file \"{path}\" exists already.");

        return UserDialogs.Show(owner, $"The file \"{path}\" exists already.\nDo you want to replace it?", caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == MessageBoxOutcome.Yes
            ? null
            : CommandEnd.Cancelled;
    }
}
