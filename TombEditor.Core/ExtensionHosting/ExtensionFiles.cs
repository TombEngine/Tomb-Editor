using System.IO;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The folders of one extension.
/// </summary>
/// <param name="programFolder">The full path of the folder of the extension.</param>
/// <param name="dataFolder">The full path of the folder for the files that it writes, which is made at the first use.</param>
internal sealed class ExtensionFiles(string programFolder, string dataFolder) : IExtensionFiles
{
    /// <inheritdoc />
    public string ProgramFolder => programFolder;

    /// <inheritdoc />
    public string DataFolder => Directory.CreateDirectory(dataFolder).FullName;
}
