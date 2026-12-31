using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Statistics;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The notices that tell the menu and the toolbar to ask their rules again: each concerned command gets one notice for each turn of the dispatcher, a notice always names a command, and an event that concerns no
/// command raises none.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandStateRelayTests
{
    [TestMethod]
    public void ManyEventsInOneTurnRaiseOneNoticeForEachConcernedCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            // A drag of a selection raises an event for each step; the sector commands concern all of them.
            for (int i = 0; i < 50; i++)
            {
                rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new TombLib.RectangleInt2(0, 0, 1 + (i % 3), 1 + (i % 2)), Arrow = ArrowType.EntireFace });
                rig.Workspace.Selection.SelectSectors(SectorSelection.None);
            }

            Assert.AreEqual(0, rig.Notices.Count, "The notices wait for the end of the turn.");

            Rig.Pump();

            Assert.IsFalse(rig.Notices.Contains(null), "A notice names a command, so no surface refreshes everything.");
            Assert.AreEqual(1, rig.Notices.Count(static id => id == "SmoothFloor"), "One notice for each sector command and turn.");
            Assert.AreEqual(1, rig.Notices.Count(static id => id == "GridWallsIn5Squares"));
            Assert.AreEqual(1, rig.Notices.Count(static id => id == "Copy"), "The copy item concerns the sectors too.");
            Assert.AreEqual(rig.Notices.Count, rig.Notices.Distinct().Count(), "No command is told twice in a turn.");
            Assert.IsFalse(rig.Notices.Contains("SaveLevel"), "A selection says nothing to the save item.");
        });
    }

    [TestMethod]
    public void AnotherTurnRaisesTheNoticeAgain()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new TombLib.RectangleInt2(0, 0, 1, 1), Arrow = ArrowType.EntireFace });
            Rig.Pump();

            Assert.AreEqual(1, rig.Notices.Count(static id => id == "SmoothFloor"));

            rig.Workspace.Selection.SelectSectors(SectorSelection.None);
            Rig.Pump();

            Assert.AreEqual(2, rig.Notices.Count(static id => id == "SmoothFloor"));
        });
    }

    [TestMethod]
    public void AnEventThatConcernsNoCommandRaisesNoNotice()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            rig.Workspace.Get<IMessenger>().Send(new LevelStatisticsChangedMessage(LevelStatistics.Empty, LevelStatistics.Empty));
            rig.Workspace.Get<INotificationService>().Notify("Nothing to see.", PopupType.None);
            Rig.Pump();

            Assert.AreEqual(0, rig.Notices.Count, string.Join(", ", rig.Notices));
        });
    }

    [TestMethod]
    public void TheClipboardAndThePanelsAreTold_AndOnlyTheirOwnCommands()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            rig.Relay.NotifyClipboardChanged();
            rig.Relay.NotifyClipboardChanged();
            Rig.Pump();

            CollectionAssert.AreEqual(new[] { "Paste", "PasteTextures" }, rig.Notices.ToArray());

            rig.Notices.Clear();
            rig.Relay.NotifyPanelsChanged();
            Rig.Pump();

            CollectionAssert.AreEquivalent(rig.States.PanelCommands.ToArray(), rig.Notices.ToArray());
            Assert.IsTrue(rig.Notices.All(static id => CommandHandler.GetCommand(id).Type == CommandType.Windows));
        });
    }

    [TestMethod]
    public void ADetachedRelayIsSilent()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            rig.Relay.Detach();
            rig.Workspace.Selection.SelectSectors(new SectorSelection { Region = new TombLib.RectangleInt2(0, 0, 1, 1), Arrow = ArrowType.EntireFace });
            Rig.Pump();

            Assert.AreEqual(0, rig.Notices.Count);
        });
    }

    [TestMethod]
    public void TheRelayHearsEveryMessageThatARuleNames()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            MethodInfo isRegistered = typeof(IMessengerExtensions).GetMethods().Single(static method => method.Name == nameof(IMessengerExtensions.IsRegistered) && method.GetGenericArguments().Length == 1);
            var messenger = rig.Workspace.Get<IMessenger>();

            string[] unheard = [.. rig.States.MessageTypes.Where(type => isRegistered.MakeGenericMethod(type).Invoke(null, [messenger, rig.Relay]) is not true).Select(static type => type.Name)];

            Assert.AreEqual(0, unheard.Length, "Messages that a rule names and the relay does not hear: " + string.Join(", ", unheard));
        });
    }

    [TestMethod]
    public void EveryCommandThatTheRulesNameIsACommandOfTheHost()
    {
        StaUiThread.Run(() =>
        {
            using var rig = Rig.Create();

            foreach (string id in rig.States.StatefulCommands)
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out _), id);
        });
    }

    // The editor over the fixture, the container of the editor and the notices that the host raised.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _provider;

        private Rig()
        {
            (Workspace, _) = FixtureWorkspace.Create();

            var services = new ServiceCollection();

            services.AddSingleton<IClipboardQuery>(new SurfaceRig.FakeClipboard());
            services.AddStateOf(Workspace);
            services.AddTombEditor();

            _provider = services.BuildServiceProvider();
            Host = _provider.GetRequiredService<CommandHost>();
            States = _provider.GetRequiredService<InteractiveCommandStates>();
            Relay = _provider.GetRequiredService<CommandStateRelay>();

            Relay.Attach();
            Host.Runner.CommandStateChanged += (_, e) => Notices.Add(e.CommandId);
        }

        public Workspace Workspace { get; }

        public CommandHost Host { get; }

        public InteractiveCommandStates States { get; }

        public CommandStateRelay Relay { get; }

        public List<string?> Notices { get; } = [];

        public static Rig Create()
            => new();

        public static void Pump()
            => SurfaceRig.Pump();

        public void Dispose()
        {
            _provider.Dispose();
            Workspace.Dispose();
        }
    }
}
