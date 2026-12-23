using System.Windows;
using System.Windows.Threading;
using DarkUI.WPF.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.NG;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.Trigger;

/// <summary>
/// The type that a new trigger starts with when a switch, a key hole, a puzzle hole or a bridge is selected, alone or in a group: what the trigger window shows and what is added to the level
/// after OK.
/// </summary>
[TestClass]
[DoNotParallelize]
public class NewTriggerTypeTests
{
    private static readonly RectangleInt2 s_area = new(2, 3, 2, 4);

    public static IEnumerable<object[]> Engines => EngineTable.Engines.Select(static engine => new object[] { engine });

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void OneSelectedObject_GivesTheTriggerTheTypeOfItsKind(TRVersion.Game engine)
        => WithBench(engine, isAutoFillOn: true, bench =>
        {
            foreach (TriggerType? kind in new TriggerType?[] { TriggerType.Key, TriggerType.Switch, TriggerType.Dummy, null })
            {
                MoveableInstance selected = bench.Place(kind);
                TriggerType expected = kind ?? TriggerType.Trigger;

                bench.Add(selected);

                Assert.AreEqual(expected, bench.ShownType, $"The window for {selected}.");
                Assert.AreEqual($"{expected} on {selected}", bench.Added, $"The trigger for {selected}.");
            }
        });

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void AGroup_StartsWithItsFirstKnownObject_AndTheTypeOfItsLastOne(TRVersion.Game engine)
        => WithBench(engine, isAutoFillOn: true, bench =>
        {
            MoveableInstance hole = bench.Place(TriggerType.Key);
            MoveableInstance lever = bench.Place(TriggerType.Switch);
            MoveableInstance bridge = bench.Place(TriggerType.Dummy);
            MoveableInstance other = bench.Place(null);
            MoveableInstance another = bench.Place(null);

            void Check(TriggerType expected, MoveableInstance[] group, params MoveableInstance[] targets)
            {
                bench.Add(new ObjectGroup(group));

                string name = string.Join(", ", group.Select(static member => member.ToString()));

                Assert.AreEqual(expected, bench.ShownType, $"The window for {name}.");
                Assert.AreEqual(string.Join("; ", targets.Select((target, i) => $"{(i == 0 ? expected : TriggerType.Trigger)} on {target}")), bench.Added, $"The triggers for {name}.");
            }

            Check(TriggerType.Switch, [other, lever, another], lever, other, another);
            Check(TriggerType.Switch, [hole, other, lever], hole, lever, other);
            Check(TriggerType.Key, [lever, other, hole], lever, hole, other);
            Check(TriggerType.Dummy, [another, lever, hole, other, bridge], lever, hole, bridge, another, other);
            Check(TriggerType.Key, [bridge, hole], bridge, hole);
            Check(TriggerType.Switch, [lever], lever);
            Check(TriggerType.Trigger, [another, other], another, other);
        });

    [TestMethod]
    [DynamicData(nameof(Engines))]
    public void WithTheSettingOff_EveryTriggerStartsPlain_InTheOrderOfTheGroup(TRVersion.Game engine)
        => WithBench(engine, isAutoFillOn: false, bench =>
        {
            MoveableInstance other = bench.Place(null);
            MoveableInstance lever = bench.Place(TriggerType.Switch);
            MoveableInstance hole = bench.Place(TriggerType.Key);

            bench.Add(lever);
            Assert.AreEqual(TriggerType.Trigger, bench.ShownType);
            Assert.AreEqual($"Trigger on {lever}", bench.Added);

            bench.Add(new ObjectGroup([other, lever, hole]));
            Assert.AreEqual(TriggerType.Trigger, bench.ShownType);
            Assert.AreEqual($"Trigger on {other}; Trigger on {lever}; Trigger on {hole}", bench.Added);
        });

