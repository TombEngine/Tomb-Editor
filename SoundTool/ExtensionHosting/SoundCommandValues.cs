#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using SoundTool.Commands;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Describes the values of the commands of SoundTool that an extension can run with some: the ones that open a file take its path, and then show no file dialog.
/// </summary>
/// <param name="text">The texts of SoundTool.</param>
internal sealed class SoundCommandValues(ILocalizationService text)
{
    /// <summary>
    /// Describes the values of each command.
    /// </summary>
    /// <returns>The values, by command.</returns>
    public IEnumerable<ProgramCommandValues> GetAll()
    {
        string[] ids = [SoundToolCommandIds.FileOpen, SoundToolCommandIds.ReferenceLoad];

        return ids.Select(id => new ProgramCommandValues(id, () => [new FileOption("path", text["~SoundTool.Commands.ValuePath"])]));
    }
}
