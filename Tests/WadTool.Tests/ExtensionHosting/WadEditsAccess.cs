using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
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

    /// <summary>Makes what runs the work of extensions with files.</summary>
    /// <param name="scope">The services.</param>
    /// <returns>What runs it.</returns>
    public static WadFileRuns CreateFileRuns(this ToolScope scope)
    {
        var text = new LocalizationService(AppLocalization.CreateEnglish());

        return new WadFileRuns(new WadActivity(scope.Workspace, text), text);
    }

    /// <summary>Makes the edits of an extension with the name.</summary>
    /// <param name="scope">The services.</param>
    /// <param name="extension">The name of the extension.</param>
    /// <param name="notices">The notices, or <see langword="null"/> for new ones.</param>
    /// <param name="runs">What knows the run that an edit comes from, or <see langword="null"/> for new ones.</param>
    /// <returns>The edits.</returns>
    public static WadEdits CreateEdits(this ToolScope scope, string extension, ExtensionNotices? notices = null, ExtensionRuns? runs = null)
    {
        notices ??= scope.CreateNotices();

        return ActivatorUtilities.CreateInstance<WadEdits>(
            scope.Services,
            ExtensionServiceAccess.Describe(extension),
            notices,
            runs ?? new ExtensionRuns(),
            new LocalizationService(AppLocalization.CreateEnglish()),
            ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, notices));
    }

    /// <summary>Applies an edit, which ends at once on the thread of the test. A trial of it before says the same.</summary>
    /// <param name="edits">The edits.</param>
    /// <param name="title">The title.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>What became of it.</returns>
    public static WadEditOutcome Apply(this IWadEdits edits, string title, params WadChange[] changes)
    {
        var edit = new WadEdit(title, changes);
        WadEditOutcome trial = edits.CheckAsync(edit).GetAwaiter().GetResult();
        WadEditOutcome outcome = edits.ApplyAsync(edit).GetAwaiter().GetResult();

        // An edit that fails while it is made has passed its checks.
        if (outcome.Refusal != RefusalKind.Failed)
        {
            Assert.AreEqual((outcome.Kind, outcome.Refusal, outcome.Reason, outcome.RefusedChange), (trial.Kind, trial.Refusal, trial.Reason, trial.RefusedChange), "The trial.");
            CollectionAssert.AreEqual(outcome.Copied.ToArray(), trial.Copied.ToArray());
        }

        return outcome;
    }

    /// <summary>Reads what an extension keeps in a wad, which ends at once on the thread of the test.</summary>
    /// <param name="own">The data of the extension.</param>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The data.</returns>
    public static ExtensionData? Read(this IOwnWadData own, WadPlace place)
        => own.ReadAsync(place).GetAwaiter().GetResult();
}