    private static void WithBench(TRVersion.Game engine, bool isAutoFillOn, Action<Bench> test)
        => StaUiThread.Run(() =>
        {
            CatalogSetup.EnsureLoaded();
            NgCatalogLoader.EnsureLoaded();

            using var bench = new Bench(engine, isAutoFillOn);

            test(bench);
        });

    /// <summary>An editor with a level, whose trigger window opens, is read and is closed with OK.</summary>
    private sealed class Bench : IDisposable
    {
        private readonly IServiceProvider? _previousServices = ServiceLocator.Current;
        private readonly Editor? _previousEditor = Editor.Instance;
        private readonly ServiceProvider _services;
        private readonly Editor _editor;
        private readonly TRVersion.Game _engine;
        private uint _lastPlain;

        public Bench(TRVersion.Game engine, bool isAutoFillOn)
        {
            var settings = TestSettings.Quiet();

            settings.SetAsync(InterfaceSettings.AutoFillTriggerTypesForSwitchAndKey, isAutoFillOn).Wait();

            _engine = engine;
            _services = new ServiceCollection()
                .AddSingleton<ILocalizationService>(static _ => new LocalizationService())
                .AddSingleton(new Mock<IMessageService>().Object)
                .AddDialogHost(static catalog => catalog.Add<TriggerWindowViewModel, TriggerWindow>())
                .BuildServiceProvider();
            ServiceLocator.Configure(_services);
            _editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel(engine));
        }

        /// <summary>Gets the trigger type that the window showed when it opened.</summary>
        public TriggerType? ShownType { get; private set; }

        /// <summary>Gets the triggers of the last <see cref="Add"/>, in the order they were added.</summary>
        public string Added { get; private set; } = string.Empty;

        /// <summary>Puts a moveable into the level whose slot starts with a trigger type, or with a plain trigger for <see langword="null"/>; every plain one has a slot of its own.</summary>
        public MoveableInstance Place(TriggerType? kind)
        {
            uint id = Enumerable.Range(0, 2000).Select(static i => (uint)i).First(id => (kind is not null || id > _lastPlain)
                && !TrCatalog.GetMoveableName(_engine, id).StartsWith("Moveable #", StringComparison.Ordinal) && TriggerTypeDefaults.OfMoveable(_engine, id) == kind);

            if (kind is null)
                _lastPlain = id;

            var moveable = new MoveableInstance { WadObjectId = new WadMoveableId(id) };

            _editor.Level.Rooms[0].AddObject(_editor.Level, moveable);
            return moveable;
        }

        public void Add(ObjectInstance selected)
        {
            Room room = _editor.Level.Rooms[0];
            var before = room.Triggers.ToHashSet();

            ShownType = null;
            ReadLater();
            EditorActions.AddTrigger(room, s_area, null, selected);
            Added = string.Join("; ", room.Sectors[s_area.X0, s_area.Y0].Triggers.Where(trigger => !before.Contains(trigger)).Select(static trigger => $"{trigger.TriggerType} on {trigger.Target}"));
        }

        // Runs while the window is open, because the call that opens it returns only when it is closed.
        private void ReadLater()
            => _ = Dispatcher.CurrentDispatcher.BeginInvoke(ReadAndConfirm, DispatcherPriority.ApplicationIdle);

        private void ReadAndConfirm()
        {
            TriggerWindow? window = PresentationSource.CurrentSources.Cast<PresentationSource>().SelectMany(static source => source.RootVisual.FindVisualDescendants<TriggerWindow>()).SingleOrDefault();

            if (window?.FindName("paramTriggerType") is not TriggerParameterView { Parameter: TriggerParameterUshort type })
            {
                ReadLater(); // The window is not up yet.
                return;
            }

            ShownType = (TriggerType)type.Key;
            ((TriggerWindowViewModel)window.DataContext).ConfirmCommand.Execute(null);
        }

        public void Dispose()
        {
            _editor.Dispose();
            Editor.Instance = _previousEditor!;

            if (_previousServices is not null)
                ServiceLocator.Configure(_previousServices);
            else
                typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, null);

            _services.Dispose();
        }
    }
}
