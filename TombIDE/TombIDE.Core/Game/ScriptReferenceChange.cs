using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// A change of the name of a picture in a script that the Game page asks for (plan step 8.2b, decision Q4). The Scripting Studio of the session applies it to the document, open or not,
/// so that a game flow file that is open stays in step and the change is one undo step there.
/// </summary>
/// <param name="File">The full path of the script.</param>
/// <param name="Locator">Where the script names the picture.</param>
/// <param name="OldValue">The name that the script names now, or <see langword="null"/> when it names none (the name is added).</param>
/// <param name="NewValue">The new name, or <see langword="null"/> to remove the name again.</param>
public sealed record ScriptReferenceChange(string File, ScriptReferenceLocator Locator, string? OldValue, string? NewValue);

/// <summary>
/// Changes the name of a picture in a script. It is part of what the pages of a session ask of the scripts of the project (<c>ISessionScriptRequests</c>).
/// </summary>
public interface IScriptReferenceChanger
{
	/// <summary>
	/// Changes the name of a picture in a script.
	/// </summary>
	/// <param name="change">The change.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>
	/// <see langword="true"/> when the script names the picture as it should now (it was changed, or it said so already); <see langword="false"/> when the change cannot be made: the
	/// script is not there, it names another picture than the change expects, or it has no place for the name.
	/// </returns>
	Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether a script is open in the Scripting Studio with changes that are not saved. A change of the name of a picture in such a script stays in the editor and not on disk, where the
	/// page and the game read it, so the page refuses to change a picture whose script is in this state.
	/// </summary>
	/// <param name="file">The full path of the script.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the script is open and has unsaved changes; <see langword="false"/> otherwise, and always when there is no studio (the file is changed itself).</returns>
	Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);
}

/// <summary>
/// Changes the name in the file of the script itself, atomically. It is used where no studio answers the requests of the session; a studio edits the document instead. The file is read
/// as UTF-8 and nothing else: a script in another encoding (an ANSI code page, UTF-16) is not changed, since writing it back as UTF-8 would corrupt its characters, so the change is refused with an
/// <see cref="ImageSlotException"/> (<see cref="ImageSlotProblem.ScriptEncoding"/>), which says why.
/// </summary>
public sealed class FileScriptReferenceChanger : IScriptReferenceChanger
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
	private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);
	private static readonly UTF8Encoding s_strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	private readonly AtomicFileWriter _writer = new();

	/// <inheritdoc/>
	public async Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
	{
		if (!File.Exists(change.File))
			return false;

		byte[] bytes = await File.ReadAllBytesAsync(change.File, cancellationToken).ConfigureAwait(false);
		bool hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
		string text;

		try
		{
			text = s_strict.GetString(bytes, hasBom ? 3 : 0, bytes.Length - (hasBom ? 3 : 0));
		}
		catch (DecoderFallbackException exception)
		{
			// The script is not UTF-8 (an ANSI code page, UTF-16): the reason is told, since "names another picture" would be the wrong one.
			s_logger.Warn(exception, "The script {0} is not a UTF-8 text file, so the name of a picture in it is not changed.", change.File);

			throw new ImageSlotException(ImageSlotProblem.ScriptEncoding, "The script " + Path.GetFileName(change.File) + " is not a UTF-8 text file.", exception) { Detail = Path.GetFileName(change.File) };
		}

		IReadOnlyList<ScriptTextEdit>? edits = ScriptReferenceEditor.Compute(text, change.Locator, change.OldValue, change.NewValue);

		if (edits is null)
			return false;

		if (edits.Count == 0)
			return true;

		byte[] changed = s_utf8.GetBytes(ScriptReferenceEditor.Apply(text, edits));

		if (hasBom)
			changed = [0xEF, 0xBB, 0xBF, .. changed];

		(await _writer.WriteAsync(change.File, changed, AtomicWriteOptions.Default, cancellationToken).ConfigureAwait(false)).ThrowIfNotWritten(change.File, cancellationToken);

		return true;
	}
}
