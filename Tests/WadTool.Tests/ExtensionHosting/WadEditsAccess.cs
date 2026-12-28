using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// Gets the edits of an extension over the services of WadTool without its window.
/// </summary>
internal static class WadEditsAccess
{
    /// <summary>Makes the notices that name the author of a change.</summary>
    /// <param name="scope">The services.</param>
    /// <returns>The notices.</returns>
    public static ExtensionNotices CreateNotices(this ToolScope scope)
        => new(new WadToolExtensionMessages(scope.Notifications));

    /// <summary>Makes the edits of an extension with the name.</summary>
    /// <param name="scope">The services.</param>
    /// <param name="extension">The name of the extension.</param>
    /// <param name="notices">The notices, or <see langword="null"/> for new ones.</param>
    /// <returns>The edits.</returns>
    public static WadEdits CreateEdits(this ToolScope scope, string extension, ExtensionNotices? notices = null)
    {
        notices ??= scope.CreateNotices();

        return ActivatorUtilities.CreateInstance<WadEdits>(
            scope.Services,
            ExtensionServiceAccess.Describe(extension),
            notices,
            new LocalizationService(AppLocalization.CreateEnglish()),
            ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, notices));
    }

    /// <summary>Applies an edit, which ends at once on the thread of the test.</summary>
    /// <param name="edits">The edits.</param>
    /// <param name="title">The title.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>What became of it.</returns>
    public static WadEditOutcome Apply(this IWadEdits edits, string title, params WadChange[] changes)
        => edits.ApplyAsync(new WadEdit(title, changes)).GetAwaiter().GetResult();

    /// <summary>Reads what an extension keeps in a wad, which ends at once on the thread of the test.</summary>
    /// <param name="own">The data of the extension.</param>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The data.</returns>
    public static ExtensionData? Read(this IOwnWadData own, WadPlace place)
        => own.ReadAsync(place).GetAwaiter().GetResult();
}
