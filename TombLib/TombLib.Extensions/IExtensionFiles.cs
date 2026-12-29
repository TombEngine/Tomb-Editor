namespace TombLib.Extensions;

/// <summary>
/// Tells the extension where its files are.
/// Only the program implements it, and a later version can add members.
/// </summary>
public interface IExtensionFiles
{
    /// <summary>Gets the folder of the extension, with its DLL. Only read there, because the user replaces the folder with that of a new version.</summary>
    string ProgramFolder { get; }

    /// <summary>Gets the folder for the files that the extension writes, which stays when the extension is replaced. It exists. Every program in which the extension runs has the same one.</summary>
    string DataFolder { get; }
}
