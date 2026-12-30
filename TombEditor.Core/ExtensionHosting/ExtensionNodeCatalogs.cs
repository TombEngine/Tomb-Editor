#nullable enable

using System.IO;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Adds the node catalogs that extensions bring along to those of the program, before a level is open.
/// </summary>
/// <param name="extensions">The extensions of the program.</param>
public sealed class ExtensionNodeCatalogs(ExtensionHost extensions)
{
    /// <summary>The folder of an extension with its Lua files.</summary>
    public const string FolderName = "NodeCatalogs";

    /// <summary>Adds the catalogs of the extensions that run.</summary>
    public void AddRunning()
    {
        foreach (RunningExtension running in extensions.Running)
            Add(running.Manifest, running.Folder);
    }

    /// <summary>Looks for the extensions and adds the catalogs of those that are turned on, without running code of them.</summary>
    public void AddTurnedOn()
    {
        extensions.Find();

        ExtensionLinks links = extensions.Links;

        foreach (FoundExtension found in extensions.Found.Where(found => found.Problem is null && extensions.IsTurnedOn(found) && !links.FindProblems(found).Any(static problem => problem.KeepsFromStarting)))
            Add(found.Manifest!, found.Folder);
    }

    private static void Add(ExtensionManifest manifest, string folder)
        => ScriptingUtils.AddNodeCatalogs(manifest.Id, Path.Combine(folder, FolderName));
}
