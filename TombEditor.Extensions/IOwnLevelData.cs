using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Reads what the extension keeps in the file of the open level, such as groups and notes of the rooms, or the settings of a generator that can run again. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ChangeOwnData"/> changes it as a part of an edit. The data belongs to the level and is saved with it, also in backups, and compiled levels have nothing of it. Rooms and objects that are copied into
/// another level take none of it along. Other extensions do not see it.
/// </para>
/// <para>
/// The ids and the numbers of rooms and objects are other ones when the level is opened again. So the data names them by their place in the lists <see cref="ChangeOwnData.Rooms"/> and
/// <see cref="ChangeOwnData.Objects"/>, which the editor keeps right, also while the extension is not there.
/// </para>
/// <para>
/// An undo or a redo can change the data, and another level has its own. So read it again when <see cref="IOpenLevel.Opened"/> or <see cref="IOpenLevel.Changed"/> is raised; that is quick, and data that did not change is
/// equal.
/// </para>
/// </remarks>
public interface IOwnLevelData
{
    /// <summary>Reads the data.</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The data as it is then, or <see langword="null"/> when the extension keeps nothing in the level or no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<OwnLevelData?> ReadAsync(CancellationToken cancellationToken = default);
}
