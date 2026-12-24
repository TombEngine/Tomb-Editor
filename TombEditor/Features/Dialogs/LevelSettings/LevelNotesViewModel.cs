#nullable enable

using System;
using System.IO;
using TombLib.AgentNotes;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>
/// The notes of a level for AI agents, on the page "AI agents" of the level settings. They are a file of their own and no part of the level, so undo does not take them back; the window
/// writes them when the user applies the settings, and drops them when the user cancels.
/// </summary>
public sealed class LevelNotesViewModel
{
    private readonly IMessageService _messages;
    private readonly ILocalizationService _localization;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelNotesViewModel"/> class.
    /// </summary>
    /// <param name="levelFile">The file of the level, empty when the level was never saved.</param>
    /// <param name="messages">Asks about a file that something else changed.</param>
    /// <param name="localization">The texts of the window.</param>
    public LevelNotesViewModel(string? levelFile, IMessageService messages, ILocalizationService localization)
    {
        _messages = messages;
        _localization = localization;

        Document = new AgentNotesDocument(AgentNotesOwner.Level, levelFile);
    }

    /// <summary>Gets the notes as the user edits them.</summary>
    public AgentNotesDocument Document { get; }

    /// <summary>
    /// Writes the notes when they changed, and asks before it replaces a file that something else changed.
    /// </summary>
    /// <returns><see langword="true"/> when the window goes on; <see langword="false"/> when the user wants to look at the notes first.</returns>
    public bool TrySave()
    {
        try
        {
            if (Document.Save())
                return true;

            if (!_messages.ShowConfirmation(_localization["NotesOutsideChange"], _localization["NotesCaption"], defaultValue: false, isRisky: true))
                return false;

            Document.KeepText();

            return Document.Save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return _messages.ShowConfirmation(_localization.Format("NotesNotSaved", exception.Message), _localization["NotesCaption"], defaultValue: false);
        }
    }
}
