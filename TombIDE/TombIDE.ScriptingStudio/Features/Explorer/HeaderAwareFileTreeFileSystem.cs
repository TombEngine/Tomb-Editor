using Nickelony.Toolkit.FileOperations;
using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The disk of the explorer, except that the undo of a creation also removes a file that holds only the header the explorer wrote into it: the library removes a created file
/// only while it is empty, and a new file of the explorer is not empty any more (parity recheck P11).
/// </summary>
/// <param name="inner">The disk.</param>
/// <param name="newFiles">Tells which files hold only their header.</param>
internal sealed class HeaderAwareFileTreeFileSystem(IWritableFileTreeFileSystem inner, NewFileService newFiles) : WritableFileTreeFileSystemDecorator(inner)
{
	/// <inheritdoc/>
	public override void Delete(string path, bool onlyIfEmpty)
		=> Inner.Delete(path, onlyIfEmpty && !(Inner.FileExists(path) && newFiles.IsHeaderOnly(path)));
}
