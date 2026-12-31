using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.TriggerLinks;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.TriggerLinks;

/// <summary>
/// The extension over an open level, with the services of the editor and without a view. Its options and what it shows are kept here.
/// </summary>
internal sealed class LinkRig : IDisposable
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    private readonly SynchronizationContext? _outer = SynchronizationContext.Current;
    private readonly QueuedSynchronizationContext _context = new();
    private readonly TombEditorSettingsHost _settings = TombEditorSettingsHost.CreateInMemory();
    private readonly ServiceProvider _services;
    private readonly OpenLevelInfo _levelInfo;
    private readonly LevelSelection _selection;
    private readonly LevelModes _modes;
    private readonly LevelViewColors _colors;
    private readonly LevelIds _ids = new();
    private readonly CancellationTokenSource _ending = new();

    public LinkRig(Level level)
    {
        // Its awaits go on in the thread of the test, as they do on the UI thread of the program.
        SynchronizationContext.SetSynchronizationContext(_context);

        _services = new ServiceCollection().AddSingleton(_settings.Settings).AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
            .AddTombEditorLighting().AddTombEditorDocuments().BuildServiceProvider();
        Sessions.Open(level);

        var messenger = _services.GetRequiredService<IMessenger>();
        var notices = new ExtensionNotices(new Failures());

        _levelInfo = new OpenLevelInfo(Sessions, _services.GetRequiredService<ICurrent<ILevelDocument>>(), new LevelReader(_ids), new SectorReader(_ids), new DrawnRoomReader(_ids),
            _services.GetRequiredService<ICurrent<ILevelLighting>>(), messenger, _ids, notices);
        Reads = new CountedLevel(_levelInfo.For("test"));
        _selection = new LevelSelection(Sessions, _services.GetRequiredService<ICurrent<ISelectionService>>(), _ids, messenger, notices);
        _modes = new LevelModes(Modes, Settings, messenger, notices);
        _colors = new LevelViewColors(Settings, notices);

        var program = new Program(_ending.Token);

        Extension = new TriggerLinksExtension(program, Options, new Texts(), Reads, new OpenLevelEventSets(Sessions, Reads), _selection, _modes, _colors, Marks);
        program.Start();
        Settle();
    }

    public ILevelSessionHost Sessions => _services.GetRequiredService<ILevelSessionHost>();

    public ILevelDocument Document => _services.GetRequiredService<ICurrent<ILevelDocument>>().Value;

    public ISelectionService Selection => _services.GetRequiredService<ICurrent<ISelectionService>>().Value;

    public IModeService Modes => _services.GetRequiredService<IModeService>();

    public IMessenger Messenger => _services.GetRequiredService<IMessenger>();

    public ISettings Settings => _settings.Settings;

    public Level Level => Document.Level;

    public MemoryOptions Options { get; } = new();

    public ShownMarks Marks { get; } = new();

    public CountedLevel Reads { get; }

    public TriggerLinksExtension Extension { get; }

    public LinkOptions Names => Extension.Options;

    /// <summary>Gets the lines between objects that are shown now.</summary>
    public LevelLine[] Arrows => [.. Marks.Lines.Where(static line => line.FromObject is not null)];

    /// <summary>Gets the ends of the lines between objects, once nothing is on its way any more.</summary>
    public (ObjectInstance From, ObjectInstance To)[] Links
    {
        get
        {
            Settle();

            Dictionary<ObjectId, ObjectInstance> objects = Level.ExistingRooms.SelectMany(static room => room.AnyObjects).ToDictionary(_ids.GetId);

            return [.. Arrows.Select(line => (objects[line.FromObject!.Value], objects[line.ToObject!.Value]))];
        }
    }

    /// <summary>Selects objects and gets their links.</summary>
    public (ObjectInstance From, ObjectInstance To)[] Find(params ObjectInstance[] selected)
    {
        Selection.SelectObject(selected switch
        {
            [] => null,
            [var single] => single,
            _ => new ObjectGroup([.. selected.Cast<PositionBasedObjectInstance>()])
        });

        return Links;
    }

    /// <summary>Selects sectors and gets their links.</summary>
    public (ObjectInstance From, ObjectInstance To)[] Find(RectangleInt2 sectors)
    {
        Selection.SelectSectors(new SectorSelection { Region = sectors });

        return Links;
    }

    public void Set<T>(ExtensionOption<T> option, T value)
    {
        Options.SetAsync(option, value).GetAwaiter().GetResult();
        Settle();
    }

    /// <summary>Waits until the extension has shown what it has to.</summary>
    public void Settle()
    {
        long start = Environment.TickCount64;

        while (_context.RunPending(TimeSpan.Zero) || Extension.View.IsBusy)
        {
            Assert.IsTrue(Environment.TickCount64 - start < s_patience.TotalMilliseconds, "The extension does not come to an end.");
            _context.RunPending(TimeSpan.FromMilliseconds(5));
        }
    }

    public void Dispose()
    {
        _ending.Cancel();
        Settle();
        _colors.Dispose();
        _modes.Dispose();
        _selection.Dispose();
        _levelInfo.Dispose();
        _services.Dispose();
        _settings.Dispose();
        _ending.Dispose();
        SynchronizationContext.SetSynchronizationContext(_outer);
    }

    public static T Place<T>(Room room, T instance, float x = 4608.0f)
        where T : PositionBasedObjectInstance
    {
        instance.Position = new Vector3(x, 256.0f, 2560.0f);
        room.AddObject(room.Level, instance);

        return instance;
    }

    public static TriggerInstance Trigger(Room room, RectangleInt2 area, ITriggerParameter? target)
    {
        var trigger = new TriggerInstance(area) { Target = target };
        room.AddObject(room.Level, trigger);

        return trigger;
    }

    /// <summary>What the extension shows.</summary>
    internal sealed class ShownMarks : ILevelMarks
    {
        public IReadOnlyList<LevelLine> Lines { get; private set; } = [];

        public int Calls { get; private set; }

        public void ShowLines(IReadOnlyList<LevelLine> lines)
            => (Lines, Calls) = (lines, Calls + 1);

        public void Clear()
            => ShowLines([]);

        public void ShowLabels(IReadOnlyList<LevelLabel> labels)
            => Assert.Fail();

        public void ShowBoxes(IReadOnlyList<LevelBox> boxes)
            => Assert.Fail();

        public void ShowSectors(IReadOnlyList<SectorMark> sectors)
            => Assert.Fail();
    }

    /// <summary>The options as the program keeps them.</summary>
    internal sealed class MemoryOptions : IExtensionOptions
    {
        private readonly Dictionary<string, object> _values = [];

        public event Func<OptionsNotice, Task>? Changed;

        public T Get<T>(ExtensionOption<T> option)
            => _values.TryGetValue(option.Name, out object? value) ? (T)value : option.Default;

        public Task<OptionsOutcome> SetAsync<T>(ExtensionOption<T> option, T value)
            => SetAsync([OptionValue.Create(option, value)]);

        public Task<OptionsOutcome> SetAsync(IReadOnlyList<OptionValue> values)
        {
            string[] changed = [.. values.Where(value => !_values.TryGetValue(value.Option.Name, out object? old) || !old.Equals(value.Value)).Select(static value => value.Option.Name)];

            foreach (OptionValue value in values)
                _values[value.Option.Name] = value.Value;

            if (changed.Length > 0)
                _ = Changed?.Invoke(new OptionsNotice(changed));

            return Task.FromResult(new OptionsOutcome(changed.Length > 0 ? OutcomeKind.Done : OutcomeKind.Unchanged));
        }
    }

    /// <summary>The level, with the number of the reads.</summary>
    internal sealed class CountedLevel(IOpenLevel level) : IOpenLevel
    {
        public event Func<LevelNotice, Task> Opened { add => level.Opened += value; remove => level.Opened -= value; }

        public event Func<LevelNotice, Task> Changed { add => level.Changed += value; remove => level.Changed -= value; }

        public event Func<LevelNotice, Task> Saved { add => level.Saved += value; remove => level.Saved -= value; }

        /// <summary>Gets how often the whole level was read.</summary>
        public int Whole { get; private set; }

        /// <summary>Gets how often anything was read.</summary>
        public int All { get; private set; }

        public string? FileName => level.FileName;

        public long Revision => level.Revision;

        public Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default)
            => level.ReadFileStateAsync(cancellationToken);

        public Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default)
            => level.IsOpenElsewhereAsync(path, cancellationToken);

        public Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default)
        {
            All++;

            return level.GetChangesSinceAsync(revision, cancellationToken);
        }

        public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
        {
            All++;
            Whole++;

            return level.ReadAsync(cancellationToken);
        }

        public Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
        {
            All++;

            return level.ReadObjectsAsync(objects, cancellationToken);
        }

        public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
        {
            All++;

            return level.ReadSectorsAsync(room, cancellationToken);
        }

        public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class Texts : IExtensionTexts
    {
        public string this[string key] => key;

        public string Format(string key, params object[] values)
            => key;
    }

    private sealed class Program(CancellationToken ending) : IProgram
    {
        public event Func<ThemeNotice, Task> ThemeChanged { add { } remove { } }

        public event Func<ProgramNotice, Task>? Ready;

        public event Func<ProgramNotice, Task> Ending { add { } remove { } }

        public string Id => "TombEditor";

        public string Name => "Tomb Editor";

        public Version Version { get; } = new(3, 0);

        public Version LibraryVersion { get; } = new(1, 0);

        public string Language => "en";

        public bool IsDarkTheme => true;

        public CancellationToken CancellationToken => ending;

        public void Start()
            => _ = Ready?.Invoke(new ProgramNotice(ending));
    }

    private sealed class Failures : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
            => Assert.Fail(text);
    }
}
