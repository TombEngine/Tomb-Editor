using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Shell;
using TombEditor.Commands.View;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The seam that the command groups share: a group claims the interactive ids of its commands and declares them itself, and each id is in the catalog once. The tests use stand-in groups over the commands of the Shell and View groups, in their place.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandGroupSeamTests
{
    [TestMethod]
    public void TheContainerOfTheCommandsHoldsTheOpenLevelOfTheEditor_AlsoAfterAnotherOneWasOpened()
    {
        using var workspace = Workspace.Create();
        using var rig = GroupHostRig.Create(workspace);
        var document = rig.Services.GetRequiredService<ICurrent<ILevelDocument>>();

        Assert.AreSame(workspace.Get<ILevelDocument>(), document.Value);

        workspace.Open(Level.CreateSimpleLevel());

        Assert.AreSame(workspace.Level, document.Value.Level);
    }

    [TestMethod]
    public void AGroupDeclaresItsInteractiveIdsItself_SoTheCatalogHoldsEachIdOnce_WithTheDescriptorOfItsEntry()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var plain = GroupHostRig.Create(workspace);
            using var grouped = GroupHostRig.Create(workspace, configure: AddStandIn);

            string[] claimed = [.. plain.Services.GetServices<ICommandGroup>().OfType<ShellCommandContributor>().Single().ClaimedIds];
            string[] plainIds = [.. plain.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];
            string[] groupedIds = [.. grouped.Host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

            Assert.IsTrue(claimed.Length > 10, "The stand-in claims the commands of the Shell group.");
            Assert.AreEqual(groupedIds.Length, groupedIds.Distinct(StringComparer.Ordinal).Count(), "No id is declared twice.");
            CollectionAssert.AreEquivalent(plainIds, groupedIds, "The group declares the ids that it claims and no other.");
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
    public void TheClaimsOfTheRegisteredGroupsAreDisjoint_AndTheGroupsDeclareWhatTheyClaim()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            ICommandGroup[] groups = [.. rig.Services.GetServices<ICommandGroup>()];
            string[] claimed = [.. groups.SelectMany(static group => group.ClaimedIds)];
            string[] declared = [.. groups.OfType<ICommandContributor>().SelectMany(contributor => contributor.CreateCommands(rig.Host)).Select(static descriptor => descriptor.Id)];

            Assert.IsTrue(groups.Length >= 4, "The editor registers the groups Geometry, Sectors, Rooms and Objects.");

            CollectionAssert.AllItemsAreUnique(claimed, "No two groups claim the same interactive id.");
            CollectionAssert.AreEquivalent(claimed.Concat([TombEditorUndoContributor.UndoId, TombEditorUndoContributor.RedoId]).ToArray(), declared, "The groups declare the ids that they claim, each once, and the two of the undo list.");
            CollectionAssert.AreEquivalent(CommandHandler.Commands.Select(static command => command.Name).ToArray(), claimed, "Every command of the table is claimed by a group.");
        });
    }

    [TestMethod]
    public void ARunOfAClaimedInteractiveIdRunsTheInteractiveBody()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var grouped = GroupHostRig.Create(workspace, configure: AddStandIn);
            var toggled = new List<string>();

            workspace.Hear(eventObject =>
            {
                if (eventObject is ToolWindowToggleRequestedMessage toggle)
                    toggled.Add(toggle.Name);
            });

            Assert.AreEqual(CommandRunOutcome.Completed, grouped.Run("ShowTriggerList").Outcome);
            CollectionAssert.AreEqual(new[] { "TriggerList" }, toggled);
        });
    }

    [TestMethod]
    public void AClaimedRefusalIsReportedWithTheTextAndTheKindOfTheOldToast()
    {
        using var workspace = Workspace.Create();
        var toasts = new List<(PopupType Type, string Text)>();

        workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage message)
                toasts.Add((message.Type, message.Text));
        });

        var notifications = workspace.Get<INotificationService>();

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
            using var workspace = Workspace.Create();
            using var plain = GroupHostRig.Create(workspace);
            using var grouped = GroupHostRig.Create(workspace, configure: static services =>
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
            using var workspace = Workspace.Create();

            Exception? failure = null;

            try
            {
                using var rig = GroupHostRig.Create(workspace, configure: static services =>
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
    public void AnInteractiveBodyThatCatchesARefusalShowsTheToastAndCompletes_WhereOneThatDoesNotFailsWithABox()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            using var scope = new DialogServiceScope();
            var toasts = new List<(PopupType Type, string Text)>();

            workspace.Hear(eventObject =>
            {
                if (eventObject is NotificationPostedMessage message)
                    toasts.Add((message.Type, message.Text));
            });

            // The failure reporter of the editor is resolved over the message service of the scope (a loose fake that counts its calls): it shows an error box for every failed run of the runner of the surfaces.
            using var rig = GroupHostRig.Create(workspace, configure: services =>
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

    /// <summary>A group of the test: it claims the commands of the Shell group, in its place.</summary>
    public sealed class StandInGroup(InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Windows, CommandType.Settings).Including([.. ShellCommandContributor.GeneralCommandIds]), runner, states)
    {
        /// <inheritdoc/>
        public override string Contributor => "standin";
    }

    /// <summary>
    /// A group of the test that claims by type and by name, in place of the View and Shell groups: the commands of their types except one of the type View, and the commands of the type General
    /// that the two groups claim by name.
    /// </summary>
    public sealed class AcrossTypesGroup(InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(
            CommandGroupClaim.OfTypes(CommandType.View, CommandType.Windows, CommandType.Settings).Including([.. ViewCommandContributor.GeneralCommandIds, .. ShellCommandContributor.GeneralCommandIds]).Excluding("DrawPortals"),
            runner,
            states)
    {
        /// <inheritdoc/>
        public override string Contributor => "across";
    }

    /// <summary>A group of the test that claims a command that <see cref="StandInGroup"/> claims too.</summary>
    public sealed class RivalGroup(InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(CommandGroupClaim.OfTypes().Including("ShowTriggerList"), runner, states)
    {
        /// <inheritdoc/>
        public override string Contributor => "rival";
    }

    /// <summary>A group of the test whose claim the test chooses.</summary>
    public sealed class BadClaimGroup(CommandGroupClaim claim, InteractiveCommandRunner runner, InteractiveCommandStates states)
        : CommandGroupContributor(claim, runner, states)
    {
        /// <inheritdoc/>
        public override string Contributor => "bad";
    }

    /// <summary>A contributor of the test with two interactive ids: one body catches the refusal as the wrappers do, the other lets it escape.</summary>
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
