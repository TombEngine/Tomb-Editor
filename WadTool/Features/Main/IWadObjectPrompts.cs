#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using TombLib.Wad;

namespace WadTool.Features.Main;

/// <summary>
/// The questions that the object operations of the main window ask before they change the destination wad: the confirmation of a deletion, a slot, and the questions of a copy. A test
/// registers a fake that answers them.
/// </summary>
public interface IWadObjectPrompts
{
    /// <summary>Asks whether the selected objects should be deleted.</summary>
    /// <param name="count">The number of objects, which the question names.</param>
    /// <returns><see langword="true"/> when the user agrees.</returns>
    bool ConfirmDeleteObjects(int count);

    /// <summary>Asks for a slot of the destination wad, for a new object, a moved object or a copy.</summary>
    /// <param name="wad">The wad whose free slots the dialog offers.</param>
    /// <param name="currentId">The slot that the dialog starts on.</param>
    /// <param name="alreadyChosen">The slots that an earlier answer of the same run took, which the dialog hides; <see langword="null"/> for none.</param>
    /// <param name="allowedIds">The slots that the dialog may offer; <see langword="null"/> for every free slot.</param>
    /// <returns>The slot, or <see langword="null"/> when the user cancels.</returns>
    IWadObjectId? PickSlot(Wad2 wad, IWadObjectId currentId, List<uint>? alreadyChosen, IEnumerable<uint>? allowedIds);

    /// <summary>Asks whether an occupied slot of the destination should be replaced by the object that is copied into it.</summary>
    /// <param name="question">The text of the question, which names the slot.</param>
    /// <returns><see cref="MessageBoxOutcome.Yes"/> to replace, <see cref="MessageBoxOutcome.No"/> to choose another slot and <see cref="MessageBoxOutcome.Cancel"/> to stop.</returns>
    MessageBoxOutcome AskReplaceOccupiedSlot(string question);

    /// <summary>Asks whether a wad should be converted to the newer engine although some of its content is lost.</summary>
    /// <param name="question">The text of the question, which names what is lost.</param>
    /// <returns><see langword="true"/> to convert it.</returns>
    bool ConfirmConversionLosses(string question);

    /// <summary>
    /// Tells the user why a copy cannot use a slot: the slot window gave a slot that an earlier object of the same copy took, an object has no allowed slot left, or the engine of
    /// the destination has no counterpart of the object.
    /// </summary>
    /// <param name="message">The text, which names the slot or the object.</param>
    void TellSlotUnavailable(string message);

    /// <summary>Asks whether the character object of a legacy wad, which the newer engine cannot use, should be replaced by the one of the reference wad when it is copied.</summary>
    /// <returns><see langword="true"/> to replace it.</returns>
    bool AskReplaceIncompatibleLara();

    /// <summary>Tells the user that the reference wad is missing, so the character object is copied as it is and does not work in the newer engine.</summary>
    void WarnReferenceWadMissing();
}
