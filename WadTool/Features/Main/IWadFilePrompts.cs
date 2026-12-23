#nullable enable

using Nickelony.Toolkit.MessageBox;
using TombLib.LevelData;
using TombLib.Utils;

namespace WadTool.Features.Main;

/// <summary>
/// The questions that the file operations of the main window ask before they run: what happens to unsaved changes, which wad to open, where to save, the game version of a new wad
/// and the reference level to load. A test registers a fake that answers them.
/// </summary>
public interface IWadFilePrompts
{
    /// <summary>Gets what answers the questions of a wad while it loads: the files that a legacy wad refers to and that are not where it says.</summary>
    IDialogHandler LoadQuestions { get; }

    /// <summary>Asks whether the changes of the destination should be saved before the wad is replaced or the program closes.</summary>
    /// <returns><see cref="MessageBoxOutcome.Yes"/> to save, <see cref="MessageBoxOutcome.No"/> to discard and <see cref="MessageBoxOutcome.Cancel"/> to stop.</returns>
    MessageBoxOutcome AskToSaveChanges();

    /// <summary>Asks for a wad to open.</summary>
    /// <param name="previousPath">The file that the wad of that kind has now, or <see langword="null"/>.</param>
    /// <param name="destination"><see langword="true"/> for the destination wad, <see langword="false"/> for the source wad.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    string? PickWadToOpen(string? previousPath, bool destination);

    /// <summary>Asks for the file to save a wad to.</summary>
    /// <param name="currentPath">The file that the wad has now, or <see langword="null"/>.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    string? PickWadToSave(string? currentPath);

    /// <summary>Asks whether a save may replace the file of the wad, which something else wrote since the wad was opened from it or saved to it.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> to replace what the file holds; <see langword="false"/> to save nothing.</returns>
    bool ConfirmReplaceChangedFile(string path);

    /// <summary>Tells the user that a wad could not be saved, in a box that stays until it is closed, because the changes are only in the program.</summary>
    /// <param name="path">The file that could not be written.</param>
    /// <param name="reason">What went wrong.</param>
    void ShowSaveError(string path, string reason);

    /// <summary>Asks for the game version of a new wad.</summary>
    /// <returns>The version, or <see langword="null"/> when the user cancels.</returns>
    TRVersion.Game? PickNewWadGameVersion();

    /// <summary>Asks for the Tomb Editor project to load as the reference level.</summary>
    /// <returns>The project file, or <see langword="null"/> when the user cancels.</returns>
    string? PickReferenceLevel();
}
