using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Asks the user before an extension is installed or removed.
/// </summary>
/// <param name="boxes">Shows the questions, over the window of the options.</param>
/// <param name="text">The language of the user.</param>
/// <param name="pickFile">Lets the user pick the file, or <see langword="null"/> for the dialog of Windows.</param>
public sealed class ExtensionInstallDialogs(IMessageBoxService boxes, ILocalizationService text, Func<string?>? pickFile = null)
{
    // A name can come from any file, and it must leave the rest of the question in sight.
    private const int MaximumLength = 100;

    /// <summary>
    /// Gets the window that the user works with now.
    /// </summary>
    /// <returns>The window, or <see langword="null"/> when another program is in front.</returns>
    public static Window? FindActiveWindow()
        => Application.Current?.Windows.OfType<Window>().FirstOrDefault(static window => window.IsActive);

    /// <summary>
    /// Lets the user pick a file with an extension.
    /// </summary>
    /// <returns>The full path, or <see langword="null"/> when the user picked none.</returns>
    public string? PickFile()
        => pickFile is null
            ? FileDialogs.Pick(GetText("InstallTitle"), FileOptionKind.FileToOpen, [new FileType(GetText("FileType"), [ExtensionPackageReader.FileType])], string.Empty, FindActiveWindow())
            : pickFile();

    /// <summary>
    /// Shows what a file holds and asks whether it is installed.
    /// </summary>
    /// <param name="package">The extension.</param>
    /// <param name="installed">The version that it replaces, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the user wants it.</returns>
    public Task<bool> ConfirmInstallAsync(ExtensionPackage package, ExtensionManifest? installed)
    {
        ExtensionManifest manifest = package.Manifest;

        string message = string.Join('\n',
            Clean(manifest.Name),
            GetText("InstallVersion", manifest.Version),
            GetText("InstallAuthor", manifest.Author.Length > 0 ? Clean(manifest.Author) : GetText("UnknownAuthor")),
            GetText("InstallId", Clean(manifest.Id)),
            GetText("InstallPrograms", GetPrograms(package)),
            string.Empty,
            installed is null ? GetText("InstallNew") : GetText("InstallReplaces", installed.Version),
            GetText("InstallTrust"));

        return AskAsync(GetText("InstallTitle"), message, MessageBoxIcon.Question, new MessageBoxButton<bool>(GetText("InstallButton"), true, ModalButtonRoles.Default));
    }

    /// <summary>
    /// Asks whether an extension is removed.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="hasData">Whether it has files of its own, which can stay.</param>
    /// <returns><see langword="null"/> when the extension stays, and otherwise whether its files go too.</returns>
    public async Task<bool?> ConfirmRemoveAsync(FoundExtension extension, bool hasData)
    {
        string question = GetText("RemoveQuestion", Clean(extension.Name));

        RemoveAnswer answer = hasData
            ? await AskAsync(GetText("RemoveTitle"), $"{question}\n\n{GetText("RemoveData")}", MessageBoxIcon.Warning,
                new MessageBoxButton<RemoveAnswer>(GetText("RemoveAndKeep"), RemoveAnswer.KeepFiles, ModalButtonRoles.Default),
                new MessageBoxButton<RemoveAnswer>(GetText("RemoveWithData"), RemoveAnswer.WithFiles))
            : await AskAsync(GetText("RemoveTitle"), question, MessageBoxIcon.Warning, new MessageBoxButton<RemoveAnswer>(GetText("RemoveButton"), RemoveAnswer.KeepFiles, ModalButtonRoles.Default));

        return answer is RemoveAnswer.Cancel ? null : answer is RemoveAnswer.WithFiles;
    }

    /// <summary>
    /// Gets the names of the programs that an extension adds something to.
    /// </summary>
    /// <param name="package">The extension.</param>
    /// <returns>The names in one line.</returns>
    public static string GetPrograms(ExtensionPackage package)
        => string.Join(", ", package.Programs.Select(ExtensionManifestReader.GetProgramName));

    /// <summary>
    /// Makes one line of a text that comes from a file, so it cannot look like more lines of the question.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The line.</returns>
    public static string Clean(string value)
    {
        string line = new([.. value.Select(static character => IsText(character) ? character : ' ')]);

        return line.Length <= MaximumLength ? line : line[..MaximumLength] + "...";
    }

    // The characters that turn the direction of a text are of the category Format.
    private static bool IsText(char character)
        => char.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);

    // Cancel answers with the default of the type.
    private Task<T> AskAsync<T>(string title, string message, MessageBoxIcon icon, params MessageBoxButton<T>[] buttons)
        where T : struct
        => boxes.ShowAsync(message, title, icon, [.. buttons, new MessageBoxButton<T>(text["~Common.Cancel"], default, ModalButtonRoles.Cancel)]);

    private string GetText(string key, params object[] values)
        => values.Length == 0 ? text["~TombLib.Extensions." + key] : text.Format("~TombLib.Extensions." + key, values);

    private enum RemoveAnswer
    {
        Cancel,
        KeepFiles,
        WithFiles
    }
}
