using Nickelony.CodeKit.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Supplies the current text of a project file to a language, whether or not the file is open.
/// </summary>
/// <remarks>
/// The application implements it over its document store: an open document answers with its buffer, including unsaved
/// edits, and a closed file is read from disk. Languages, builders and engine integrations therefore never depend on
/// which documents are open.
/// </remarks>
public interface IDocumentSnapshotSource
{
	/// <summary>
	/// Gets the current text of a file.
	/// </summary>
	/// <param name="filePath">The absolute path of the file.</param>
	/// <param name="cancellationToken">A token that can cancel the request.</param>
	/// <returns>The text of the file, or <see langword="null"/> when the file does not exist.</returns>
	Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default);
}
