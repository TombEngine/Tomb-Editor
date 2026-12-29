#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Describes the values of the commands of WadTool that an extension can run with some: the ones that open a file take its path, and then show no file dialog.
/// </summary>
/// <param name="text">The texts of WadTool.</param>
internal sealed class WadCommandValues(ILocalizationService text)
{
    /// <summary>
    /// Describes the values of each command.
    /// </summary>
    /// <returns>The values, by command.</returns>
    public IEnumerable<ProgramCommandValues> GetAll()
    {
        string[] ids = [WadToolCommandIds.FileOpenDestination, WadToolCommandIds.FileOpenSource, WadToolCommandIds.ReferenceLoad];

        return ids.Select(id => new ProgramCommandValues(id, () => [new FileOption("path", text["~WadToolCommands.ValuePath"])]));
    }
}
