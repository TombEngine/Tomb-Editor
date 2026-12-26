using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Shell;
using TombEditor.Commands.View;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The seam that the command groups share: a group claims the interactive ids of its commands and declares them itself, each id is in the catalog once, and the cores of a group are Actions that show
/// nothing. The tests use stand-in groups over the commands of the Shell and View groups, in their place.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandGroupSeamTests
{
    private static readonly string[] s_standInIds = ["standin.echo", "standin.refuse", "standin.invalid", "standin.fail"];

    [TestMethod]
    public void TheContainerOfTheCommandsHoldsTheOpenLevelOfTheEditor_AlsoAfterAnotherOneWasOpened()
    {
        using var editor = UndoTestSupport.CreateEditor();
        using var rig = GroupHostRig.Create(editor);
        var document = rig.Services.GetRequiredService<ICurrent<ILevelDocument>>();

        Assert.AreSame(editor.Service<ILevelDocument>(), document.Value);

        editor.Level = Level.CreateSimpleLevel();

        Assert.AreSame(editor.Level, document.Value.Level);
    }

    [TestMethod]
    public void AGroupDeclaresItsInteractiveIdsItself_SoTheCatalogHoldsEachIdOnce_WithTheDescriptorOfItsEntry()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var plain = GroupHostRig.Create(editor);
            using var grouped = GroupHostRig.Create(editor, configure: AddStandIn);

            string[] claimed = [.. plain.Services.GetServices<ICommandGroup>().OfType<ShellCommandContributor>().Single().ClaimedIds];
            string[] plainIds = [.. plain.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];
            string[] groupedIds = [.. grouped.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

            Assert.IsTrue(claimed.Length > 10, "The stand-in claims the commands of the Shell group.");
            Assert.AreEqual(groupedIds.Length, groupedIds.Distinct(StringComparer.Ordinal).Count(), "No id is declared twice.");
            CollectionAssert.AreEquivalent(plainIds.Concat(s_standInIds).ToArray(), groupedIds, "The group adds its cores and no interactive id.");
            CollectionAssert.AreEquivalent(claimed, grouped.Services.GetServices<ICommandGroup>().OfType<StandInGroup>().Single().ClaimedIds.ToArray());

            foreach (string id in claimed)
            {
                Assert.IsTrue(plain.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? expected), id);
                Assert.IsTrue(grouped.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? actual), id);
                Assert.AreEqual(expected.Title, actual.Title, id);
                Assert.AreEqual(expected.Category, actual.Category, id);
                Assert.AreEqual(CommandKind.Interactive, actual.Kind, id + ": an interactive id stays Interactive.");
                Assert.AreEqual(expected.IsCheckable, actual.IsCheckable, id);
                Assert.IsNull(actual.GetUnavailableReason(), id + ": the availability rules of the interactive commands gate the surfaces only.");
                Assert.IsTrue(actual.IsSupported(), id);
            }
        });
    }

    [TestMethod]
    public void TheClaimsOfTheRegisteredGroupsAreDisjoint_AndNoCoreIdIsRegisteredTwice()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            ICommandGroup[] groups = [.. rig.Services.GetServices<ICommandGroup>()];
            string[] claimed = [.. groups.SelectMany(static group => group.ClaimedIds)];
            string[] declared = [.. groups.OfType<ICommandContributor>().SelectMany(contributor => contributor.CreateCommands(rig.Host)).Select(static descriptor => descriptor.Id)];
            string[] interactiveNames = [.. CommandHandler.Commands.Select(static command => command.Name)];
            string[] cores = [.. declared.Where(id => !claimed.Contains(id))];

            Assert.IsTrue(groups.Length >= 4, "The editor registers the groups Geometry, Sectors, Rooms and Objects.");
            Assert.IsTrue(cores.Length > 0, "The groups declare cores.");

            CollectionAssert.AllItemsAreUnique(claimed, "No two groups claim the same interactive id.");
            CollectionAssert.AllItemsAreUnique(declared, "No id is declared twice: not a claim, not a core, and no core takes a claimed id.");
            Assert.IsFalse(cores.Any(interactiveNames.Contains), "A core id is no interactive command name.");
        });
    }

    [TestMethod]
    public void ARunOfAClaimedInteractiveIdRunsTheInteractiveBody()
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
    public void AClaimedRefusalIsReportedWithTheTextAndTheKindOfTheOldToast()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var toasts = new List<(PopupType Type, string Text)>();

        editor.EditorEventRaised += eventObject =>
        {
            if (eventObject is Editor.MessageEvent message)
                toasts.Add((message.Type, message.Message));
        };

        var notifications = editor.Service<INotificationService>();

        _ = CommandRefusedException.ReportOn(notifications, static () => throw new CommandRefusedException("Climbing is not supported in current game version.", PopupType.Info));
        _ = CommandRefusedException.ReportOn(notifications, static () => throw new CommandRefusedException("Please select a valid group of sectors.", PopupType.Error));

        CollectionAssert.AreEqual(
            new[] { (PopupType.Info, "Climbing is not supported in current game version."), (PopupType.Error, "Please select a valid group of sectors.") },
            toasts);
    }

    [TestMethod]
    public void AGroupClaimsByTypeAndByName_SoALaneCanTakeACommandOfAnotherType()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var plain = GroupHostRig.Create(editor);
            using var grouped = GroupHostRig.Create(editor, configure: static services =>
            {
                RemoveGroup<ViewCommandContributor>(services);
                RemoveGroup<ShellCommandContributor>(services);
                services.AddCommandGroup<AcrossTypesGroup>();
            });

            string[] byType = [.. CommandHandler.Commands.Where(static command => command.Type is CommandType.View or CommandType.Windows or CommandType.Settings).Select(static command => command.Name)];
            string[] byName = [.. ViewCommandContributor.GeneralCommandIds, .. ShellCommandContributor.GeneralCommandIds];
            string[] expected = [.. byType.Where(static name => name != "DrawPortals"), .. byName];
            var group = grouped.Services.GetServices<ICommandGroup>().OfType<AcrossTypesGroup>().Single();

            CollectionAssert.AreEquivalent(expected, group.ClaimedIds.ToArray(), "The types View, Windows and Settings, plus the commands of the type General of the two groups, minus one of the type View.");

            // The commands of the other type are declared once, by the group, with the descriptor of their entry.
            foreach (string id in byName)
            {
                Assert.AreEqual(1, grouped.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id);
                Assert.IsTrue(plain.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? before), id);
                Assert.IsTrue(grouped.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? after), id);
                Assert.AreEqual(before.Title, after.Title, id);
                Assert.AreEqual(before.Category, after.Category, id);
                Assert.AreEqual(CommandKind.Interactive, after.Kind, id);
            }

            // The excluded command is claimed by no group of the rig, so no contributor declares it.
            Assert.IsTrue(plain.Host.Catalog.TryGetDescriptor("DrawPortals", out _), "DrawPortals is a command of the editor.");
            Assert.IsFalse(grouped.Host.Catalog.TryGetDescriptor("DrawPortals", out _), "The excluded command is left out of the claim.");
        });
    }

    [TestMethod]
    public void AClaimOfACommandThatTheTableLacksThrowsAtConstruction()
    {
        var states = TestCommandStates.CreateWithoutLevel();
        var runner = new InteractiveCommandRunner(new Mock<ILevelSessionHost>().Object);

        InvalidOperationException included = Assert.ThrowsException<InvalidOperationException>(() => new BadClaimGroup(CommandGroupClaim.OfTypes(CommandType.View).Including("NoSuchCommand"), runner, states));
        InvalidOperationException excluded = Assert.ThrowsException<InvalidOperationException>(() => new BadClaimGroup(CommandGroupClaim.OfTypes(CommandType.View).Excluding("drawportals"), runner, states));

        StringAssert.Contains(included.Message, "NoSuchCommand");
        StringAssert.Contains(excluded.Message, "drawportals");

        // A claim that is right does not throw (the test fails with the exception otherwise).
        _ = new BadClaimGroup(CommandGroupClaim.OfTypes(CommandType.View).Including("ShowPalette").Excluding("DrawPortals"), runner, states);
    }

    [TestMethod]
    public void AClaimThatClaimsNothingNewThrows_AnIncludeOfATypeThatIsClaimed_AnExcludeOfATypeThatIsNot_AndAnIdThatIsBoth()
    {
        InvalidOperationException redundant = Assert.ThrowsException<InvalidOperationException>(() => CommandGroupClaim.OfTypes(CommandType.View).Including("DrawPortals").Resolve());
        InvalidOperationException unclaimed = Assert.ThrowsException<InvalidOperationException>(() => CommandGroupClaim.OfTypes(CommandType.View).Excluding("ShowPalette").Resolve());
        InvalidOperationException both = Assert.ThrowsException<InvalidOperationException>(() => CommandGroupClaim.OfTypes(CommandType.View).Including("ShowPalette").Excluding("ShowPalette").Resolve());

        StringAssert.Contains(redundant.Message, "DrawPortals");
        StringAssert.Contains(unclaimed.Message, "ShowPalette");
        StringAssert.Contains(both.Message, "ShowPalette");
        Assert.AreEqual(CommandHandler.Commands.Count(static command => command.Type == CommandType.View), CommandGroupClaim.OfTypes(CommandType.View).Including("ShowPalette").Excluding("DrawPortals").Resolve().Count, "The type, plus one command, minus one.");
    }

    [TestMethod]
    public void TwoGroupsThatClaimOneIdFailTheBuildOfTheHost()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();

            Exception? failure = null;

            try
            {
                using var rig = GroupHostRig.Create(editor, configure: static services =>
                {
                    AddStandIn(services);
                    services.AddCommandGroup<RivalGroup>();
                });
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            Assert.IsNotNull(failure, "Two groups declared ShowTriggerList, and the catalog took both.");
            StringAssert.Contains(failure.ToString(), "ShowTriggerList");
        });
    }

    [TestMethod]
    public void TheEnglishFileHasABlockOfTextsForEachGroupOfTheLanes()
    {
        string file = Path.Combine(AppLocalization.FindFolder(), "EN", "TombEditor.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));

        Assert.IsTrue(document.RootElement.TryGetProperty("Commands", out JsonElement commands), "The file has the block of the command texts.");

        foreach (string group in new[] { "Geometry", "Sectors", "Rooms", "Objects" })
            Assert.IsTrue(commands.TryGetProperty(group, out JsonElement block) && block.ValueKind == JsonValueKind.Object, "The block of the group " + group + " is in the file, so each group has its own block.");
    }

    [TestMethod]
    public void AnInteractiveBodyThatCatchesTheRefusalOfACoreShowsTheToastAndCompletes_WhereOneThatDoesNotFailsWithABox()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var scope = new DialogServiceScope();
            var toasts = new List<(PopupType Type, string Text)>();

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.MessageEvent message)
                    toasts.Add((message.Type, message.Message));
            };

            // The failure reporter of the editor is resolved over the message service of the scope (a loose fake that counts its calls): it shows an error box for every failed run of the runner of the surfaces.
            using var rig = GroupHostRig.Create(editor, configure: services =>
            {
                services.AddSingleton(scope.Messages);
                services.AddCommandContributor<RefusingInteractiveContributor>();
            });

            _ = rig.Services.GetRequiredService<CommandFailureReporter>();

            CommandRunResult caught = rig.Run("standin.legacy-caught");

            Assert.AreEqual(CommandRunOutcome.Completed, caught.Outcome, caught.Message);
            CollectionAssert.AreEqual(new[] { (PopupType.Error, "Please select a valid group of sectors.") }, toasts, "One toast, with the text and the kind of the old command.");
            Assert.AreEqual(0, scope.Calls, "No box.");

            CommandRunResult escaped = rig.Run("standin.legacy-escaped");

            Assert.AreEqual(CommandRunOutcome.Failed, escaped.Outcome);
            Assert.AreEqual(1, scope.Calls, "A body that lets the refusal escape ends as a failed run, and the reporter shows an error box: this proves that the count above sees the box.");
            Assert.AreEqual(1, toasts.Count, "The escaped refusal shows no second toast.");
        });
    }

    [TestMethod]
    public void AFailedRunOfTheSurfacesShowsABox_WhereTheRunOfAnAgentShowsNone()
    {
        // The negative control of the strict rig: the runner of the surfaces is watched by the failure reporter and the runner of an agent is not, so a core that fails shows nothing to an agent
        // by design. Without this case the zero count of the strict rig could not tell a missing box from a box that was never possible.
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var scope = new DialogServiceScope();

            CommandRunResult surfaces = HostRuns.Run(editor, "standin.fail", """{"value": 1}""", AddStandIn, scope.Messages, asAgent: false);

            Assert.AreEqual(CommandRunOutcome.Failed, surfaces.Outcome);
            Assert.AreEqual(1, scope.Calls, "The reporter showed the error box of the failed run.");

            CommandRunResult agent = HostRuns.Run(editor, "standin.fail", """{"value": 1}""", AddStandIn, scope.Messages, asAgent: true);

            Assert.AreEqual(CommandRunOutcome.Failed, agent.Outcome);
            Assert.AreEqual(1, scope.Calls, "The run of an agent shows no box.");
        });
    }

    [TestMethod]
    public void EveryCoreRunsWithStrictDialogs_AndShowsNothingWhetherItSucceedsOrFails()
    {
        // The strict harness: a window, a toast or a call of a dialog, message or picker service is counted (the services throw), and nothing may be counted.
        var echo = StrictCoreRuns.Run(Characterization.Selection.InSectors, "standin.echo", """{"value": 4}""", AddStandIn);

        Assert.AreEqual(CommandRunOutcome.Completed, echo.Result.Outcome);
        echo.AssertShowedNothing("standin.echo");

        foreach ((string id, CommandRunOutcome outcome) in new[] { ("standin.refuse", CommandRunOutcome.Unavailable), ("standin.invalid", CommandRunOutcome.InvalidArguments), ("standin.fail", CommandRunOutcome.Failed) })
        {
            var run = StrictCoreRuns.Run(Characterization.Selection.InSectors, id, """{"value": 4}""", AddStandIn);

            Assert.AreEqual(outcome, run.Result.Outcome, id);
            run.AssertShowedNothing(id);
            Assert.IsFalse(run.ChangedLevel, id + " changed nothing.");
        }
    }

    private static void AddStandIn(IServiceCollection services)
    {
        RemoveGroup<ShellCommandContributor>(services);
        services.AddCommandGroup<StandInGroup>();
    }

    // Takes a group of the editor out of the container, so that a group of the test can claim its commands: the group and the two registrations that forward to it, which AddCommandGroup adds
    // right after it.
    private static void RemoveGroup<TGroup>(IServiceCollection services)
    {
        int index = services.IndexOf(services.Single(static descriptor => descriptor.ServiceType == typeof(TGroup)));

        Assert.AreEqual(typeof(ICommandContributor), services[index + 1].ServiceType, typeof(TGroup).Name + " is forwarded as a contributor.");
        Assert.AreEqual(typeof(ICommandGroup), services[index + 2].ServiceType, typeof(TGroup).Name + " is forwarded as a group.");

        services.RemoveAt(index + 2);
        services.RemoveAt(index + 1);
        services.RemoveAt(index);
    }

    /// <summary>The arguments of the cores of the stand-in group.</summary>
    /// <param name="Value">A number.</param>
    public sealed record StandInArguments(int Value);

    /// <summary>The answer of the stand-in cores.</summary>
    /// <param name="Value">The number that was sent.</param>
    public sealed record StandInResult(int Value);

    /// <summary>A group of the test: it claims the commands of the Shell group, in its place, and has four cores.</summary>
    public sealed class StandInGroup(InteractiveCommandRunner runner, InteractiveCommandStates states, ILocalizationService? text = null)
        : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Windows, CommandType.Settings).Including([.. ShellCommandContributor.GeneralCommandIds]), runner, states, text)
    {
        /// <inheritdoc/>
        public override string Contributor => "standin";

        /// <inheritdoc/>
        protected override string CategoryKey => "StandIn.Category";

        /// <inheritdoc/>
        protected override IEnumerable<CommandDescriptor> CreateCores()
        {
            yield return Core<StandInArguments, StandInResult>("standin.echo", "StandIn.Echo", static arguments => new StandInResult(arguments.Value));
            yield return Core<StandInArguments, StandInResult>("standin.refuse", "StandIn.Refuse", static _ => throw new CommandRefusedException("The state refused.", PopupType.Error));
            yield return Core<StandInArguments, StandInResult>("standin.invalid", "StandIn.Invalid", static _ => throw new CommandInvalidArgumentsException("Room 9 does not exist."));
            yield return Core<StandInArguments, StandInResult>("standin.fail", "StandIn.Fail", static _ => throw new InvalidOperationException("The outside world failed."));
        }
    }

    /// <summary>
    /// A group of the test that claims by type and by name, in place of the View and Shell groups: the commands of their types except one of the type View, and the commands of the type General
    /// that the two groups claim by name.
    /// </summary>
    public sealed class AcrossTypesGroup(InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(
            CommandGroupClaim.OfTypes(CommandType.View, CommandType.Windows, CommandType.Settings).Including([.. ViewCommandContributor.GeneralCommandIds, .. ShellCommandContributor.GeneralCommandIds]).Excluding("DrawPortals"),
            runner,
            states,
            null)
    {
        /// <inheritdoc/>
        public override string Contributor => "across";

        /// <inheritdoc/>
        protected override string CategoryKey => "Across.Category";

        /// <inheritdoc/>
        protected override IEnumerable<CommandDescriptor> CreateCores()
            => [];
    }

    /// <summary>A group of the test that claims a command that <see cref="StandInGroup"/> claims too.</summary>
    public sealed class RivalGroup(InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(CommandGroupClaim.OfTypes().Including("ShowTriggerList"), runner, states, null)
    {
        /// <inheritdoc/>
        public override string Contributor => "rival";

        /// <inheritdoc/>
        protected override string CategoryKey => "Rival.Category";

        /// <inheritdoc/>
        protected override IEnumerable<CommandDescriptor> CreateCores()
            => [];
    }

    /// <summary>A group of the test whose claim the test chooses.</summary>
    public sealed class BadClaimGroup(CommandGroupClaim claim, InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(claim, runner, states, null)
    {
        /// <inheritdoc/>
        public override string Contributor => "bad";

        /// <inheritdoc/>
        protected override string CategoryKey => "Bad.Category";

        /// <inheritdoc/>
        protected override IEnumerable<CommandDescriptor> CreateCores()
            => [];
    }

    /// <summary>A contributor of the test with two interactive ids: one body catches the refusal of a core as the wrappers do, the other lets it escape.</summary>
    public sealed class RefusingInteractiveContributor(INotificationService notifications) : ICommandContributor
    {
        /// <inheritdoc/>
        public string Contributor => "refusing";

        /// <inheritdoc/>
        public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        {
            yield return CreateCommand("standin.legacy-caught", () => CommandRefusedException.ReportOn(notifications, static () => throw new CommandRefusedException("Please select a valid group of sectors.", PopupType.Error)));
            yield return CreateCommand("standin.legacy-escaped", static () => throw new CommandRefusedException("Please select a valid group of sectors.", PopupType.Error));
        }

        private static CommandDescriptor CreateCommand(string id, Action body)
            => CommandDescriptor.CreateWithoutResult(
                    id,
                    CommandKind.Interactive,
                    (_, _) =>
                    {
                        body();

                        return Task.CompletedTask;
                    })
                .WithTitle(id);
    }
}
