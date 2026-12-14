using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The seam that the command groups share: a group claims the legacy ids of its commands and declares them itself, the legacy contributor leaves them out, each id is in the catalog once, and
/// the cores of a group are Actions that show nothing. The tests use a stand-in group over the Windows commands, which no real group claims.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandGroupSeamTests
{
    private static readonly string[] s_standInIds = ["standin.echo", "standin.refuse", "standin.invalid", "standin.fail"];

    [TestMethod]
    public void AGroupDeclaresItsLegacyIdsItself_SoTheCatalogHoldsEachIdOnce_WithTheDescriptorTheLegacyContributorMakes()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var plain = GroupHostRig.Create(editor);
            using var grouped = GroupHostRig.Create(editor, configure: AddStandIn);

            string[] claimed = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Windows).Select(static command => command.Name)];
            string[] plainIds = [.. plain.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];
            string[] groupedIds = [.. grouped.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

            Assert.IsTrue(claimed.Length > 10, "The stand-in claims the Windows commands.");
            Assert.AreEqual(groupedIds.Length, groupedIds.Distinct(StringComparer.Ordinal).Count(), "No id is declared twice.");
            CollectionAssert.AreEquivalent(plainIds.Concat(s_standInIds).ToArray(), groupedIds, "The group adds its cores and no legacy id.");
            CollectionAssert.AreEquivalent(claimed, grouped.Services.GetServices<ICommandGroup>().Single().ClaimedIds.ToArray());

            foreach (string id in claimed)
            {
                Assert.IsTrue(plain.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? expected), id);
                Assert.IsTrue(grouped.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? actual), id);
                Assert.AreEqual(expected.Title, actual.Title, id);
                Assert.AreEqual(expected.Category, actual.Category, id);
                Assert.AreEqual(CommandKind.Interactive, actual.Kind, id + ": a legacy id stays Interactive.");
                Assert.AreEqual(expected.IsCheckable, actual.IsCheckable, id);
                Assert.IsNull(actual.GetUnavailableReason(), id + ": the old rules gate the surfaces only (H.39).");
                Assert.IsTrue(actual.IsSupported(), id);
            }
        });
    }

    [TestMethod]
    public void TheLegacyContributorLeavesOutWhatAGroupClaims()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var grouped = GroupHostRig.Create(editor, configure: AddStandIn);

            var legacy = grouped.Services.GetServices<ICommandContributor>().OfType<LegacyCommandContributor>().Single();
            string[] claimed = [.. grouped.Services.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds)];
            string[] declared = [.. legacy.CreateCommands(grouped.Host).Select(static descriptor => descriptor.Id)];

            Assert.AreEqual(CommandHandler.Commands.Count() - claimed.Length, declared.Length);
            Assert.AreEqual(0, declared.Intersect(claimed).Count());
        });
    }

    [TestMethod]
    public void ARunOfAClaimedLegacyIdRunsTheLegacyBody()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var grouped = GroupHostRig.Create(editor, configure: AddStandIn);
            var toggled = new List<string>();

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.ToolWindowToggleEvent toggle)
                    toggled.Add(toggle.Name);
            };

            Assert.AreEqual(CommandRunOutcome.Completed, grouped.Run("ShowTriggerList").Outcome);
            CollectionAssert.AreEqual(new[] { "TriggerList" }, toggled);
        });
    }

    [TestMethod]
    public void TheCoresAreActionsThatTurnTheExceptionsOfTheStateIntoTheOutcomes()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var grouped = GroupHostRig.Create(editor, configure: AddStandIn);

            foreach (string id in s_standInIds)
            {
                Assert.IsTrue(grouped.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(CommandKind.Action, descriptor.Kind, id);
            }

            CommandRunResult echo = grouped.Run("standin.echo", """{"value": 3}""");

            Assert.AreEqual(CommandRunOutcome.Completed, echo.Outcome);
            Assert.AreEqual(3, echo.ReadValue<StandInResult>()?.Value);

            CommandRunResult refused = grouped.Run("standin.refuse", """{"value": 1}""");

            Assert.AreEqual(CommandRunOutcome.Unavailable, refused.Outcome, "A refusal of the state is the reason of an unavailable run.");
            Assert.AreEqual("The state refused.", refused.Message);

            CommandRunResult invalid = grouped.Run("standin.invalid", """{"value": 1}""");

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, invalid.Outcome);
            Assert.AreEqual("Room 9 does not exist.", invalid.Message);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, grouped.Run("standin.echo").Outcome, "A core with required arguments does not run without them.");
        });
    }

    [TestMethod]
    public void ARefusalShownByTheLegacyWrapperIsTheToastOfTheOldCommand()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var toasts = new List<(PopupType Type, string Text)>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent message)
                toasts.Add((message.Type, message.Message));
        };

        new CommandRefusedException("Climbing is not supported in current game version.", PopupType.Info).Report(editor);
        new CommandRefusedException("Please select a valid group of sectors.", PopupType.Error).Report(editor);

        CollectionAssert.AreEqual(
            new[] { (PopupType.Info, "Climbing is not supported in current game version."), (PopupType.Error, "Please select a valid group of sectors.") },
            toasts);
    }

    [TestMethod]
    public void EveryCoreRunsWithStrictDialogs_AndShowsNothingWhetherItSucceedsOrFails()
    {
        // The strict harness: a window, a toast or a call of a dialog, message or picker service is counted (the services throw), and nothing may be counted.
        var echo = StrictCoreRuns.Run(Selection.InSectors, "standin.echo", """{"value": 4}""", AddStandIn);

        Assert.AreEqual(CommandRunOutcome.Completed, echo.Result.Outcome);
        echo.AssertShowedNothing("standin.echo");

        foreach ((string id, CommandRunOutcome outcome) in new[] { ("standin.refuse", CommandRunOutcome.Unavailable), ("standin.invalid", CommandRunOutcome.InvalidArguments), ("standin.fail", CommandRunOutcome.Failed) })
        {
            var run = StrictCoreRuns.Run(Selection.InSectors, id, """{"value": 4}""", AddStandIn);

            Assert.AreEqual(outcome, run.Result.Outcome, id);
            run.AssertShowedNothing(id);
            Assert.IsFalse(run.ChangedLevel, id + " changed nothing.");
        }
    }

    private static void AddStandIn(IServiceCollection services)
        => services.AddCommandGroup<StandInGroup>();

    /// <summary>The arguments of the cores of the stand-in group.</summary>
    /// <param name="Value">A number.</param>
    public sealed record StandInArguments(int Value);

    /// <summary>The answer of the stand-in cores.</summary>
    /// <param name="Value">The number that was sent.</param>
    public sealed record StandInResult(int Value);

    /// <summary>A group of the test: it claims the Windows commands and has four cores.</summary>
    public sealed class StandInGroup(EditorAccessor editor, LegacyCommandStates states, ILocalizationService? text = null, Func<IWindowOwner?>? getWindowOwner = null)
        : CommandGroupContributor(CommandType.Windows, editor, states, text, getWindowOwner)
    {
        /// <inheritdoc/>
        public override string Contributor => "standin";

        /// <inheritdoc/>
        protected override string CategoryKey => "StandIn";

        /// <inheritdoc/>
        protected override IEnumerable<CommandDescriptor> CreateCores()
        {
            yield return Core<StandInArguments, StandInResult>("standin.echo", "StandInEcho", static arguments => new StandInResult(arguments.Value));
            yield return Core<StandInArguments, StandInResult>("standin.refuse", "StandInRefuse", static _ => throw new CommandRefusedException("The state refused."));
            yield return Core<StandInArguments, StandInResult>("standin.invalid", "StandInInvalid", static _ => throw new CommandInvalidArgumentsException("Room 9 does not exist."));
            yield return Core<StandInArguments, StandInResult>("standin.fail", "StandInFail", static _ => throw new InvalidOperationException("The outside world failed."));
        }
    }
}
